using System;
using System.Collections.Generic;
using Engine;
using Engine.Graphics;
using Game;

namespace ZanJhat.Core
{
    /// <summary>
    /// Shader Pass 1 (Silhouette): vẽ hình bóng phẳng của model lên <see cref="RenderTarget2D" /> ẩn
    /// (cắt alpha theo texture để giữ nguyên hình dáng sắc nét).
    /// </summary>
    public class OutlineShader : Shader
    {
        public ShaderParameter m_worldViewProjectionMatrixParameter;
        public ShaderParameter m_outlineColorParameter;
        public ShaderParameter m_textureParameter;
        public ShaderParameter m_samplerParameter;
        public ShaderParameter m_useTextureParameter;

        public OutlineShader() : base(
            ContentManager.Get<string>("Shaders/OutlineShader", ".vsh"),
            ContentManager.Get<string>("Shaders/OutlineShader", ".psh"))
        {
            m_worldViewProjectionMatrixParameter = GetParameter("u_worldViewProjectionMatrix", true);
            m_outlineColorParameter = GetParameter("u_outlineColor", true);
            m_textureParameter = GetParameter("u_texture", true);
            m_samplerParameter = GetParameter("u_sampler", true);
            m_useTextureParameter = GetParameter("u_useTexture", true);
        }

        public void SetParameters(Matrix worldViewProjection, Color color, Texture2D texture = null)
        {
            m_worldViewProjectionMatrixParameter.SetValue(worldViewProjection);
            m_outlineColorParameter.SetValue(new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, 1f));

