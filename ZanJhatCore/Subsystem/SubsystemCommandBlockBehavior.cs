using System;
using System.Collections.Generic;
using System.Globalization;
using Engine;
using Engine.Graphics;
using Engine.Media;
using Game;
using GameEntitySystem;
using TemplatesDatabase;

namespace ZanJhat.Core
{
    /// <summary>
    /// Subsystem quản lý toàn bộ vòng đời, lưu trữ, thực thi lệnh (Impulse / Chain / Repeat),
    /// điều kiện Conditional, độ trễ TickDelay, Execute on First Tick và vẽ Hover Note 3D
    /// cho khối <see cref="CommandBlock" /> giống Minecraft Java &amp; Bedrock.
    /// </summary>
    public class SubsystemCommandBlockBehavior : SubsystemBlockBehavior, IUpdateable, IDrawable
    {
        /// <summary>Bật/tắt toàn cục khả năng thực thi Command Block (tương đương gamerule commandBlocksEnabled).</summary>
        public static bool CommandBlocksEnabled { get; set; } = true;

        /// <summary>Bật/tắt phản hồi đầu ra lên Console (tương đương gamerule commandBlockOutput).</summary>
        public static bool SendCommandFeedback { get; set; } = true;

        /// <summary>Số bước tối đa trong một chuỗi Chain Command Block (tương đương maxCommandChainLength = 65536).</summary>
        public static int MaxChainLength { get; set; } = 65536;

        /// <summary>Độ dài 1 tick chuẩn Minecraft (20 TPS = 0.05 giây/tick).</summary>
        public const float TickDuration = 0.05f;

        /// <summary>Khoảng cách tối đa hiển thị Hover Note 3D phía trên Command Block.</summary>
        public const float HoverNoteMaxDistance = 12f;

        private const int MaxTicksPerFrame = 5;

        private readonly int[] m_drawOrders = { 100 };

        public SubsystemConsole m_subsystemConsole;
        public SubsystemGameInfo m_subsystemGameInfo;
        public SubsystemPlayers m_subsystemPlayers;
        public SubsystemElectricity m_subsystemElectricity;

        public Dictionary<Point3, CommandBlockData> m_blocksByPoint = new();
        public Dictionary<MovingBlock, CommandBlockData> m_blocksByMovingBlock = new();

        private readonly List<Point3> m_tickSnapshot = new();
        private readonly PrimitivesRenderer3D m_primitivesRenderer = new();
        private BitmapFont m_hoverFont;

        private float m_tickAccumulator;
        private long m_currentTick;

        public override int[] HandledBlocks => new[] { CommandBlock.Index };

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public int[] DrawOrders => m_drawOrders;

        public long CurrentTick => m_currentTick;

        public CommandBlockData GetCommandBlockData(Point3 point)
        {
            return m_blocksByPoint.TryGetValue(point, out CommandBlockData data) ? data : null;
        }

        public CommandBlockData GetOrCreateCommandBlockData(Point3 point)
        {
            if (!m_blocksByPoint.TryGetValue(point, out CommandBlockData data))
            {
                int cellValue = SubsystemTerrain != null ? SubsystemTerrain.Terrain.GetCellValue(point.X, point.Y, point.Z) : 0;
                CommandBlock.Type blockType = CommandBlock.GetBlockType(Terrain.ExtractData(cellValue));
                data = new CommandBlockData
                {
                    Point = point,
                    AlwaysActive = blockType == CommandBlock.Type.Chain,
                    TrackOutput = true
                };
                m_blocksByPoint[point] = data;
            }
            return data;
        }

