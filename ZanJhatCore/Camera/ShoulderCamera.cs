using Engine;
using Game;

namespace ZanJhat.Core
{
    public class ShoulderCamera : BasePerspectiveCamera
    {
        public Vector3 m_position;

        public float ShoulderOffset = 0.75f;
        public float Distance = 1.25f;
        public float Height = 1.75f;
        public float AimOffset = 0.35f;
        public bool SmoothMovement = false;

        public override bool UsesMovementControls => false;
        public override bool IsEntityControlEnabled => true;

        public ShoulderCamera(GameWidget gameWidget) : base(gameWidget) { }

        public override void Activate(Camera previousCamera)
        {
            if (previousCamera != null)
            {
                m_position = previousCamera.ViewPosition;
                SetupPerspectiveCamera(m_position, previousCamera.ViewDirection, previousCamera.ViewUp);
            }
            else if (GameWidget.Target != null)
            {
                m_position = GameWidget.Target.ComponentBody.Position;
                SetupPerspectiveCamera(m_position, GameWidget.Target.ComponentBody.Matrix.Forward, Vector3.UnitY);
            }
        }

        public override void Update(float dt)
        {
            if (GameWidget.Target == null)
                return;

            Matrix matrix = Matrix.CreateFromQuaternion(GameWidget.Target.ComponentCreatureModel.EyeRotation);

            matrix.Translation =
                GameWidget.Target.ComponentBody.Position +
                0.9f * GameWidget.Target.ComponentBody.BoxSize.Y * Vector3.UnitY;

            Vector3 v =
                -Distance * matrix.Forward +
                Height * matrix.Up +
                ShoulderOffset * matrix.Right;

            Vector3 desiredPosition = matrix.Translation + v;

            if (SmoothMovement)
            {
                if (Vector3.Distance(desiredPosition, m_position) < 10f)
                {
                    Vector3 delta = desiredPosition - m_position;
                    m_position += 3f * dt * delta;
                }
                else
                {
                    m_position = desiredPosition;
                }
            }
            else
            {
                m_position = desiredPosition;
            }

            Vector3 vector2 = m_position - matrix.Translation;
            float vector2LenSq = vector2.LengthSquared();
            Vector3 cameraPos;

            if (vector2LenSq > 1e-6f)
            {
                Vector3 vector2Dir = vector2 / MathUtils.Sqrt(vector2LenSq);
                SubsystemTerrain subsystemTerrain = GameWidget.SubsystemGameWidgets.SubsystemTerrain;

                Vector3 start = matrix.Translation;
                Vector3 end = start + vector2 + vector2Dir * 0.5f;

                TerrainRaycastResult? result =
                    subsystemTerrain.Raycast(
                        start,
                        end,
                        false,
                        true,
                        (value, _) =>
                        {
                            Block block = BlocksManager.Blocks[Terrain.ExtractContents(value)];

                            for (int k = 0; k < 6; k++)
                            {
                                if (!block.IsFaceTransparent(subsystemTerrain, k, value))
                                    return true;
                            }

                            return false;
                        });

                cameraPos = !result.HasValue
                    ? matrix.Translation + vector2
                    : matrix.Translation + vector2Dir * MathUtils.Max(result.Value.Distance - 0.5f, 0.2f);
            }
            else
            {
                cameraPos = matrix.Translation;
            }

            Vector3 aimTarget = matrix.Translation + AimOffset * matrix.Right;
            Vector3 aimDirection = aimTarget - cameraPos;
            float aimLenSq = aimDirection.LengthSquared();
            if (aimLenSq < 1e-6f)
            {
                aimDirection = matrix.Forward;
            }
            else
            {
                aimDirection /= MathUtils.Sqrt(aimLenSq);
            }

            Vector3 viewUp = MathUtils.Abs(Vector3.Dot(aimDirection, Vector3.UnitY)) > 0.999f
                ? matrix.Up
                : Vector3.UnitY;

            SetupPerspectiveCamera(cameraPos, aimDirection, viewUp);
        }
    }
}
