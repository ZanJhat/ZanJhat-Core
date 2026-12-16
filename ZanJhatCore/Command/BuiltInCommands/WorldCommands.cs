using System;
using System.Collections.Generic;
using Engine;
using Game;
using GameEntitySystem;

namespace ZanJhat.Core
{
    public enum SetBlockMode { Replace = 0, Keep = 1, Destroy = 2 }
    public enum FillMode { Replace = 0, Keep = 1, Hollow = 2, Outline = 3 }

    public sealed class WorldCommands : ICommandRegistrar
    {
        public const int MaxFillVolume = 32768;

        // Chặn hai lệnh /gamemode liên tiếp cùng frame (vd nhiều Command Block) cùng xếp lịch dispose project
        private static bool s_worldReloadPending;

        public void Register(CommandDispatcher<CommandSource> dispatcher)
        {
            RegisterSetBlock(dispatcher);
            RegisterFill(dispatcher);
            RegisterSummon(dispatcher);
            RegisterKill(dispatcher);
            RegisterTime(dispatcher);
            RegisterGameMode(dispatcher);
        }

        private static void RegisterSetBlock(CommandDispatcher<CommandSource> dispatcher)
        {
            dispatcher.Register(
                Commands.Literal("setblock", "Đặt một block tại tọa độ tuyệt đối hoặc tương đối (~).")
                    .Requires(s => s.HasPermission(2))
                    .Then(Commands.Argument("x", RelativeCoordArgumentType.Coord())
                        .Then(Commands.Argument("y", RelativeCoordArgumentType.Coord())
                            .Then(Commands.Argument("z", RelativeCoordArgumentType.Coord())
                                .Then(Commands.Argument("block", BlockArgumentType.Block())
                                    .Executes(ctx => DoSetBlock(ctx, 0, SetBlockMode.Replace))
                                    .Then(Commands.Argument("mode", EnumArgumentType<SetBlockMode>.Create())
                                        .Executes(ctx => DoSetBlock(ctx, 0, ctx.GetArgument<SetBlockMode>("mode"))))
                                    .Then(Commands.Argument("data", IntegerArgumentType.Integer(0, 65535))
                                        .Executes(ctx => DoSetBlock(ctx, IntegerArgumentType.GetInteger(ctx, "data"), SetBlockMode.Replace))
                                        .Then(Commands.Argument("mode", EnumArgumentType<SetBlockMode>.Create())
                                            .Executes(ctx => DoSetBlock(ctx, IntegerArgumentType.GetInteger(ctx, "data"), ctx.GetArgument<SetBlockMode>("mode"))))))))));
        }

        private static int DoSetBlock(CommandContext<CommandSource> ctx, int data, SetBlockMode mode)
        {
            SubsystemTerrain terrain = ctx.Source.SubsystemConsole?.m_subsystemTerrain
                ?? ctx.Source.Project?.FindSubsystem<SubsystemTerrain>(false);
            if (terrain == null) throw new CommandException("SubsystemTerrain is unavailable.");

            Block block = BlockArgumentType.GetBlock(ctx, "block");
            Vector3 o = ctx.Source.Position;
            int x = RelativeCoordArgumentType.GetCoord(ctx, "x").ResolveCell(o.X);
            int y = RelativeCoordArgumentType.GetCoord(ctx, "y").ResolveCell(o.Y);
            int z = RelativeCoordArgumentType.GetCoord(ctx, "z").ResolveCell(o.Z);

            if (!terrain.Terrain.IsCellValid(x, y, z) || terrain.Terrain.GetChunkAtCell(x, z) == null)
                throw new CommandException($"Coordinates ({x}, {y}, {z}) are out of bounds or chunk is not loaded.");

            int curContents = Terrain.ExtractContents(terrain.Terrain.GetCellValue(x, y, z));
            if (mode == SetBlockMode.Keep && curContents != 0)
            {
                ctx.Source.Console?.WriteWarning($"Skipped ({x}, {y}, {z}) because block is not Air (keep).");
                return 0;
            }

            int newValue = Terrain.MakeBlockValue(block.BlockIndex, 0, data);
            if (mode == SetBlockMode.Destroy && curContents != 0)
            {
                terrain.DestroyCell(int.MaxValue, x, y, z, newValue, noDrop: false, noParticleSystem: false);
            }
            else
            {
                terrain.ChangeCell(x, y, z, newValue);
            }
            ctx.Source.Console?.WriteSuccess($"Changed block at ({x}, {y}, {z}) to {block.GetType().Name} (ID {block.BlockIndex}, Data {data}).");
            return 1;
        }