        /// <summary>
        /// Cập nhật toàn bộ cấu hình của Command Block từ giao diện UI (<see cref="EditCommandBlockDialog" />)
        /// hoặc API mod ngoài, đồng bộ lại Block Value trong Terrain và kích hoạt lại nếu cần.
        /// </summary>
        public void ApplyBlockSettings(
            Point3 point,
            CommandBlock.Type newType,
            bool newConditional,
            CommandBlockData updated)
        {
            if (SubsystemTerrain == null || updated == null)
                return;

            int oldCellValue = SubsystemTerrain.Terrain.GetCellValue(point.X, point.Y, point.Z);
            if (Terrain.ExtractContents(oldCellValue) != CommandBlock.Index)
                return;

            int oldBlockData = Terrain.ExtractData(oldCellValue);
            CommandBlock.Type oldType = CommandBlock.GetBlockType(oldBlockData);
            int direction = CommandBlock.GetDirection(oldBlockData);

            CommandBlockData existing = GetOrCreateCommandBlockData(point);
            bool previousAlwaysActive = existing.AlwaysActive;
            bool commandChanged = !string.Equals(existing.Command, updated.Command ?? string.Empty, StringComparison.Ordinal);

            existing.Command = updated.Command ?? string.Empty;
            existing.HoverNote = updated.HoverNote ?? string.Empty;
            existing.AlwaysActive = updated.AlwaysActive;
            existing.TrackOutput = updated.TrackOutput;
            existing.ExecuteOnFirstTick = updated.ExecuteOnFirstTick;
            existing.TickDelay = Math.Max(0, updated.TickDelay);

            if (!existing.TrackOutput)
            {
                existing.LastOutput = string.Empty;
            }

            if (commandChanged)
            {
                existing.SuccessCount = 0;
                existing.LastMirroredOutput = string.Empty;
            }

            int newBlockData = CommandBlock.SetConditional(
                CommandBlock.SetBlockType(CommandBlock.SetDirection(oldBlockData, direction), newType),
                newConditional);

            if (newBlockData != oldBlockData)
            {
                int newCellValue = Terrain.ReplaceData(oldCellValue, newBlockData);
                SubsystemTerrain.ChangeCell(point.X, point.Y, point.Z, newCellValue);
            }

            // Xử lý kích hoạt ngay khi đổi chế độ hoặc chuyển sang Always Active (giống Minecraft)
            if (newType == CommandBlock.Type.Impulse)
            {
                existing.WasActive = false;
                if (!previousAlwaysActive && existing.AlwaysActive && !existing.IsPowered)
                {
                    ScheduleImpulseExecution(point, existing);
                }
            }
            else if (newType == CommandBlock.Type.Repeating)
            {
                bool activeNow = existing.AlwaysActive || existing.IsPowered;
                if (activeNow && (oldType != CommandBlock.Type.Repeating || !existing.WasActive))
                {
                    existing.WasActive = true;
                    existing.DelayCounter = (existing.ExecuteOnFirstTick || existing.TickDelay <= 0)
                        ? 0
                        : existing.TickDelay;
                }
                else if (!activeNow)
                {
                    existing.WasActive = false;
                    existing.DelayCounter = 0;
                }
            }
            else if (newType == CommandBlock.Type.Chain)
            {
                existing.WasActive = false;
                existing.PendingExecution = false;
            }
        }

        /// <summary>
        /// Được gọi bởi <see cref="CommandBlockElectricElement" /> khi tín hiệu điện cấp vào khối thay đổi.
        /// </summary>
        public void OnPowerStateChanged(Point3 point, bool isPowered)
        {
            if (SubsystemTerrain == null)
                return;

            int cellValue = SubsystemTerrain.Terrain.GetCellValue(point.X, point.Y, point.Z);
            if (Terrain.ExtractContents(cellValue) != CommandBlock.Index)
                return;

            CommandBlockData data = GetOrCreateCommandBlockData(point);
            bool wasPowered = data.IsPowered;
            if (wasPowered == isPowered)
                return;

            data.IsPowered = isPowered;
            CommandBlock.Type blockType = CommandBlock.GetBlockType(Terrain.ExtractData(cellValue));

            if (isPowered)
            {
                if (blockType == CommandBlock.Type.Impulse)
                {
                    if (!data.AlwaysActive)
                    {
                        ScheduleImpulseExecution(point, data);
                    }
                }
                else if (blockType == CommandBlock.Type.Repeating)
                {
                    if (!data.WasActive)
                    {
                        data.WasActive = true;
                        data.DelayCounter = (data.ExecuteOnFirstTick || data.TickDelay <= 0)
                            ? 0
                            : data.TickDelay;
                    }
                }
            }
            else
            {
                if (blockType == CommandBlock.Type.Repeating && !data.AlwaysActive)
                {
                    data.WasActive = false;
                    data.DelayCounter = 0;
                }
            }
        }

