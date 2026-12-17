using System.Collections.Generic;
using System.Collections.ObjectModel;
using Engine;
using Engine.Graphics;
using Game;

namespace ZanJhat.Core
{
    public class CommandBlock : CubeBlock, IElectricElementBlock
    {
        public enum Type
        {
            Impulse = 0,
            Repeating = 1,
            Chain = 2
        }

        public enum Face
        {
            Front,
            Side,
            Back,
            Conditional
        }

        // Bố cục trên CoreTextures.png (atlas 16x16):
        // Hàng 0: [0] Impulse Front, [1] Impulse Side, [2] Repeating Front, [3] Repeating Side, [4] Chain Front, [5] Chain Side
        // Hàng 1: [16] Impulse Back, [17] Impulse Conditional, [18] Repeating Back, [19] Repeating Conditional, [20] Chain Back, [21] Chain Conditional
        public static readonly ReadOnlyDictionary<Type, ReadOnlyDictionary<Face, int>> FaceTextureSlots = new(new Dictionary<Type, ReadOnlyDictionary<Face, int>>
        {
            {
                Type.Impulse, new(new Dictionary<Face, int>
                {
                    { Face.Front, 0 },
                    { Face.Side, 1 },
                    { Face.Back, 16 },
                    { Face.Conditional, 17 }
                })
            },
            {
                Type.Repeating, new(new Dictionary<Face, int>
                {
                    { Face.Front, 2 },
                    { Face.Side, 3 },
                    { Face.Back, 18 },
                    { Face.Conditional, 19 }
                })
            },
            {
                Type.Chain, new(new Dictionary<Face, int>
                {
                    { Face.Front, 4 },
                    { Face.Side, 5 },
                    { Face.Back, 20 },
                    { Face.Conditional, 21 }
                })
            }
        });

        public static int Index = 1023;

        public Texture2D m_texture;

        public override void Initialize()
        {
            base.Initialize();
            m_texture = ContentManager.Get<Texture2D>("Textures/CoreTextures");
        }

        // Bit layout dùng chung với SubsystemCommandBlockBehavior và EditCommandBlockDialog:
        // Bit 0..2: Direction (0..5), Bit 3..4: Type (0..2), Bit 5: Conditional
        public static int GetDirection(int data) => data & 7;
        public static int SetDirection(int data, int direction) => (data & -8) | (direction & 7);

        public static Type GetBlockType(int data)
        {
            int raw = (data >> 3) & 3;
            return raw <= 2 ? (Type)raw : Type.Impulse;
        }

        public static int SetBlockType(int data, Type type) => (data & -25) | (((int)type & 3) << 3);
        public static bool GetConditional(int data) => (data & 32) != 0;
        public static int SetConditional(int data, bool conditional) => (data & -33) | (conditional ? 32 : 0);

        public static Vector2 GetFacingRotation(int direction) => (direction & 7) switch
        {
            0 => new Vector2(0f, 0f),                  // +Z
            1 => new Vector2(MathUtils.PI * 0.5f, 0f), // +X
            2 => new Vector2(MathUtils.PI, 0f),        // -Z
            3 => new Vector2(-MathUtils.PI * 0.5f, 0f),// -X
            4 => new Vector2(0f, MathUtils.PI * 0.5f), // +Y
            5 => new Vector2(0f, -MathUtils.PI * 0.5f),// -Y
            _ => Vector2.Zero
        };

        public static int GetPlacementDirection(Quaternion eyeRotation)
        {
            Vector3 forward = Matrix.CreateFromQuaternion(eyeRotation).Forward;
            float dotPZ = Vector3.Dot(forward, Vector3.UnitZ);
            float dotPX = Vector3.Dot(forward, Vector3.UnitX);
            float dotNZ = Vector3.Dot(forward, -Vector3.UnitZ);
            float dotNX = Vector3.Dot(forward, -Vector3.UnitX);
            float dotPY = Vector3.Dot(forward, Vector3.UnitY);
            float dotNY = Vector3.Dot(forward, -Vector3.UnitY);

            // Chọn mặt hướng ngược tia nhìn để mặt Front quay vào người chơi
            float minDot = MathUtils.Min(MathUtils.Min(dotPZ, dotPX, dotNZ), MathUtils.Min(dotNX, dotPY, dotNY));
            if (dotPZ == minDot) return 0;
            if (dotPX == minDot) return 1;
            if (dotNZ == minDot) return 2;
            if (dotNX == minDot) return 3;
            if (dotPY == minDot) return 4;
            return 5;
        }

