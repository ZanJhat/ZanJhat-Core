using System;
using System.Collections.Generic;
using System.Linq;
using Engine;
using Game;
using GameEntitySystem;

namespace ZanJhat.Core
{
    /// <summary>
    /// Nhóm lệnh người chơi & thực thể thuần Mojang Brigadier 1.3.11:
    /// <c>/tp</c>, <c>/pos</c>, <c>/heal</c>, <c>/effect</c>, <c>/dat</c>, <c>/dm</c>.
    /// </summary>
    public sealed class PlayerCommands : ICommandRegistrar
    {
        public void Register(CommandDispatcher<CommandSource> dispatcher)
        {
            RegisterTeleport(dispatcher);
            RegisterPosition(dispatcher);
            RegisterHeal(dispatcher);
            RegisterEffect(dispatcher);
            RegisterDamageTool(dispatcher);
            RegisterDevMode(dispatcher);
        }

        private static void RegisterTeleport(CommandDispatcher<CommandSource> dispatcher)
        {
            LiteralCommandNode<CommandSource> tpNode = dispatcher.Register(
                Commands.Literal("tp", "Dịch chuyển người chơi hoặc thực thể tới tọa độ hoặc mục tiêu khác (chuẩn Minecraft).")
                    .Requires(s => s.HasPermission(2))
                    // /tp <x> <y> <z> [yaw] [pitch]
                    .Then(Commands.Argument("x", RelativeCoordArgumentType.Coord())
                        .Then(Commands.Argument("y", RelativeCoordArgumentType.Coord())
                            .Then(Commands.Argument("z", RelativeCoordArgumentType.Coord())
                                .Executes(ctx => DoTeleportCoords(ctx, EntitySelector.Self, null, null))
                                .Then(Commands.Argument("yaw", FloatArgumentType.FloatArg())
                                    .Executes(ctx => DoTeleportCoords(ctx, EntitySelector.Self, FloatArgumentType.GetFloat(ctx, "yaw"), null))
                                    .Then(Commands.Argument("pitch", FloatArgumentType.FloatArg())
                                        .Executes(ctx => DoTeleportCoords(ctx, EntitySelector.Self, FloatArgumentType.GetFloat(ctx, "yaw"), FloatArgumentType.GetFloat(ctx, "pitch"))))))))
                    // /tp <targets> <x> <y> <z> [yaw] [pitch]  hoặc  /tp <targets> <destination>
                    .Then(Commands.Argument("targets", EntitySelectorArgumentType.Entities())
                        .Then(Commands.Argument("x", RelativeCoordArgumentType.Coord())
                            .Then(Commands.Argument("y", RelativeCoordArgumentType.Coord())
                                .Then(Commands.Argument("z", RelativeCoordArgumentType.Coord())
                                    .Executes(ctx => DoTeleportCoords(ctx, EntitySelectorArgumentType.GetSelector(ctx, "targets"), null, null))
                                    .Then(Commands.Argument("yaw", FloatArgumentType.FloatArg())
                                        .Executes(ctx => DoTeleportCoords(ctx, EntitySelectorArgumentType.GetSelector(ctx, "targets"), FloatArgumentType.GetFloat(ctx, "yaw"), null))
                                        .Then(Commands.Argument("pitch", FloatArgumentType.FloatArg())
                                            .Executes(ctx => DoTeleportCoords(ctx, EntitySelectorArgumentType.GetSelector(ctx, "targets"), FloatArgumentType.GetFloat(ctx, "yaw"), FloatArgumentType.GetFloat(ctx, "pitch"))))))))
                        .Then(Commands.Argument("destination", EntitySelectorArgumentType.Entities())
                            .Executes(ctx => DoTeleportToEntity(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), EntitySelectorArgumentType.GetSelector(ctx, "destination"))))));

            Commands.RegisterAlias(dispatcher, "teleport", tpNode);
        }