            if (texture != null)
            {
                m_textureParameter.SetValue(texture);
                m_samplerParameter.SetValue(SamplerState.PointClamp);
                m_useTextureParameter.SetValue(1f);
            }
            else
            {
                m_useTextureParameter.SetValue(0f);
            }
        }
    }

    /// <summary>
    /// Shader hậu kỳ thực hiện 3 bước tách viền Sobel, làm mờ Box Blur 2 chiều và phủ kết quả lên màn hình chính.
    /// </summary>
    public class OutlinePostShader : Shader
    {
        public ShaderParameter m_textureParameter;
        public ShaderParameter m_samplerParameter;
        public ShaderParameter m_texelSizeParameter;
        public ShaderParameter m_blurDirParameter;
        public ShaderParameter m_modeParameter;
        public ShaderParameter m_alphaParameter;

        public OutlinePostShader() : base(
            ContentManager.Get<string>("Shaders/OutlinePostShader", ".vsh"),
            ContentManager.Get<string>("Shaders/OutlinePostShader", ".psh"))
        {
            m_textureParameter = GetParameter("u_texture", true);
            m_samplerParameter = GetParameter("u_sampler", true);
            m_texelSizeParameter = GetParameter("u_texelSize", true);
            m_blurDirParameter = GetParameter("u_blurDir", true);
            m_modeParameter = GetParameter("u_mode", true);
            m_alphaParameter = GetParameter("u_alpha", true);
        }

        public void SetPass(Texture2D source, Vector2 texelSize, Vector2 blurDir, float mode, SamplerState sampler, float alpha = 1f)
        {
            m_textureParameter.SetValue(source);
            m_samplerParameter.SetValue(sampler);
            m_texelSizeParameter.SetValue(texelSize);
            m_blurDirParameter.SetValue(blurDir);
            m_modeParameter.SetValue(mode);
            m_alphaParameter.SetValue(alpha);
        }
    }

    /// <summary>
    /// Bộ dựng viền phát sáng gom lô (batched) theo phong cách Survivalcraft 2 API:
    /// - Giai đoạn gom (<see cref="QueueModels" />): mọi thực thể đang phát sáng đăng ký model và màu viền.
    /// - Giai đoạn kết xuất (<see cref="Flush" />): vẽ tất cả silhouette trong 1 lượt duy nhất lên <c>RenderTarget2D</c>
    ///   ẩn (không đụng Depth Buffer scene chính -> xuyên tường tự nhiên), sau đó chỉ chạy 1 lần Sobel + Box Blur 2 chiều + Blit
    ///   cho toàn khung hình (tối ưu hiệu năng GPU trên Android khi có nhiều thực thể phát sáng cùng lúc).
    /// </summary>
    public static class OutlineRenderer
    {
        public const int QueueDrawOrder = 1999;
        public const int FlushDrawOrder = 2000;

        /// <summary>Hệ số nhân độ dày viền (tự co giãn theo độ phân giải màn hình 720p chuẩn).</summary>
        public static float ThicknessScale { get; set; } = 1f;

        private readonly struct OutlineDrawItem
        {
            public readonly ComponentModel Model;
            public readonly Color Color;

            public OutlineDrawItem(ComponentModel model, Color color)
            {
                Model = model;
                Color = color;
            }
        }

        private static readonly RasterizerState s_silhouetteRasterizer = new()
        {
            CullMode = CullMode.None,
            ScissorTestEnable = false
        };

        private static readonly VertexPositionColorTexture[] s_quadVertices =
        {
            new(new Vector3(-1f,  1f, 0f), Color.White, new Vector2(0f, 0f)),
            new(new Vector3( 1f,  1f, 0f), Color.White, new Vector2(1f, 0f)),
            new(new Vector3(-1f, -1f, 0f), Color.White, new Vector2(0f, 1f)),
            new(new Vector3( 1f, -1f, 0f), Color.White, new Vector2(1f, 1f))
        };

        private static readonly List<OutlineDrawItem> s_drawQueue = new();

        private static OutlinePostShader s_postShader;
        private static RenderTarget2D s_outlineTarget;
        private static RenderTarget2D s_swapTarget;
        private static bool s_deviceResetSubscribed;

        private static void EnsureTargets(int width, int height)
        {
            if (!s_deviceResetSubscribed)
            {
                Display.DeviceReset += ReleaseTargets;
                s_deviceResetSubscribed = true;
            }

            if (s_outlineTarget == null || s_outlineTarget.Width != width || s_outlineTarget.Height != height)
            {
                ReleaseTargets();
                s_outlineTarget = new RenderTarget2D(width, height, 1, ColorFormat.Rgba8888, DepthFormat.None);
                s_swapTarget = new RenderTarget2D(width, height, 1, ColorFormat.Rgba8888, DepthFormat.None);
            }

            s_postShader ??= new OutlinePostShader();
        }

        public static void ReleaseTargets()
        {
            if (s_outlineTarget != null)
            {
                s_outlineTarget.Dispose();
                s_outlineTarget = null;
            }
            if (s_swapTarget != null)
            {
                s_swapTarget.Dispose();
                s_swapTarget = null;
            }
        }

        /// <summary>Đưa danh sách model của một thực thể vào hàng đợi vẽ viền cho khung hình hiện tại.</summary>
        public static void QueueModels(IReadOnlyList<ComponentModel> models, Color glowColor)
        {
            if (models == null || models.Count == 0)
                return;

            for (int i = 0; i < models.Count; i++)
            {
                ComponentModel model = models[i];
                if (model != null && model.Model != null && model.IsVisibleForCamera)
                {
                    s_drawQueue.Add(new OutlineDrawItem(model, glowColor));
                }
            }
        }

        /// <summary>Kết xuất toàn bộ hàng đợi viền trong một lượt hậu kỳ duy nhất cho <paramref name="camera" />.</summary>
        public static void Flush(Camera camera)
        {
            if (s_drawQueue.Count == 0 || camera == null)
                return;

            OutlineShader silhouetteShader = ComponentEffect.SharedOutlineShader;
            if (silhouetteShader == null)
            {
                s_drawQueue.Clear();
                return;
            }

            Viewport savedViewport = Display.Viewport;
            if (savedViewport.Width <= 0 || savedViewport.Height <= 0)
            {
                s_drawQueue.Clear();
                return;
            }

            RenderTarget2D savedTarget = Display.RenderTarget;
            Rectangle savedScissor = Display.ScissorRectangle;
            RasterizerState savedRasterizer = Display.RasterizerState;
            DepthStencilState savedDepth = Display.DepthStencilState;
            BlendState savedBlend = Display.BlendState;

            EnsureTargets(savedViewport.Width, savedViewport.Height);

            // Tự động cân bằng độ dày viền theo độ phân giải (720p = 1px, 1080p–1440p Android sắc nét rõ ràng)
            float resScale = MathUtils.Clamp(savedViewport.Height / 720f, 1f, 2.5f) * MathUtils.Clamp(ThicknessScale, 0.5f, 4f);
            Vector2 texelSize = new(resScale / savedViewport.Width, resScale / savedViewport.Height);
            Viewport rtViewport = new(0, 0, savedViewport.Width, savedViewport.Height, 0f, 1f);

            try
            {
                // --- PASS 1: Vẽ Silhouette cho toàn bộ thực thể trong hàng đợi ---
                Display.RenderTarget = s_outlineTarget;
                Display.Viewport = rtViewport;
                Display.Clear(Color.Transparent);
                Display.RasterizerState = s_silhouetteRasterizer;
                Display.DepthStencilState = DepthStencilState.None;
                Display.BlendState = BlendState.Opaque;

                for (int i = 0; i < s_drawQueue.Count; i++)
                {
                    OutlineDrawItem item = s_drawQueue[i];
                    ComponentModel model = item.Model;

                    silhouetteShader.SetParameters(Matrix.Identity, item.Color, model.TextureOverride);
                    Matrix[] boneTransforms = model.AbsoluteBoneTransformsForCamera;

                    foreach (ModelMesh mesh in model.Model.Meshes)
                    {
                        Matrix wvp = boneTransforms[mesh.ParentBone.Index] * camera.ProjectionMatrix;
                        silhouetteShader.m_worldViewProjectionMatrixParameter.SetValue(wvp);

                        foreach (ModelMeshPart meshPart in mesh.MeshParts)
                        {
                            Display.DrawIndexed(
                                PrimitiveType.TriangleList,
                                silhouetteShader,
                                meshPart.VertexBuffer,
                                meshPart.IndexBuffer,
                                meshPart.StartIndex,
                                meshPart.IndicesCount);
                        }
                    }
                }

                // --- PASS 2: Tách biên Sobel 4 hướng ---
                Display.RenderTarget = s_swapTarget;
                Display.Viewport = rtViewport;
                Display.Clear(Color.Transparent);
                Display.BlendState = BlendState.Opaque;
                s_postShader.SetPass(s_outlineTarget, texelSize, Vector2.Zero, 0f, SamplerState.PointClamp);
                DrawFullscreenQuad();

                // --- PASS 3: Box Blur ngang ---
                Display.RenderTarget = s_outlineTarget;
                Display.Viewport = rtViewport;
                Display.Clear(Color.Transparent);
                s_postShader.SetPass(s_swapTarget, texelSize, new Vector2(1f, 0f), 1f, SamplerState.LinearClamp);
                DrawFullscreenQuad();

                // --- PASS 4: Box Blur dọc ---
                Display.RenderTarget = s_swapTarget;
                Display.Viewport = rtViewport;
                Display.Clear(Color.Transparent);
                s_postShader.SetPass(s_outlineTarget, texelSize, new Vector2(0f, 1f), 1f, SamplerState.LinearClamp);
                DrawFullscreenQuad();

                // --- PASS 5: Phủ viền phát sáng lên màn hình chính ---
                Display.RenderTarget = savedTarget;
                Display.Viewport = savedViewport;
                Display.ScissorRectangle = savedScissor;
                Display.DepthStencilState = DepthStencilState.None;
                Display.BlendState = BlendState.AlphaBlend;
                s_postShader.SetPass(s_swapTarget, texelSize, Vector2.Zero, 2f, SamplerState.PointClamp, 1f);
                DrawFullscreenQuad();
            }
            finally
            {
                s_drawQueue.Clear();
                Display.RenderTarget = savedTarget;
                Display.Viewport = savedViewport;
                Display.ScissorRectangle = savedScissor;
                Display.RasterizerState = savedRasterizer;
                Display.DepthStencilState = savedDepth;
                Display.BlendState = savedBlend;
            }
        }

        private static void DrawFullscreenQuad()
        {
            Display.DrawUser(
                PrimitiveType.TriangleStrip,
                s_postShader,
                VertexPositionColorTexture.VertexDeclaration,
                s_quadVertices,
                0,
                4);
        }
    }
}