        public override BlockPlacementData GetPlacementValue(
            SubsystemTerrain subsystemTerrain,
            ComponentMiner componentMiner,
            int value,
            TerrainRaycastResult raycastResult)
        {
            int direction = GetPlacementDirection(componentMiner.ComponentCreature.ComponentCreatureModel.EyeRotation);
            int contents = Terrain.ExtractContents(value);
            int newData = SetDirection(Terrain.ExtractData(value), direction);

            BlockPlacementData result = default;
            result.Value = Terrain.MakeBlockValue(contents, 0, newData);
            result.CellFace = raycastResult.CellFace;
            return result;
        }

        public override IEnumerable<int> GetCreativeValues()
        {
            yield return Terrain.MakeBlockValue(BlockIndex, 0, SetBlockType(0, Type.Impulse));
            yield return Terrain.MakeBlockValue(BlockIndex, 0, SetBlockType(0, Type.Chain));
            yield return Terrain.MakeBlockValue(BlockIndex, 0, SetBlockType(0, Type.Repeating));
        }

        public override string GetDisplayName(SubsystemTerrain subsystemTerrain, int value)
        {
            int data = Terrain.ExtractData(value);
            string baseName = GetBlockType(data) switch
            {
                Type.Repeating => "Repeating Command Block",
                Type.Chain => "Chain Command Block",
                _ => "Command Block"
            };
            return GetConditional(data) ? $"{baseName} (Conditional)" : baseName;
        }

        public ElectricElement CreateElectricElement(SubsystemElectricity subsystemElectricity, int value, int x, int y, int z) =>
            new CommandBlockElectricElement(subsystemElectricity, new Point3(x, y, z));

        public ElectricConnectorType? GetConnectorType(
            SubsystemTerrain terrain,
            int value,
            int face,
            int connectorFace,
            int x,
            int y,
            int z) => ElectricConnectorType.Input;

        public int GetConnectionMask(int value) => int.MaxValue;

        public override void DrawBlock(
            PrimitivesRenderer3D primitivesRenderer,
            int value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData)
        {
            environmentData = environmentData ?? BlocksManager.m_defaultEnvironmentData;
            TexturedBatch3D batch = BlocksManager.GetTexturedBatch(primitivesRenderer, m_texture, TexturedBatchKey.Cube);

            float light = LightingManager.LightIntensityByLightValue[environmentData.Light];
            Color baseColor = Color.MultiplyColorOnlyNotSaturated(color, light);

            Vector3 translation = matrix.Translation;
            Vector3 right = matrix.Right * size;
            Vector3 up = matrix.Up * size;
            Vector3 forward = matrix.Forward * size;

            Vector3 v3 = translation + 0.5f * (-right - up - forward);
            Vector3 v4 = translation + 0.5f * (right - up - forward);
            Vector3 v5 = translation + 0.5f * (-right + up - forward);
            Vector3 v6 = translation + 0.5f * (right + up - forward);
            Vector3 v7 = translation + 0.5f * (-right - up + forward);
            Vector3 v8 = translation + 0.5f * (right - up + forward);
            Vector3 v9 = translation + 0.5f * (-right + up + forward);
            Vector3 v10 = translation + 0.5f * (right + up + forward);

            if (environmentData.ViewProjectionMatrix.HasValue)
            {
                Matrix m = environmentData.ViewProjectionMatrix.Value;
                Vector3.Transform(ref v3, ref m, out v3);
                Vector3.Transform(ref v4, ref m, out v4);
                Vector3.Transform(ref v5, ref m, out v5);
                Vector3.Transform(ref v6, ref m, out v6);
                Vector3.Transform(ref v7, ref m, out v7);
                Vector3.Transform(ref v8, ref m, out v8);
                Vector3.Transform(ref v9, ref m, out v9);
                Vector3.Transform(ref v10, ref m, out v10);
            }

            int direction = GetDirection(Terrain.ExtractData(value));
            if (direction > 5) direction = 0;
            int slotCount = GetTextureSlotCount(value);

            QueueRotatedFace(batch, value, 0, direction, slotCount, v3, v5, v6, v4,
                Color.MultiplyColorOnlyNotSaturated(baseColor, LightingManager.CalculateLighting(-matrix.Forward)),
                startCorner: 0, reverseShift: true);
            QueueRotatedFace(batch, value, 2, direction, slotCount, v7, v8, v10, v9,
                Color.MultiplyColorOnlyNotSaturated(baseColor, LightingManager.CalculateLighting(matrix.Forward)),
                startCorner: 1, reverseShift: false);
            QueueRotatedFace(batch, value, 5, direction, slotCount, v3, v4, v8, v7,
                Color.MultiplyColorOnlyNotSaturated(baseColor, LightingManager.CalculateLighting(-matrix.Up)),
                startCorner: 3, reverseShift: true);
            QueueRotatedFace(batch, value, 4, direction, slotCount, v5, v9, v10, v6,
                Color.MultiplyColorOnlyNotSaturated(baseColor, LightingManager.CalculateLighting(matrix.Up)),
                startCorner: 0, reverseShift: false);
            QueueRotatedFace(batch, value, 1, direction, slotCount, v3, v7, v9, v5,
                Color.MultiplyColorOnlyNotSaturated(baseColor, LightingManager.CalculateLighting(-matrix.Right)),
                startCorner: 1, reverseShift: false);
            QueueRotatedFace(batch, value, 3, direction, slotCount, v4, v6, v10, v8,
                Color.MultiplyColorOnlyNotSaturated(baseColor, LightingManager.CalculateLighting(matrix.Right)),
                startCorner: 0, reverseShift: true);
        }