        private static int DoTeleportCoords(CommandContext<CommandSource> ctx, EntitySelector selector, float? yaw, float? pitch)
        {
            List<Entity> targets = selector.ResolveEntities(ctx.Source);
            if (targets.Count == 0)
                throw new CommandException($"No matching entity found for '{selector}'.");

            Vector3 origin = ctx.Source.Position;
            int count = 0;
            foreach (Entity entity in targets)
            {
                ComponentBody body = entity.FindComponent<ComponentBody>();
                if (body == null) continue;

                float dx = RelativeCoordArgumentType.GetCoord(ctx, "x").Resolve(origin.X);
                float dy = RelativeCoordArgumentType.GetCoord(ctx, "y").Resolve(origin.Y);
                float dz = RelativeCoordArgumentType.GetCoord(ctx, "z").Resolve(origin.Z);

                body.Position = new Vector3(dx, dy, dz);
                body.Velocity = Vector3.Zero;

                ComponentLocomotion loco = entity.FindComponent<ComponentLocomotion>();
                if (loco != null && (yaw.HasValue || pitch.HasValue))
                {
                    float yRad = yaw.HasValue ? MathUtils.DegToRad(yaw.Value) : loco.LookAngles.X;
                    float pRad = pitch.HasValue ? MathUtils.DegToRad(pitch.Value) : loco.LookAngles.Y;
                    loco.LookAngles = new Vector2(yRad, pRad);
                    body.Rotation = Quaternion.CreateFromYawPitchRoll(yRad, 0f, 0f);
                }

                string name = entity.FindComponent<ComponentPlayer>()?.PlayerData?.Name
                    ?? entity.FindComponent<ComponentCreature>()?.DisplayName
                    ?? entity.ValuesDictionary?.DatabaseObject?.Name ?? "Entity";
                ctx.Source.Console?.WriteSuccess($"Teleported {name} to ({dx:0.##}, {dy:0.##}, {dz:0.##}).");
                count++;
            }
            return count;
        }

        private static int DoTeleportToEntity(CommandSource source, EntitySelector targetsSel, EntitySelector destSel)
        {
            List<Entity> dests = destSel.ResolveEntities(source);
            if (dests.Count == 0) throw new CommandException($"No destination entity found for '{destSel}'.");
            ComponentBody destBody = dests[0].FindComponent<ComponentBody>();
            if (destBody == null) throw new CommandException("Destination entity has no ComponentBody.");

            List<Entity> targets = targetsSel.ResolveEntities(source);
            if (targets.Count == 0) throw new CommandException($"No matching entity found for '{targetsSel}'.");

            int count = 0;
            foreach (Entity e in targets)
            {
                ComponentBody b = e.FindComponent<ComponentBody>();
                if (b == null) continue;
                b.Position = destBody.Position;
                b.Velocity = Vector3.Zero;
                count++;
            }

            source.Console?.WriteSuccess($"Teleported {count} entity/entities to ({destBody.Position.X:0.##}, {destBody.Position.Y:0.##}, {destBody.Position.Z:0.##}).");
            return count;
        }