        private static void RegisterFill(CommandDispatcher<CommandSource> dispatcher)
        {
            dispatcher.Register(
                Commands.Literal("fill", "Lấp vùng 3D giữa hai tọa độ bằng block chỉ định.")
                    .Requires(s => s.HasPermission(2))
                    .Then(Commands.Argument("x1", RelativeCoordArgumentType.Coord())
                        .Then(Commands.Argument("y1", RelativeCoordArgumentType.Coord())
                            .Then(Commands.Argument("z1", RelativeCoordArgumentType.Coord())
                                .Then(Commands.Argument("x2", RelativeCoordArgumentType.Coord())
                                    .Then(Commands.Argument("y2", RelativeCoordArgumentType.Coord())
                                        .Then(Commands.Argument("z2", RelativeCoordArgumentType.Coord())
                                            .Then(Commands.Argument("block", BlockArgumentType.Block())
                                                .Executes(ctx => DoFill(ctx, 0, FillMode.Replace))
                                                .Then(Commands.Argument("mode", EnumArgumentType<FillMode>.Create())
                                                    .Executes(ctx => DoFill(ctx, 0, ctx.GetArgument<FillMode>("mode"))))
                                                .Then(Commands.Argument("data", IntegerArgumentType.Integer(0, 65535))
                                                    .Executes(ctx => DoFill(ctx, IntegerArgumentType.GetInteger(ctx, "data"), FillMode.Replace))
                                                    .Then(Commands.Argument("mode", EnumArgumentType<FillMode>.Create())
                                                        .Executes(ctx => DoFill(ctx, IntegerArgumentType.GetInteger(ctx, "data"), ctx.GetArgument<FillMode>("mode")))))))))))));
        }

