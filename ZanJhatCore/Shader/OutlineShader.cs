using System;
using System.Collections.Generic;
using Engine;
using Engine.Graphics;
using Game;

namespace ZanJhat.Core
{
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

    // Pipeline vẽ viền phát sáng gom lô (batched) cho GlowingEffect / ComponentEffect:
    // 1) QueueModels() gom toàn bộ model đang phát sáng trong frame.
    // 2) Flush() chạy 5 pass trên RenderTarget2D ẩn (không đụng Depth Buffer scene chính -> viền xuyên tường):
    //    Pass 1 (OutlineShader): silhouette -> Pass 2..5 (OutlinePostShader u_mode 0/1/2): tách biên 1px -> blur ngang/dọc -> blit.
    public static class OutlineRenderer
    {
        public const int QueueDrawOrder = 1999;
        public const int FlushDrawOrder = 2000;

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

            // Giữ đúng bước 1px gốc (chỉ thay đổi khi người dùng/mod chủ động chỉnh ThicknessScale)
            float stepPx = MathUtils.Clamp(ThicknessScale, 0.5f, 3f);
            Vector2 texelSize = new(stepPx / savedViewport.Width, stepPx / savedViewport.Height);
            Viewport rtViewport = new(0, 0, savedViewport.Width, savedViewport.Height, 0f, 1f);

            try
            {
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

                    Matrix[] boneTransforms = model.AbsoluteBoneTransformsForCamera;
                    if (boneTransforms == null) continue;

                    silhouetteShader.SetParameters(Matrix.Identity, item.Color, model.TextureOverride);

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

                Display.RenderTarget = s_swapTarget;
                Display.Viewport = rtViewport;
                Display.Clear(Color.Transparent);
                Display.BlendState = BlendState.Opaque;
                s_postShader.SetPass(s_outlineTarget, texelSize, Vector2.Zero, 0f, SamplerState.PointClamp);
                DrawFullscreenQuad();

                Display.RenderTarget = s_outlineTarget;
                Display.Viewport = rtViewport;
                Display.Clear(Color.Transparent);
                s_postShader.SetPass(s_swapTarget, texelSize, new Vector2(1f, 0f), 1f, SamplerState.LinearClamp);
                DrawFullscreenQuad();

                Display.RenderTarget = s_swapTarget;
                Display.Viewport = rtViewport;
                Display.Clear(Color.Transparent);
                s_postShader.SetPass(s_outlineTarget, texelSize, new Vector2(0f, 1f), 1f, SamplerState.LinearClamp);
                DrawFullscreenQuad();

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