        private static void RegisterPosition(CommandDispatcher<CommandSource> dispatcher)
        {
            LiteralCommandNode<CommandSource> posNode = dispatcher.Register(
                Commands.Literal("pos", "Xem tọa độ hiện tại của nguồn hoặc mục tiêu.")
                    .Executes(ctx => ShowPos(ctx.Source, EntitySelector.Self))
                    .Then(Commands.Argument("targets", EntitySelectorArgumentType.Entities())
                        .Executes(ctx => ShowPos(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets")))));

            Commands.RegisterAlias(dispatcher, "position", posNode);
        }

        private static int ShowPos(CommandSource source, EntitySelector selector)
        {
            List<Entity> targets = selector.ResolveEntities(source);
            if (targets.Count == 0)
            {
                Vector3 p = source.Position;
                source.Console?.WriteInfo($"{source.Name} position: ({p.X:0.##}, {p.Y:0.##}, {p.Z:0.##})");
                return 1;
            }

            foreach (Entity e in targets)
            {
                ComponentBody b = e.FindComponent<ComponentBody>();
                if (b == null) continue;
                string name = e.FindComponent<ComponentPlayer>()?.PlayerData?.Name
                    ?? e.FindComponent<ComponentCreature>()?.DisplayName ?? "Entity";
                source.Console?.WriteInfo($"{name} position: ({b.Position.X:0.##}, {b.Position.Y:0.##}, {b.Position.Z:0.##})");
            }
            return targets.Count;
        }

        private static void RegisterHeal(CommandDispatcher<CommandSource> dispatcher)
        {
            dispatcher.Register(
                Commands.Literal("heal", "Hồi máu, thể lực, thức ăn và giải độc/cúm cho người chơi mục tiêu.")
                    .Requires(s => s.HasPermission(2))
                    .Executes(ctx => DoHeal(ctx.Source, EntitySelector.Self, 1f))
                    .Then(Commands.Argument("targets", EntitySelectorArgumentType.Entities())
                        .Executes(ctx => DoHeal(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), 1f))
                        .Then(Commands.Argument("amount", FloatArgumentType.FloatArg(0.01f, 100f))
                            .Executes(ctx => DoHeal(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), FloatArgumentType.GetFloat(ctx, "amount"))))));
        }

        private static int DoHeal(CommandSource source, EntitySelector selector, float amount)
        {
            List<ComponentPlayer> players = selector.ResolvePlayers(source);
            if (players.Count == 0) throw new CommandException($"No target player found for '{selector}'.");

            foreach (ComponentPlayer player in players)
            {
                player.ComponentHealth?.Heal(amount);
                if (player.ComponentVitalStats != null)
                {
                    player.ComponentVitalStats.Food = 1f;
                    player.ComponentVitalStats.Stamina = 1f;
                    player.ComponentVitalStats.Sleep = 1f;
                    player.ComponentVitalStats.Wetness = 0f;
                }
                if (player.ComponentSickness != null) player.ComponentSickness.m_sicknessDuration = 0f;
                if (player.ComponentFlu != null) player.ComponentFlu.m_fluDuration = 0f;
                ComponentOnFire onFire = player.Entity.FindComponent<ComponentOnFire>(false);
                if (onFire != null) onFire.m_fireDuration = 0f;

                source.Console?.WriteSuccess($"Healed {player.PlayerData?.Name ?? "Player"} (Health: {(player.ComponentHealth?.Health ?? 1f) * 100f:0}%).");
            }
            return players.Count;
        }

        private static void RegisterEffect(CommandDispatcher<CommandSource> dispatcher)
        {
            dispatcher.Register(
                Commands.Literal("effect", "Quản lý hiệu ứng trạng thái ZanJhat Core cho người chơi và sinh vật.")
                    .Requires(s => s.HasPermission(2))
                    .Then(Commands.Literal("give")
                        .Then(Commands.Argument("targets", EntitySelectorArgumentType.Entities())
                            .Then(Commands.Argument("effect", StringArgumentType.String())
                                .Suggests((ctx, builder) =>
                                {
                                    foreach (string effName in EffectManager.GetRegisteredEffectNames())
                                    {
                                        if (effName.StartsWith(builder.Remaining, StringComparison.OrdinalIgnoreCase))
                                            builder.Suggest(StringArgumentType.EscapeIfRequired(effName), "Hiệu ứng");
                                    }
                                    return builder.BuildFuture();
                                })
                                .Executes(ctx => DoEffectAdd(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), StringArgumentType.GetString(ctx, "effect"), 15.0, 1))
                                .Then(Commands.Literal("infinite")
                                    .Executes(ctx => DoEffectAdd(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), StringArgumentType.GetString(ctx, "effect"), Effect.InfiniteDuration, 1))
                                    .Then(Commands.Argument("level", IntegerArgumentType.Integer(1, 255))
                                        .Executes(ctx => DoEffectAdd(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), StringArgumentType.GetString(ctx, "effect"), Effect.InfiniteDuration, IntegerArgumentType.GetInteger(ctx, "level")))))
                                .Then(Commands.Argument("duration", DoubleArgumentType.DoubleArg(0.5, 86400.0))
                                    .Executes(ctx => DoEffectAdd(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), StringArgumentType.GetString(ctx, "effect"), DoubleArgumentType.GetDouble(ctx, "duration"), 1))
                                    .Then(Commands.Argument("level", IntegerArgumentType.Integer(1, 255))
                                        .Executes(ctx => DoEffectAdd(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), StringArgumentType.GetString(ctx, "effect"), DoubleArgumentType.GetDouble(ctx, "duration"), IntegerArgumentType.GetInteger(ctx, "level"))))))))
                    .Then(Commands.Literal("clear")
                        .Executes(ctx => DoEffectClear(ctx.Source, EntitySelector.Self, null))
                        .Then(Commands.Argument("targets", EntitySelectorArgumentType.Entities())
                            .Executes(ctx => DoEffectClear(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), null))
                            .Then(Commands.Argument("effect", StringArgumentType.String())
                                .Suggests((ctx, builder) =>
                                {
                                    foreach (string effName in EffectManager.GetRegisteredEffectNames())
                                    {
                                        if (effName.StartsWith(builder.Remaining, StringComparison.OrdinalIgnoreCase))
                                            builder.Suggest(StringArgumentType.EscapeIfRequired(effName), "Hiệu ứng");
                                    }
                                    return builder.BuildFuture();
                                })
                                .Executes(ctx => DoEffectClear(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), StringArgumentType.GetString(ctx, "effect"))))))
                    .Then(Commands.Literal("list")
                        .Executes(ctx => DoEffectList(ctx.Source))));
        }

        private static int DoEffectAdd(CommandSource source, EntitySelector selector, string effectName, double duration, int level)
        {
            List<Entity> entities = selector.ResolveEntities(source);
            if (entities.Count == 0) throw new CommandException($"No target entity found for '{selector}'.");

            if (!EffectManager.IsRegistered(effectName))
                throw new CommandException($"Effect '{effectName}' is not registered.");

            int applied = 0;
            string durLabel = duration < 0.0 ? "infinite" : $"{duration:0.#}s";
            foreach (Entity entity in entities)
            {
                ComponentEffect comp = entity?.FindComponent<ComponentEffect>();
                if (comp == null) continue;
                if (comp.AddEffect(effectName, duration, level, source.Entity))
                {
                    applied++;
                    string targetName = entity.FindComponent<ComponentPlayer>()?.PlayerData?.Name
                        ?? entity.FindComponent<ComponentCreature>()?.DisplayName
                        ?? entity.ValuesDictionary?.DatabaseObject?.Name
                        ?? "Entity";
                    source.Console?.WriteSuccess($"Applied '{effectName}' ({durLabel}) to {targetName}.");
                }
            }
            if (applied == 0) throw new CommandException($"No target entity with ComponentEffect matched '{selector}'.");
            return applied;
        }

        private static int DoEffectClear(CommandSource source, EntitySelector selector, string effectName)
        {
            List<Entity> entities = selector.ResolveEntities(source);
            if (entities.Count == 0) throw new CommandException($"No target entity found for '{selector}'.");

            int total = 0;
            foreach (Entity entity in entities)
            {
                ComponentEffect comp = entity?.FindComponent<ComponentEffect>();
                if (comp == null) continue;

                int cleared = string.IsNullOrWhiteSpace(effectName)
                    ? comp.ClearEffects()
                    : (comp.RemoveEffect(effectName) ? 1 : 0);

                total += cleared;
                string targetName = entity.FindComponent<ComponentPlayer>()?.PlayerData?.Name
                    ?? entity.FindComponent<ComponentCreature>()?.DisplayName
                    ?? entity.ValuesDictionary?.DatabaseObject?.Name
                    ?? "Entity";
                source.Console?.WriteSuccess($"Cleared {cleared} effect(s) from {targetName}.");
            }
            return total;
        }

        private static int DoEffectList(CommandSource source)
        {
            ComponentPlayer player = source.RequirePlayer();
            ComponentEffect comp = player.Entity?.FindComponent<ComponentEffect>();
            if (comp == null || comp.Effects.Count == 0)
            {
                source.Console?.WriteInfo("No active status effects.");
                return 0;
            }
            foreach (Effect eff in comp.Effects)
            {
                string remLabel = eff.IsInfinite ? "∞" : $"{eff.RemainingTime:0.0}s";
                string extra = eff is StackEffect s ? $" x{s.CurrentStack}" : (eff is LevelEffect l ? $" Lv {l.CurrentLevel}" : string.Empty);
                source.Console?.WriteRichLine($"  <color=95,235,255>{eff.Name}{extra}</color> [{eff.EffectType}] - Remaining: <color=255,230,85>{remLabel}</color>");
            }
            return comp.Effects.Count;
        }

        private static void RegisterDamageTool(CommandDispatcher<CommandSource> dispatcher)
        {
            LiteralCommandNode<CommandSource> datNode = dispatcher.Register(
                Commands.Literal("dat", "Gây hỏng hoặc sửa chữa công cụ đang cầm trên tay.")
                    .Requires(s => s.HasPermission(2))
                    .Executes(ctx => DoDamageTool(ctx.Source, 1, repair: false))
                    .Then(Commands.Literal("repair").Executes(ctx => DoDamageTool(ctx.Source, 0, repair: true)))
                    .Then(Commands.Argument("count", IntegerArgumentType.Integer(0, 100000))
                        .Executes(ctx => DoDamageTool(ctx.Source, IntegerArgumentType.GetInteger(ctx, "count"), repair: false))));

            Commands.RegisterAlias(dispatcher, "damagetool", datNode);
        }

        private static int DoDamageTool(CommandSource source, int count, bool repair)
        {
            ComponentPlayer player = source.RequirePlayer();
            ComponentMiner miner = player.ComponentMiner ?? player.Entity?.FindComponent<ComponentMiner>();
            IInventory inv = miner?.Inventory;
            if (inv == null) throw new CommandException("Active player has no inventory.");

            int slot = inv.ActiveSlotIndex;
            int slotCount = inv.GetSlotCount(slot);
            int value = inv.GetSlotValue(slot);
            if (slotCount <= 0 || value == 0) throw new CommandException("Active hotbar slot is empty.");

            Block block = BlocksManager.Blocks[Terrain.ExtractContents(value)];
            int durability = block.GetDurability(value);
            if (durability <= 0) throw new CommandException("Active item does not have durability.");

            if (repair)
            {
                int repaired = block.SetDamage(value, 0);
                inv.RemoveSlotItems(slot, slotCount);
                inv.AddSlotItems(slot, repaired, slotCount);
                source.Console?.WriteSuccess($"Repaired active tool ({durability}/{durability}).");
                return 1;
            }

            miner.DamageActiveTool(count);
            int updatedCount = inv.GetSlotCount(slot);
            int updatedVal = inv.GetSlotValue(slot);
            if (updatedCount <= 0 || updatedVal == 0)
            {
                source.Console?.WriteWarning("Active tool broke!");
                return 1;
            }
            source.Console?.WriteInfo($"Remaining durability: {durability - block.GetDamage(updatedVal)}/{durability}");
            return 1;
        }

        private static void RegisterDevMode(CommandDispatcher<CommandSource> dispatcher)
        {
            LiteralCommandNode<CommandSource> dmNode = dispatcher.Register(
                Commands.Literal("dm", "Bật, tắt hoặc đảo trạng thái chế độ phát triển (DevMode).")
                    .Requires(s => s.HasPermission(2))
                    .Executes(ctx => SetDevMode(ctx.Source, !CoreSettingsManager.DevMode))
                    .Then(Commands.Argument("enable", BoolArgumentType.Bool())
                        .Executes(ctx => SetDevMode(ctx.Source, BoolArgumentType.GetBool(ctx, "enable")))));

            Commands.RegisterAlias(dispatcher, "devmode", dmNode);
        }

        private static int SetDevMode(CommandSource source, bool enable)
        {
            CoreSettingsManager.DevMode = enable;
            string statusColor = enable ? "<color=90,235,105>ON</color>" : "<color=255,90,90>OFF</color>";
            source.Console?.WriteRichLine($"Developer mode is now {statusColor}.");
            return 1;
        }
    }
}