        private static int DoFill(CommandContext<CommandSource> ctx, int data, FillMode mode)
        {
            SubsystemTerrain terrain = ctx.Source.SubsystemConsole?.m_subsystemTerrain
                ?? ctx.Source.Project?.FindSubsystem<SubsystemTerrain>(false);
            if (terrain == null) throw new CommandException("SubsystemTerrain is unavailable.");

            Block block = BlockArgumentType.GetBlock(ctx, "block");
            Vector3 o = ctx.Source.Position;
            int ax = RelativeCoordArgumentType.GetCoord(ctx, "x1").ResolveCell(o.X);
            int ay = RelativeCoordArgumentType.GetCoord(ctx, "y1").ResolveCell(o.Y);
            int az = RelativeCoordArgumentType.GetCoord(ctx, "z1").ResolveCell(o.Z);
            int bx = RelativeCoordArgumentType.GetCoord(ctx, "x2").ResolveCell(o.X);
            int by = RelativeCoordArgumentType.GetCoord(ctx, "y2").ResolveCell(o.Y);
            int bz = RelativeCoordArgumentType.GetCoord(ctx, "z2").ResolveCell(o.Z);

            int minX = Math.Min(ax, bx), maxX = Math.Max(ax, bx);
            int minY = Math.Min(ay, by), maxY = Math.Max(ay, by);
            int minZ = Math.Min(az, bz), maxZ = Math.Max(az, bz);

            long volume = ((long)maxX - minX + 1) * ((long)maxY - minY + 1) * ((long)maxZ - minZ + 1);
            if (volume > MaxFillVolume)
                throw new CommandException($"Region volume ({volume}) exceeds limit ({MaxFillVolume}).");

            int newValue = Terrain.MakeBlockValue(block.BlockIndex, 0, data);
            int changed = 0;
            int skippedUnloaded = 0;
            for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
            for (int z = minZ; z <= maxZ; z++)
            {
                // IsCellValid chỉ kiểm tra trục Y; chunk chưa tải sẽ khiến ChangeCell âm thầm bỏ qua nên không được tính là đã đổi
                if (!terrain.Terrain.IsCellValid(x, y, z)) continue;
                if (terrain.Terrain.GetChunkAtCell(x, z) == null) { skippedUnloaded++; continue; }
                bool shell = x == minX || x == maxX || y == minY || y == maxY || z == minZ || z == maxZ;
                if (mode == FillMode.Outline && !shell) continue;
                if (mode == FillMode.Hollow && !shell) { terrain.ChangeCell(x, y, z, 0); changed++; continue; }
                if (mode == FillMode.Keep && Terrain.ExtractContents(terrain.Terrain.GetCellValue(x, y, z)) != 0) continue;
                terrain.ChangeCell(x, y, z, newValue);
                changed++;
            }

            if (skippedUnloaded > 0)
                ctx.Source.Console?.WriteWarning($"Skipped {skippedUnloaded} cell(s) in chunks that are not loaded.");
            ctx.Source.Console?.WriteSuccess($"Filled {changed} block(s) with {block.GetType().Name}.");
            return changed;
        }

        private static void RegisterSummon(CommandDispatcher<CommandSource> dispatcher)
        {
            dispatcher.Register(
                Commands.Literal("summon", "Triệu hồi thực thể từ Database tại tọa độ nguồn hoặc tọa độ chỉ định.")
                    .Requires(s => s.HasPermission(2))
                    .Then(Commands.Argument("entity", StringArgumentType.Word())
                        .Suggests((ctx, builder) =>
                        {
                            if (DatabaseManager.m_valueDictionaries != null)
                            {
                                int count = 0;
                                foreach (string tpl in DatabaseManager.m_valueDictionaries.Keys)
                                {
                                    if (!string.IsNullOrEmpty(tpl) && tpl.StartsWith(builder.Remaining, StringComparison.OrdinalIgnoreCase))
                                    {
                                        builder.Suggest(tpl, "Entity Template");
                                        if (++count >= 8) break;
                                    }
                                }
                            }
                            return builder.BuildFuture();
                        })
                        .Executes(ctx => DoSummon(ctx, false, 1))
                        .Then(Commands.Argument("x", RelativeCoordArgumentType.Coord())
                            .Then(Commands.Argument("y", RelativeCoordArgumentType.Coord())
                                .Then(Commands.Argument("z", RelativeCoordArgumentType.Coord())
                                    .Executes(ctx => DoSummon(ctx, true, 1))
                                    .Then(Commands.Argument("count", IntegerArgumentType.Integer(1, 50))
                                        .Executes(ctx => DoSummon(ctx, true, IntegerArgumentType.GetInteger(ctx, "count")))))))));
        }