        private void ScheduleImpulseExecution(Point3 point, CommandBlockData data)
        {
            MarkConditionMet(point, data);
            data.PendingExecution = true;
            data.DelayCounter = Math.Max(0, data.TickDelay);
        }

        public override void OnBlockAdded(int value, int oldValue, int x, int y, int z)
        {
            Point3 point = new(x, y, z);
            if (Terrain.ExtractContents(oldValue) == CommandBlock.Index && m_blocksByPoint.ContainsKey(point))
                return;

            CommandBlock.Type blockType = CommandBlock.GetBlockType(Terrain.ExtractData(value));
            CommandBlockData data = new CommandBlockData
            {
                Point = point,
                AlwaysActive = blockType == CommandBlock.Type.Chain,
                TrackOutput = true
            };
            m_blocksByPoint[point] = data;
        }

        public override void OnBlockRemoved(int value, int newValue, int x, int y, int z)
        {
            if (Terrain.ExtractContents(newValue) == CommandBlock.Index)
                return;

            m_blocksByPoint.Remove(new Point3(x, y, z));
        }

        public override void OnBlockStartMoving(int value, int newValue, int x, int y, int z, MovingBlock movingBlock)
        {
            Point3 key = new(x, y, z);
            if (m_blocksByPoint.TryGetValue(key, out CommandBlockData data))
            {
                m_blocksByPoint.Remove(key);
                data.MovingBlock = movingBlock;
                data.IsPowered = false;
                data.WasActive = false;
                data.PendingExecution = false;
                data.PendingChainExecution = false;
                m_blocksByMovingBlock[movingBlock] = data;
            }
        }

        public override void OnBlockStopMoving(int value, int oldValue, int x, int y, int z, MovingBlock movingBlock)
        {
            if (m_blocksByMovingBlock.TryGetValue(movingBlock, out CommandBlockData data))
            {
                m_blocksByMovingBlock.Remove(movingBlock);
                Point3 point = new(x, y, z);
                data.Point = point;
                data.MovingBlock = null;
                m_blocksByPoint[point] = data;
            }
        }

        public override bool OnInteract(TerrainRaycastResult raycastResult, ComponentMiner componentMiner)
        {
            if (componentMiner?.ComponentPlayer == null)
                return false;

            if (m_subsystemGameInfo?.WorldSettings?.GameMode == GameMode.Adventure)
                return false;

            AudioManager.PlaySound("Audio/UI/ButtonClick", 1f, 0f, 0f);
            Point3 point = new(raycastResult.CellFace.X, raycastResult.CellFace.Y, raycastResult.CellFace.Z);
            DialogsManager.ShowDialog(
                componentMiner.ComponentPlayer.GuiWidget,
                new EditCommandBlockDialog(this, point));
            return true;
        }

        public void Update(float dt)
        {
            if (dt <= 0f || m_blocksByPoint.Count == 0)
                return;

            m_tickAccumulator += MathUtils.Min(dt, TickDuration * MaxTicksPerFrame);
            int ticksProcessed = 0;

            while (m_tickAccumulator >= TickDuration && ticksProcessed < MaxTicksPerFrame)
            {
                m_tickAccumulator -= TickDuration;
                m_currentTick++;
                ticksProcessed++;
                StepMinecraftTick();
            }
        }