        private void QueueRotatedFace(
            TexturedBatch3D batch,
            int value,
            int face,
            int direction,
            int slotCount,
            Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4,
            Color color,
            int startCorner,
            bool reverseShift)
        {
            int slot = GetFaceTextureSlot(face, value);
            float u0 = (float)(slot % slotCount) / slotCount;
            float v0 = (float)(slot / slotCount) / slotCount;
            float step = 1f / slotCount;
            float u1 = u0 + step;
            float v1 = v0 + step;

            Vector2 c0 = new(u0, v1);
            Vector2 c1 = new(u1, v1);
            Vector2 c2 = new(u1, v0);
            Vector2 c3 = new(u0, v0);

            Vector2 t1 = GetSlotCorner(c0, c1, c2, c3, startCorner);
            Vector2 t2 = GetSlotCorner(c0, c1, c2, c3, (startCorner + 3) & 3);
            Vector2 t3 = GetSlotCorner(c0, c1, c2, c3, (startCorner + 2) & 3);
            Vector2 t4 = GetSlotCorner(c0, c1, c2, c3, (startCorner + 1) & 3);

            int rotSteps = GetFaceUvRotationSteps(face, direction);
            int shift = reverseShift ? ((4 - (rotSteps & 3)) & 3) : (rotSteps & 3);

            Vector2 r1 = GetSlotCorner(t1, t2, t3, t4, shift);
            Vector2 r2 = GetSlotCorner(t1, t2, t3, t4, (1 + shift) & 3);
            Vector2 r3 = GetSlotCorner(t1, t2, t3, t4, (2 + shift) & 3);
            Vector2 r4 = GetSlotCorner(t1, t2, t3, t4, (3 + shift) & 3);

            batch.QueueQuad(p1, p2, p3, p4, r1, r2, r3, r4, color);
        }

        private static Vector2 GetSlotCorner(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int idx) => (idx & 3) switch
        {
            0 => a,
            1 => b,
            2 => c,
            _ => d
        };