        private static int DoSummon(CommandContext<CommandSource> ctx, bool hasCoords, int count)
        {
            Project project = ctx.Source.Project;
            if (project == null) throw new CommandException("Active world Project is unavailable.");

            string template = StringArgumentType.GetString(ctx, "entity");
            Vector3 o = ctx.Source.Position;
            Vector3 pos = hasCoords
                ? new Vector3(
                    RelativeCoordArgumentType.GetCoord(ctx, "x").Resolve(o.X),
                    RelativeCoordArgumentType.GetCoord(ctx, "y").Resolve(o.Y),
                    RelativeCoordArgumentType.GetCoord(ctx, "z").Resolve(o.Z))
                : o;

            int spawned = 0;
            for (int i = 0; i < count; i++)
            {
                Entity entity;
                try { entity = DatabaseManager.CreateEntity(project, template, true); }
                catch (Exception ex) { throw new CommandException($"Entity template '{template}' failed: {ex.Message}"); }

                ComponentBody body = entity.FindComponent<ComponentBody>();
                if (body != null) body.Position = pos;
                project.AddEntity(entity);
                spawned++;
            }

            ctx.Source.Console?.WriteSuccess($"Summoned {spawned}x '{template}' at ({pos.X:0.##}, {pos.Y:0.##}, {pos.Z:0.##}).");
            return spawned;
        }