        private void StepMinecraftTick()
        {
            m_tickSnapshot.Clear();
            foreach (Point3 p in m_blocksByPoint.Keys)
            {
                m_tickSnapshot.Add(p);
            }

            for (int i = 0; i < m_tickSnapshot.Count; i++)
            {
                Point3 point = m_tickSnapshot[i];
                if (!m_blocksByPoint.TryGetValue(point, out CommandBlockData data))
                    continue;

                if (SubsystemTerrain == null)
                    continue;

                TerrainChunk chunk = SubsystemTerrain.Terrain.GetChunkAtCell(point.X, point.Z);
                if (chunk == null || chunk.State < TerrainChunkState.Valid)
                    continue;

                int cellValue = SubsystemTerrain.Terrain.GetCellValueFast(point.X, point.Y, point.Z);
                if (Terrain.ExtractContents(cellValue) != CommandBlock.Index)
                {
                    m_blocksByPoint.Remove(point);
                    continue;
                }

                int blockData = Terrain.ExtractData(cellValue);
                CommandBlock.Type blockType = CommandBlock.GetBlockType(blockData);
                int direction = CommandBlock.GetDirection(blockData);
                bool isConditional = CommandBlock.GetConditional(blockData);

                if (blockType == CommandBlock.Type.Impulse)
                {
                    if (!data.PendingExecution)
                        continue;

                    if (data.DelayCounter > 0)
                    {
                        data.DelayCounter--;
                        continue;
                    }

                    data.PendingExecution = false;
                    if (data.ConditionMet)
                    {
                        ExecuteBlockAndChain(point, blockType, direction, data);
                    }
                    else if (isConditional)
                    {
                        data.SuccessCount = 0;
                    }
                }
                else if (blockType == CommandBlock.Type.Repeating)
                {
                    bool active = data.AlwaysActive || data.IsPowered;
                    if (!active)
                    {
                        data.WasActive = false;
                        data.DelayCounter = 0;
                        continue;
                    }

                    if (!data.WasActive)
                    {
                        data.WasActive = true;
                        data.DelayCounter = (data.ExecuteOnFirstTick || data.TickDelay <= 0)
                            ? 0
                            : data.TickDelay;
                    }

                    if (data.DelayCounter > 0)
                    {
                        data.DelayCounter--;
                        continue;
                    }

                    bool conditionMet = MarkConditionMet(point, data);
                    if (conditionMet)
                    {
                        ExecuteBlockAndChain(point, blockType, direction, data);
                    }
                    else if (isConditional)
                    {
                        data.SuccessCount = 0;
                    }

                    // Đặt lại bộ đếm độ trễ cho chu kỳ tiếp theo (TickDelay = 0 => chạy mỗi tick 20 lần/giây)
                    data.DelayCounter = Math.Max(0, data.TickDelay);
                }
                else if (blockType == CommandBlock.Type.Chain)
                {
                    // Xử lý tiếp tục chuỗi bị hoãn do Chain Command Block có TickDelay > 0 (chuẩn Bedrock)
                    if (!data.PendingChainExecution)
                        continue;

                    if (data.DelayCounter > 0)
                    {
                        data.DelayCounter--;
                        continue;
                    }

                    data.PendingChainExecution = false;
                    if (data.AlwaysActive || data.IsPowered)
                    {
                        if (MarkConditionMet(point, data))
                        {
                            PerformCommand(point, blockType, direction, data);
                        }
                        else if (isConditional)
                        {
                            data.SuccessCount = 0;
                        }
                    }

                    ExecuteChainFrom(point, direction);
                }
            }
        }

        private void ExecuteBlockAndChain(Point3 point, CommandBlock.Type blockType, int direction, CommandBlockData data)
        {
            PerformCommand(point, blockType, direction, data);
            ExecuteChainFrom(point, direction);
        }

        /// <summary>
        /// Thực thi chuỗi các khối Chain Command Block nối tiếp nhau theo hướng mũi tên của từng khối,
        /// hỗ trợ tối đa <see cref="MaxChainLength" /> bước, kiểm tra Conditional, AlwaysActive/Electric,
        /// TickDelay của Chain (Bedrock) và chống vòng lặp trong cùng 1 tick.
        /// </summary>
        private void ExecuteChainFrom(Point3 startPoint, int startDirection)
        {
            Point3 currentPos = startPoint;
            int direction = startDirection;
            int remaining = Math.Max(0, MaxChainLength);

            while (remaining-- > 0)
            {
                currentPos += CellFace.FaceToPoint3(direction);
                if (currentPos.Y < 0 || currentPos.Y >= TerrainChunk.Height)
                    break;

                int cellValue = SubsystemTerrain.Terrain.GetCellValue(currentPos.X, currentPos.Y, currentPos.Z);
                if (Terrain.ExtractContents(cellValue) != CommandBlock.Index)
                    break;

                int blockData = Terrain.ExtractData(cellValue);
                if (CommandBlock.GetBlockType(blockData) != CommandBlock.Type.Chain)
                    break;

                CommandBlockData chainData = GetOrCreateCommandBlockData(currentPos);
                int chainDir = CommandBlock.GetDirection(blockData);
                bool chainConditional = CommandBlock.GetConditional(blockData);

                if (chainData.AlwaysActive || chainData.IsPowered)
                {
                    // Nếu Chain Command Block có TickDelay > 0 (tính năng Bedrock), hoãn phần chuỗi còn lại theo đúng số tick
                    if (chainData.TickDelay > 0)
                    {
                        if (!chainData.PendingChainExecution)
                        {
                            chainData.PendingChainExecution = true;
                            chainData.DelayCounter = chainData.TickDelay;
                        }
                        break;
                    }

                    if (MarkConditionMet(currentPos, chainData))
                    {
                        if (!PerformCommand(currentPos, CommandBlock.Type.Chain, chainDir, chainData))
                        {
                            break;
                        }
                    }
                    else if (chainConditional)
                    {
                        chainData.SuccessCount = 0;
                    }
                }

                direction = chainDir;
            }

            if (remaining <= 0)
            {
                Log.Warning($"[CommandBlock] Chuỗi Chain Command Block vượt quá giới hạn {MaxChainLength} bước.");
            }
        }

