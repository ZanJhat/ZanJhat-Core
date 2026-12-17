using System;
using Engine;
using Engine.Graphics;
using Engine.Media;
using Game;

namespace ZanJhat.Core
{
    public class TechHUDBackgroundShader : Shader
    {
        public ShaderParameter m_worldViewProjectionMatrixParameter;

        public ShaderParameter m_renderSize;

        public ShaderParameter m_time;

        public readonly ShaderTransforms Transforms;

        public Vector2 RenderSize
        {
            set => m_renderSize?.SetValue(value);
        }

        public float Time
        {
            set => m_time?.SetValue(value);
        }

        public TechHUDBackgroundShader()
            : base(
                ShaderCodeManager.GetFast("Shaders/TechHUDBackground.vsh"),
                ShaderCodeManager.GetFast("Shaders/TechHUDBackground.psh"))
        {
            m_worldViewProjectionMatrixParameter = GetParameter("u_worldViewProjectionMatrix", allowNull: true);
            m_renderSize = GetParameter("u_renderSize", allowNull: true);
            m_time = GetParameter("u_time", allowNull: true);
            Transforms = new ShaderTransforms(1);
        }

        public override void PrepareForDrawingOverride()
        {
            Transforms.UpdateMatrices(1, worldView: false, viewProjection: false, worldViewProjection: true);
            m_worldViewProjectionMatrixParameter?.SetValue(Transforms.WorldViewProjection, 1);
        }
    }

    public class TechHUDBackgroundBatch2D : FlatBatch2D
    {
        private static TechHUDBackgroundShader s_shader;

        public static TechHUDBackgroundShader Shader => s_shader ??= new TechHUDBackgroundShader();

        public override void Flush(Matrix matrix, Vector4 color, bool clearAfterFlush = true)
        {
            Display.DepthStencilState = base.DepthStencilState;
            Display.RasterizerState = base.RasterizerState;
            Display.BlendState = base.BlendState;
            FlushWithCurrentState(matrix, clearAfterFlush);
        }

        public void FlushWithCurrentState(Matrix matrix, bool clearAfterFlush = true)
        {
            if (IsEmpty())
            {
                return;
            }

            TechHUDBackgroundShader shader = Shader;
            // Sử dụng Display.Viewport để luôn lấy đúng độ phân giải màn hình hiện tại
            shader.RenderSize = new Vector2(Display.Viewport.Width, Display.Viewport.Height);
            shader.Time = (float)(Engine.Time.FrameStartTime % 600.0);
            shader.Transforms.World[0] = matrix;
            FlushWithDeviceState(shader, clearAfterFlush);
        }
    }

    public class TechHUDBackgroundRenderer2D : BasePrimitivesRenderer<TechHUDBackgroundBatch2D, TexturedBatch2D, FontBatch2D>
    {
        public static Matrix ViewportMatrix()
        {
            Viewport viewport = Display.Viewport;
            float num = 1f / (float)viewport.Width;
            float num2 = 1f / (float)viewport.Height;
            return new Matrix(2f * num, 0f, 0f, 0f, 0f, -2f * num2, 0f, 0f, 0f, 0f, 1f, 0f, -1f, 1f, 0f, 1f);
        }

        public TechHUDBackgroundBatch2D FlatBatch(int layer = 0, DepthStencilState depthStencilState = null, RasterizerState rasterizerState = null, BlendState blendState = null)
        {
            depthStencilState = depthStencilState ?? DepthStencilState.None;
            rasterizerState = rasterizerState ?? RasterizerState.CullNoneScissor;
            blendState = blendState ?? BlendState.AlphaBlend;
            return FindFlatBatch(layer, depthStencilState, rasterizerState, blendState);
        }

        public TexturedBatch2D TexturedBatch(Texture2D texture, bool useAlphaTest = false, int layer = 0, DepthStencilState depthStencilState = null, RasterizerState rasterizerState = null, BlendState blendState = null, SamplerState samplerState = null)
        {
            depthStencilState = depthStencilState ?? DepthStencilState.None;
            rasterizerState = rasterizerState ?? RasterizerState.CullNoneScissor;
            blendState = blendState ?? BlendState.AlphaBlend;
            samplerState = samplerState ?? SamplerState.LinearClamp;
            return FindTexturedBatch(texture, useAlphaTest, layer, depthStencilState, rasterizerState, blendState, samplerState);
        }

        public FontBatch2D FontBatch(BitmapFont font = null, int layer = 0, DepthStencilState depthStencilState = null, RasterizerState rasterizerState = null, BlendState blendState = null, SamplerState samplerState = null)
        {
            font = font ?? BitmapFont.DebugFont;
            depthStencilState = depthStencilState ?? DepthStencilState.None;
            rasterizerState = rasterizerState ?? RasterizerState.CullNoneScissor;
            blendState = blendState ?? BlendState.AlphaBlend;
            samplerState = samplerState ?? SamplerState.LinearClamp;
            return FindFontBatch(font, layer, depthStencilState, rasterizerState, blendState, samplerState);
        }

        public void Flush(bool clearAfterFlush = true, int maxLayer = int.MaxValue)
        {
            Flush(ViewportMatrix(), clearAfterFlush, maxLayer);
        }
    }
}