        private static void RegisterKill(CommandDispatcher<CommandSource> dispatcher)
        {
            dispatcher.Register(
                Commands.Literal("kill", "Tiêu diệt hoặc xóa các thực thể khớp bộ chọn (@s, @p, @a, @r, @e[...]).")
                    .Requires(s => s.HasPermission(2))
                    .Executes(ctx => DoKill(ctx.Source, EntitySelector.Self))
                    .Then(Commands.Argument("targets", EntitySelectorArgumentType.Entities())
                        .Executes(ctx => DoKill(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets")))));
        }

        private static int DoKill(CommandSource source, EntitySelector selector)
        {
            List<Entity> entities = selector.ResolveEntities(source);
            if (entities.Count == 0)
                throw new CommandException($"No entity matched selector '{selector}'.");

            int killed = 0;
            foreach (Entity entity in entities)
            {
                ComponentHealth health = entity.FindComponent<ComponentHealth>();
                if (health != null)
                {
                    if (health.Health <= 0f) continue;
                    health.Injure(100000f, null, true, "Killed by command");
                    killed++;
                }
                else if (entity.IsAddedToProject && source.Project != null)
                {
                    source.Project.RemoveEntity(entity, true);
                    killed++;
                }
            }

            source.Console?.WriteSuccess($"Killed {killed} entity/entities matching '{selector}'.");
            return killed;
        }

        private static void RegisterTime(CommandDispatcher<CommandSource> dispatcher)
        {
            dispatcher.Register(
                Commands.Literal("time", "Truy vấn hoặc thay đổi thời gian trong thế giới.")
                    .Requires(s => s.HasPermission(2))
                    .Executes(ctx => QueryTime(ctx.Source))
                    .Then(Commands.Literal("query").Executes(ctx => QueryTime(ctx.Source)))
                    .Then(Commands.Literal("set")
                        .Then(Commands.Literal("dawn").Executes(ctx => SetTimeOfDay(ctx.Source, 0.25f)))
                        .Then(Commands.Literal("day").Executes(ctx => SetTimeOfDay(ctx.Source, 0.4f)))
                        .Then(Commands.Literal("noon").Executes(ctx => SetTimeOfDay(ctx.Source, 0.5f)))
                        .Then(Commands.Literal("dusk").Executes(ctx => SetTimeOfDay(ctx.Source, 0.75f)))
                        .Then(Commands.Literal("night").Executes(ctx => SetTimeOfDay(ctx.Source, 0.0f)))
                        .Then(Commands.Argument("value", FloatArgumentType.FloatArg(0f, 1f))
                            .Executes(ctx => SetTimeOfDay(ctx.Source, FloatArgumentType.GetFloat(ctx, "value")))))
                    .Then(Commands.Literal("add")
                        .Then(Commands.Argument("seconds", FloatArgumentType.FloatArg())
                            .Executes(ctx =>
                            {
                                SubsystemTimeOfDay tod = ctx.Source.Project?.FindSubsystem<SubsystemTimeOfDay>(false);
                                if (tod == null) throw new CommandException("SubsystemTimeOfDay is unavailable.");
                                float sec = FloatArgumentType.GetFloat(ctx, "seconds");
                                tod.TimeOfDayOffset += sec / tod.DayDuration;
                                ctx.Source.Console?.WriteSuccess($"Added {sec:0.##}s to world time.");
                                return 1;
                            }))));
        }

        private static int QueryTime(CommandSource source)
        {
            SubsystemTimeOfDay tod = source.Project?.FindSubsystem<SubsystemTimeOfDay>(false);
            SubsystemGameInfo info = source.SubsystemConsole?.m_subsystemGameInfo;
            if (tod == null || info == null) throw new CommandException("Time subsystems unavailable.");
            source.Console?.WriteInfo($"Day: {tod.Day:0.00} | TimeOfDay: {tod.TimeOfDay:0.000} | Elapsed: {info.TotalElapsedGameTime:0.0}s");
            return 1;
        }

        private static int SetTimeOfDay(CommandSource source, float targetNormalized)
        {
            SubsystemTimeOfDay tod = source.Project?.FindSubsystem<SubsystemTimeOfDay>(false);
            if (tod == null) throw new CommandException("SubsystemTimeOfDay is unavailable.");
            float delta = targetNormalized - tod.TimeOfDay;
            if (delta < 0f) delta += 1f;
            tod.TimeOfDayOffset += delta;
            source.Console?.WriteSuccess($"Set time of day to {targetNormalized:0.00}.");
            return 1;
        }

        private static void RegisterGameMode(CommandDispatcher<CommandSource> dispatcher)
        {
            LiteralCommandNode<CommandSource> gmNode = dispatcher.Register(
                Commands.Literal("gamemode", "Đổi chế độ chơi của thế giới và tự động lưu/tải lại để Survivalcraft 2 áp dụng.")
                    .Requires(s => s.HasPermission(2))
                    .Then(Commands.Argument("mode", EnumArgumentType<GameMode>.Create())
                        .Executes(ctx => DoGameMode(ctx.Source, ctx.GetArgument<GameMode>("mode"), reload: true))
                        .Then(Commands.Literal("noreload")
                            .Executes(ctx => DoGameMode(ctx.Source, ctx.GetArgument<GameMode>("mode"), reload: false)))));

            Commands.RegisterAlias(dispatcher, "gm", gmNode);
        }

        private static int DoGameMode(CommandSource source, GameMode mode, bool reload)
        {
            SubsystemGameInfo info = source.SubsystemConsole?.m_subsystemGameInfo
                ?? source.Project?.FindSubsystem<SubsystemGameInfo>(false);
            if (info?.WorldSettings == null)
                throw new CommandException("WorldSettings is unavailable.");

            if (reload && s_worldReloadPending)
                throw new CommandException("A world reload is already in progress.");

            GameMode oldMode = info.WorldSettings.GameMode;
            if (oldMode == mode)
            {
                source.Console?.WriteInfo($"GameMode is already {mode}.");
                return 1;
            }

            info.WorldSettings.GameMode = mode;
            if (!reload)
            {
                source.Console?.WriteWarning($"GameMode changed from {oldMode} to {mode}. Close and reopen the world for Survivalcraft 2 to apply it.");
                return 1;
            }

            WorldInfo worldInfo = GameManager.WorldInfo;
            if (worldInfo == null)
            {
                source.Console?.WriteWarning($"GameMode changed from {oldMode} to {mode}, please reload the world manually.");
                return 1;
            }

            source.Console?.WriteSuccess($"GameMode changed from {oldMode} to {mode}. Saving and reloading world...");
            s_worldReloadPending = true;
            Time.QueueTimeDelayedExecution(Time.FrameStartTime + 0.1, () =>
            {
                s_worldReloadPending = false;
                DialogsManager.HideAllDialogs();
                GameManager.SaveProject(true, false);
                GameManager.DisposeProject();
                ScreensManager.SwitchScreen("GameLoading", worldInfo, null);
            });
            return 1;
        }
    }
}