        /// <summary>
        /// Đánh giá điều kiện Conditional dựa trên <see cref="CommandBlockData.SuccessCount" />
        /// của Command Block đứng ngay phía sau (mặt đối diện hướng Front).
        /// </summary>
        public bool MarkConditionMet(Point3 point, CommandBlockData data)
        {
            data.ConditionMet = true;
            if (SubsystemTerrain == null)
                return true;

            int cellValue = SubsystemTerrain.Terrain.GetCellValue(point.X, point.Y, point.Z);
            if (Terrain.ExtractContents(cellValue) != CommandBlock.Index)
                return false;

            int blockData = Terrain.ExtractData(cellValue);
            if (!CommandBlock.GetConditional(blockData))
                return true;

            int direction = CommandBlock.GetDirection(blockData);
            Point3 behindPos = point + CellFace.FaceToPoint3(CellFace.OppositeFace(direction));
            if (behindPos.Y < 0 || behindPos.Y >= TerrainChunk.Height)
            {
                data.ConditionMet = false;
                return false;
            }

            int behindValue = SubsystemTerrain.Terrain.GetCellValue(behindPos.X, behindPos.Y, behindPos.Z);
            if (Terrain.ExtractContents(behindValue) == CommandBlock.Index &&
                m_blocksByPoint.TryGetValue(behindPos, out CommandBlockData behindData))
            {
                data.ConditionMet = behindData.SuccessCount > 0;
            }
            else
            {
                data.ConditionMet = false;
            }

            return data.ConditionMet;
        }

        /// <summary>
        /// Thực thi lệnh lưu trong một Command Block thông qua hệ thống Brigadier (<see cref="SubsystemConsole" />).
        /// Trả về <c>false</c> nếu khối đã chạy trong cùng tick hiện tại (chống vòng lặp chuỗi).
        /// </summary>
        public bool PerformCommand(Point3 point, CommandBlock.Type blockType, int direction, CommandBlockData data)
        {
            if (data.LastExecutionTick == m_currentTick)
                return false;

            data.LastExecutionTick = m_currentTick;

            string rawCommand = data.Command?.Trim() ?? string.Empty;
            if (string.Equals(rawCommand, "Searge", StringComparison.OrdinalIgnoreCase))
            {
                data.SuccessCount = 1;
                if (data.TrackOutput)
                {
                    data.LastOutput = FormatOutputLine("#itzlipofutzli");
                }
                return true;
            }

            data.SuccessCount = 0;

            if (!CommandBlocksEnabled)
            {
                if (data.TrackOutput)
                {
                    data.LastOutput = FormatOutputLine("Command blocks are disabled.");
                }
                return true;
            }

            if (string.IsNullOrWhiteSpace(rawCommand) || m_subsystemConsole == null)
            {
                if (!data.TrackOutput)
                    data.LastOutput = string.Empty;
                return true;
            }

            Vector3 blockCenter = new(point.X + 0.5f, point.Y + 0.5f, point.Z + 0.5f);
            string blockName = string.IsNullOrWhiteSpace(data.HoverNote) ? "@" : data.HoverNote.Trim();
            Vector2 rotation = CommandBlock.GetFacingRotation(direction);

            CommandSource source = CommandSource.FromCommandBlock(
                    m_subsystemConsole,
                    blockCenter,
                    blockName,
                    silent: false,
                    permissionLevel: 2)
                .WithRotation(rotation);

            // Chạy qua Brigadier với CommandBlockConsole để bắt chính xác LastOutput/ErrorOutput và SuccessCount
            CommandExecutionResult result = m_subsystemConsole.ExecuteCommandFromSource(
                source,
                rawCommand,
                mirrorToConsole: false);

            data.SuccessCount = result.Success ? Math.Max(1, result.SuccessCount) : 0;

            string primaryMessage = !string.IsNullOrWhiteSpace(result.ErrorOutput)
                ? result.ErrorOutput
                : (!string.IsNullOrWhiteSpace(result.LastOutput)
                    ? result.LastOutput
                    : (result.Success ? "Command executed." : "Command failed."));

            if (data.TrackOutput)
            {
                data.LastOutput = FormatOutputLine(primaryMessage);
            }
            else
            {
                data.LastOutput = string.Empty;
            }

            // Phản hồi lên Console (giảm spam cho khối Repeating bằng cách chỉ in khi nội dung thay đổi)
            if (SendCommandFeedback && data.TrackOutput)
            {
                bool shouldMirror = blockType != CommandBlock.Type.Repeating ||
                                    !string.Equals(data.LastMirroredOutput, primaryMessage, StringComparison.Ordinal);
                if (shouldMirror)
                {
                    data.LastMirroredOutput = primaryMessage;
                    MessageType msgType = result.Success ? MessageType.Info : MessageType.Error;
                    m_subsystemConsole.AddSystemLine(msgType, $"[{blockName}] {primaryMessage}");
                }
            }

            return true;
        }