        public override void GenerateTerrainVertices(
            BlockGeometryGenerator generator,
            TerrainGeometry geometry,
            int value,
            int x,
            int y,
            int z)
        {
            TerrainGeometrySubset[] subsets = geometry.GetGeometry(m_texture).OpaqueSubsetsByFace;

            int[] startCounts = new int[5];
            for (int f = 0; f < 5; f++)
                startCounts[f] = subsets[f].Vertices.Count;

            generator.GenerateCubeVertices(this, value, x, y, z, Color.White, subsets);

            int direction = GetDirection(Terrain.ExtractData(value));
            if (direction > 5) direction = 0;

            for (int f = 0; f < 4; f++)
            {
                if (subsets[f].Vertices.Count == startCounts[f] + 4)
                {
                    int steps = GetFaceUvRotationSteps(f, direction);
                    if (steps != 0)
                        RotateFaceUv(subsets[f].Vertices, startCounts[f], steps);
                }
            }

            // NOTE: Trong SC2 TerrainGeometry, mặt +Y (4) và -Y (5) dùng chung OpaqueSubsetsByFace[4];
            // phải tách từng quad 4 đỉnh theo tọa độ Y để xoay UV đúng hướng mũi tên.
            DynamicArray<TerrainVertex> topBottomVerts = subsets[4].Vertices;
            for (int offset = startCounts[4]; offset + 3 < topBottomVerts.Count; offset += 4)
            {
                int actualFace = topBottomVerts.Array[offset].Y > y + 0.5f ? 4 : 5;
                int steps = GetFaceUvRotationSteps(actualFace, direction);
                if (steps != 0)
                    RotateFaceUv(topBottomVerts, offset, steps);
            }
        }

        public override int GetFaceTextureSlot(int face, int value)
        {
            int data = Terrain.ExtractData(value);
            int direction = GetDirection(data);
            if (direction > 5) direction = 0;

            ReadOnlyDictionary<Face, int> slots = FaceTextureSlots[GetBlockType(data)];

            if (face == direction)
                return slots[Face.Front];

            if (face == CellFace.OppositeFace(direction))
                return slots[Face.Back];

            return GetConditional(data) ? slots[Face.Conditional] : slots[Face.Side];
        }

        private static int GetFaceUvRotationSteps(int face, int direction)
        {
            if (face == direction || face == CellFace.OppositeFace(direction))
                return 0;

            switch (face)
            {
                case 0:
                case 2:
                    return direction switch { 1 => 1, 5 => 2, 3 => 3, _ => 0 };
                case 1:
                case 3:
                    return direction switch { 2 => 1, 5 => 2, 0 => 3, _ => 0 };
                case 4:
                    return direction switch { 2 => 0, 3 => 1, 0 => 2, 1 => 3, _ => 0 };
                case 5:
                    return direction switch { 0 => 0, 1 => 1, 2 => 2, 3 => 3, _ => 0 };
                default:
                    return 0;
            }
        }

        private static void RotateFaceUv(DynamicArray<TerrainVertex> vertices, int start, int steps)
        {
            short tx0 = vertices.Array[start].Tx,     ty0 = vertices.Array[start].Ty;
            short tx1 = vertices.Array[start + 1].Tx, ty1 = vertices.Array[start + 1].Ty;
            short tx2 = vertices.Array[start + 2].Tx, ty2 = vertices.Array[start + 2].Ty;
            short tx3 = vertices.Array[start + 3].Tx, ty3 = vertices.Array[start + 3].Ty;

            switch (steps & 3)
            {
                case 1:
                    vertices.Array[start].Tx = tx1;     vertices.Array[start].Ty = ty1;
                    vertices.Array[start + 1].Tx = tx2; vertices.Array[start + 1].Ty = ty2;
                    vertices.Array[start + 2].Tx = tx3; vertices.Array[start + 2].Ty = ty3;
                    vertices.Array[start + 3].Tx = tx0; vertices.Array[start + 3].Ty = ty0;
                    break;
                case 2:
                    vertices.Array[start].Tx = tx2;     vertices.Array[start].Ty = ty2;
                    vertices.Array[start + 1].Tx = tx3; vertices.Array[start + 1].Ty = ty3;
                    vertices.Array[start + 2].Tx = tx0; vertices.Array[start + 2].Ty = ty0;
                    vertices.Array[start + 3].Tx = tx1; vertices.Array[start + 3].Ty = ty1;
                    break;
                case 3:
                    vertices.Array[start].Tx = tx3;     vertices.Array[start].Ty = ty3;
                    vertices.Array[start + 1].Tx = tx0; vertices.Array[start + 1].Ty = ty0;
                    vertices.Array[start + 2].Tx = tx1; vertices.Array[start + 2].Ty = ty1;
                    vertices.Array[start + 3].Tx = tx2; vertices.Array[start + 3].Ty = ty2;
                    break;
            }
        }
    }
}
