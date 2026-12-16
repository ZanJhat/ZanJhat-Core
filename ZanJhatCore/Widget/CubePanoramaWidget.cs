using Engine;
using Engine.Graphics;
using System;
using Game;

namespace ZanJhat.Core
{
    public class CubePanoramaWidget : Widget
    {
        public Texture2D[] m_textures = new Texture2D[6];

        public float m_timeOffset;

        private PrimitivesRenderer3D m_primitivesRenderer3D = new PrimitivesRenderer3D();

        public CubePanoramaWidget()
        {
            m_timeOffset = new Game.Random().Float(0f, 1000f);

            m_textures[0] = ContentManager.Get<Texture2D>("Textures/CubePanorama/PanoramaFront");
            m_textures[1] = ContentManager.Get<Texture2D>("Textures/CubePanorama/PanoramaBack");
            m_textures[2] = ContentManager.Get<Texture2D>("Textures/CubePanorama/PanoramaLeft");
            m_textures[3] = ContentManager.Get<Texture2D>("Textures/CubePanorama/PanoramaRight");
            m_textures[4] = ContentManager.Get<Texture2D>("Textures/CubePanorama/PanoramaTop");
            m_textures[5] = ContentManager.Get<Texture2D>("Textures/CubePanorama/PanoramaBottom");
        }

        public override void MeasureOverride(Vector2 parentAvailableSize)
        {
            IsDrawRequired = true;
        }

        public override void Draw(DrawContext dc)
        {
            DrawCube(dc);
        }

        public virtual void DrawCube(DrawContext dc)
        {
            if (ActualSize.X <= 0f || ActualSize.Y <= 0f)
                return;

            float aspect = ActualSize.X / ActualSize.Y;
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathUtils.DegToRad(85f), aspect, 0.1f, 10f);

            float time = (float)Time.FrameStartTime + m_timeOffset;
            float yaw = time * 0.03f;
            float pitch = MathF.Sin(time * 0.015f) * 0.2f;

            Matrix view = Matrix.CreateRotationX(pitch) * Matrix.CreateRotationY(yaw);
            Matrix viewProjection = view * projection;

            float s = 1f;
            Vector3 p000 = new Vector3(-s, -s, -s);
            Vector3 p100 = new Vector3(s, -s, -s);
            Vector3 p110 = new Vector3(s, s, -s);
            Vector3 p010 = new Vector3(-s, s, -s);

            Vector3 p001 = new Vector3(-s, -s, s);
            Vector3 p101 = new Vector3(s, -s, s);
            Vector3 p111 = new Vector3(s, s, s);
            Vector3 p011 = new Vector3(-s, s, s);

            Vector2 uvTL = new Vector2(0, 0);
            Vector2 uvTR = new Vector2(1, 0);
            Vector2 uvBR = new Vector2(1, 1);
            Vector2 uvBL = new Vector2(0, 1);

            Color color = Color.White;

            // DepthStencilState.None giữ skybox ở lớp nền; CullNone để render mặt trong của cube từ tâm camera

            if (m_textures[0] != null)
            {
                TexturedBatch3D batch = m_primitivesRenderer3D.TexturedBatch(m_textures[0], false, 0, DepthStencilState.None, RasterizerState.CullNone, BlendState.Opaque, SamplerState.LinearClamp);
                batch.QueueQuad(p010, p110, p100, p000, uvTL, uvTR, uvBR, uvBL, color);
            }

            if (m_textures[1] != null)
            {
                TexturedBatch3D batch = m_primitivesRenderer3D.TexturedBatch(m_textures[1], false, 0, DepthStencilState.None, RasterizerState.CullNone, BlendState.Opaque, SamplerState.LinearClamp);
                batch.QueueQuad(p111, p011, p001, p101, uvTL, uvTR, uvBR, uvBL, color);
            }

            if (m_textures[2] != null)
            {
                TexturedBatch3D batch = m_primitivesRenderer3D.TexturedBatch(m_textures[2], false, 0, DepthStencilState.None, RasterizerState.CullNone, BlendState.Opaque, SamplerState.LinearClamp);
                batch.QueueQuad(p011, p010, p000, p001, uvTL, uvTR, uvBR, uvBL, color);
            }

            if (m_textures[3] != null)
            {
                TexturedBatch3D batch = m_primitivesRenderer3D.TexturedBatch(m_textures[3], false, 0, DepthStencilState.None, RasterizerState.CullNone, BlendState.Opaque, SamplerState.LinearClamp);
                batch.QueueQuad(p110, p111, p101, p100, uvTL, uvTR, uvBR, uvBL, color);
            }

            if (m_textures[4] != null)
            {
                TexturedBatch3D batch = m_primitivesRenderer3D.TexturedBatch(m_textures[4], false, 0, DepthStencilState.None, RasterizerState.CullNone, BlendState.Opaque, SamplerState.LinearClamp);
                // NOTE: Đổi thứ tự UV tại đây nếu texture Top của gói panorama bị ngược trục
                batch.QueueQuad(p011, p111, p110, p010, uvTL, uvTR, uvBR, uvBL, color);
            }

            if (m_textures[5] != null)
            {
                TexturedBatch3D batch = m_primitivesRenderer3D.TexturedBatch(m_textures[5], false, 0, DepthStencilState.None, RasterizerState.CullNone, BlendState.Opaque, SamplerState.LinearClamp);
                batch.QueueQuad(p000, p100, p101, p001, uvTL, uvTR, uvBR, uvBL, color);
            }

            m_primitivesRenderer3D.Flush(viewProjection);
        }
    }
}