        private static string FormatOutputLine(string text)
        {
            string timestamp = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            return $"[{timestamp}] {text}";
        }

        public void Draw(Camera camera, int drawOrder)
        {
            if (camera == null || m_blocksByPoint.Count == 0)
                return;

            m_hoverFont ??= LabelWidget.BitmapFont;
            if (m_hoverFont == null)
                return;

            float maxDistSqr = HoverNoteMaxDistance * HoverNoteMaxDistance;
            Vector3 camPos = camera.ViewPosition;
            Vector3 camForward = camera.ViewDirection;
            Vector3 camRight = camera.ViewRight;
            Vector3 camUp = camera.ViewUp;

            FlatBatch3D flatBatch = null;
            FontBatch3D fontBatch = null;
            bool drewAny = false;

            foreach (CommandBlockData data in m_blocksByPoint.Values)
            {
                if (string.IsNullOrWhiteSpace(data.HoverNote))
                    continue;

                Vector3 anchor = new(data.Point.X + 0.5f, data.Point.Y + 1.28f, data.Point.Z + 0.5f);
                Vector3 toBlock = anchor - camPos;
                float distSqr = toBlock.LengthSquared();
                if (distSqr > maxDistSqr || distSqr < 0.01f)
                    continue;

                if (Vector3.Dot(toBlock, camForward) <= 0f)
                    continue;

                flatBatch ??= m_primitivesRenderer.FlatBatch(
                    0,
                    DepthStencilState.DepthRead,
                    RasterizerState.CullNoneScissor,
                    BlendState.AlphaBlend);
                fontBatch ??= m_primitivesRenderer.FontBatch(
                    m_hoverFont,
                    1,
                    DepthStencilState.DepthRead,
                    RasterizerState.CullNoneScissor,
                    BlendState.AlphaBlend,
                    SamplerState.LinearClamp);

                string text = data.HoverNote.Trim();
                float scale = 0.0085f;
                Vector2 textSize = m_hoverFont.MeasureText(text, new Vector2(scale), Vector2.Zero);
                float padX = 0.06f;
                float padY = 0.03f;
                float halfW = textSize.X * 0.5f + padX;
                float halfH = textSize.Y * 0.5f + padY;

                Vector3 r = camRight * halfW;
                Vector3 u = camUp * halfH;
                Vector3 bgCenter = anchor - camForward * 0.005f;
                Color bgColor = new(0, 0, 0, 140);

                flatBatch.QueueQuad(
                    bgCenter - r + u,
                    bgCenter + r + u,
                    bgCenter + r - u,
                    bgCenter - r - u,
                    bgColor);

                fontBatch.QueueText(
                    text,
                    anchor,
                    camRight * scale,
                    -camUp * scale,
                    Color.White,
                    TextAnchor.HorizontalCenter | TextAnchor.VerticalCenter);

                drewAny = true;
            }

            if (drewAny)
            {
                m_primitivesRenderer.Flush(camera.ViewProjectionMatrix);
            }
        }

        public override void Load(ValuesDictionary valuesDictionary)
        {
            base.Load(valuesDictionary);
            m_subsystemConsole = Project.FindSubsystem<SubsystemConsole>(true);
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemPlayers = Project.FindSubsystem<SubsystemPlayers>(true);
            m_subsystemElectricity = Project.FindSubsystem<SubsystemElectricity>(true);

            m_blocksByPoint.Clear();
            m_blocksByMovingBlock.Clear();

            ValuesDictionary blocksDict = valuesDictionary.GetValue<ValuesDictionary>("CommandBlocks", null);
            if (blocksDict == null)
                return;

            foreach (ValuesDictionary entry in blocksDict.Values)
            {
                if (entry == null)
                    continue;

                Point3 point = entry.GetValue<Point3>("Point");
                MovingBlock movingBlock = MovingBlock.LoadFromValuesDictionary(Project, entry);
                CommandBlockData data = new CommandBlockData
                {
                    Point = point,
                    MovingBlock = movingBlock,
                    Command = entry.GetValue("Command", string.Empty),
                    HoverNote = entry.GetValue("HoverNote", string.Empty),
                    AlwaysActive = entry.GetValue("AlwaysActive", false),
                    TrackOutput = entry.GetValue("TrackOutput", true),
                    LastOutput = entry.GetValue("LastOutput", string.Empty),
                    SuccessCount = entry.GetValue("SuccessCount", 0),
                    ConditionMet = entry.GetValue("ConditionMet", false),
                    ExecuteOnFirstTick = entry.GetValue("ExecuteOnFirstTick", false),
                    TickDelay = Math.Max(0, entry.GetValue("TickDelay", 0)),
                    IsPowered = entry.GetValue("IsPowered", false)
                };

                if (!MovingBlock.IsNullOrStopped(movingBlock))
                {
                    m_blocksByMovingBlock[movingBlock] = data;
                }
                else
                {
                    m_blocksByPoint[point] = data;
                }
            }
        }

        public override void Save(ValuesDictionary valuesDictionary)
        {
            int index = 0;
            ValuesDictionary blocksDict = new();
            valuesDictionary.SetValue("CommandBlocks", blocksDict);

            foreach (CommandBlockData data in m_blocksByPoint.Values)
            {
                if (!MovingBlock.IsNullOrStopped(data.MovingBlock))
                    continue;

                ValuesDictionary entry = new();
                SaveCommandBlockData(data, entry);
                blocksDict.SetValue(index++.ToString(CultureInfo.InvariantCulture), entry);
            }

            foreach (CommandBlockData data in m_blocksByMovingBlock.Values)
            {
                ValuesDictionary entry = new();
                SaveCommandBlockData(data, entry);
                blocksDict.SetValue(index++.ToString(CultureInfo.InvariantCulture), entry);
            }
        }

        private static void SaveCommandBlockData(CommandBlockData data, ValuesDictionary entry)
        {
            entry.SetValue("Point", data.Point);
            data.MovingBlock?.SetValuesDicionary(entry);
            if (!string.IsNullOrEmpty(data.Command))
                entry.SetValue("Command", data.Command);
            if (!string.IsNullOrEmpty(data.HoverNote))
                entry.SetValue("HoverNote", data.HoverNote);
            if (data.AlwaysActive)
                entry.SetValue("AlwaysActive", true);
            if (!data.TrackOutput)
                entry.SetValue("TrackOutput", false);
            if (data.TrackOutput && !string.IsNullOrEmpty(data.LastOutput))
                entry.SetValue("LastOutput", data.LastOutput);
            if (data.SuccessCount != 0)
                entry.SetValue("SuccessCount", data.SuccessCount);
            if (data.ConditionMet)
                entry.SetValue("ConditionMet", true);
            if (data.ExecuteOnFirstTick)
                entry.SetValue("ExecuteOnFirstTick", true);
            if (data.TickDelay > 0)
                entry.SetValue("TickDelay", data.TickDelay);
            if (data.IsPowered)
                entry.SetValue("IsPowered", true);
        }
    }
}
