using System;
using System.Collections.Generic;
using Engine;
using Game;
using GameEntitySystem;

namespace ZanJhat.Core
{
    /// <summary>
    /// Lệnh <c>/execute</c> chuẩn Minecraft xây dựng trên Mojang Brigadier 1.3.11 (<c>Redirect</c>, <c>Fork</c>, <c>ContextChain</c>).
    /// Hỗ trợ: <c>as</c>, <c>at</c>, <c>positioned</c>, <c>rotated</c>, <c>if/unless entity</c>, <c>if/unless block</c>, <c>run</c>.
    /// </summary>
    public sealed class ExecuteCommand : ICommandRegistrar
    {
        public void Register(CommandDispatcher<CommandSource> dispatcher)
        {
            LiteralCommandNode<CommandSource> rootNode = dispatcher.Register(
                Commands.Literal("execute", "Thực thi lệnh với ngữ cảnh, tọa độ hoặc điều kiện biến đổi (chuẩn Minecraft).")
                    .Requires(s => s.HasPermission(2)));

            dispatcher.Register(
                Commands.Literal("execute")
                    .Requires(s => s.HasPermission(2))
                    .Then(Commands.Literal("run")
                        .Redirect(dispatcher.Root))
                    .Then(Commands.Literal("as")
                        .Then(Commands.Argument("targets", EntitySelectorArgumentType.Entities())
                            .Fork(rootNode, ctx =>
                            {
                                List<Entity> entities = EntitySelectorArgumentType.GetSelector(ctx, "targets").ResolveEntities(ctx.Source);
                                List<CommandSource> list = new List<CommandSource>(entities.Count);
                                foreach (Entity e in entities) list.Add(ctx.Source.WithEntity(e));
                                return list;
                            })))
                    .Then(Commands.Literal("at")
                        .Then(Commands.Argument("targets", EntitySelectorArgumentType.Entities())
                            .Fork(rootNode, ctx =>
                            {
                                List<Entity> entities = EntitySelectorArgumentType.GetSelector(ctx, "targets").ResolveEntities(ctx.Source);
                                List<CommandSource> list = new List<CommandSource>(entities.Count);
                                foreach (Entity e in entities) list.Add(ctx.Source.WithPositionAndRotationFromEntity(e));
                                return list;
                            })))
                    .Then(Commands.Literal("positioned")
                        .Then(Commands.Argument("x", RelativeCoordArgumentType.Coord())
                            .Then(Commands.Argument("y", RelativeCoordArgumentType.Coord())
                                .Then(Commands.Argument("z", RelativeCoordArgumentType.Coord())
                                    .Redirect(rootNode, ctx =>
                                    {
                                        Vector3 o = ctx.Source.Position;
                                        return ctx.Source.WithPosition(new Vector3(
                                            RelativeCoordArgumentType.GetCoord(ctx, "x").Resolve(o.X),
                                            RelativeCoordArgumentType.GetCoord(ctx, "y").Resolve(o.Y),
                                            RelativeCoordArgumentType.GetCoord(ctx, "z").Resolve(o.Z)));
                                    })))))
                    .Then(Commands.Literal("rotated")
                        .Then(Commands.Argument("yaw", FloatArgumentType.FloatArg())
                            .Then(Commands.Argument("pitch", FloatArgumentType.FloatArg())
                                .Redirect(rootNode, ctx => ctx.Source.WithRotation(new Vector2(
                                    MathUtils.DegToRad(FloatArgumentType.GetFloat(ctx, "yaw")),
                                    MathUtils.DegToRad(FloatArgumentType.GetFloat(ctx, "pitch"))))))))
                    .Then(BuildCondition("if", rootNode, invert: false))
                    .Then(BuildCondition("unless", rootNode, invert: true))
            );
        }

        private static LiteralArgumentBuilder<CommandSource> BuildCondition(
            string literal, LiteralCommandNode<CommandSource> rootNode, bool invert)
        {
            return Commands.Literal(literal)
                .Then(Commands.Literal("entity")
                    .Then(Commands.Argument("targets", EntitySelectorArgumentType.Entities())
                        .Fork(rootNode, ctx =>
                        {
                            int count = EntitySelectorArgumentType.GetSelector(ctx, "targets").ResolveEntities(ctx.Source).Count;
                            bool pass = invert ? count == 0 : count > 0;
                            return pass ? new[] { ctx.Source } : Array.Empty<CommandSource>();
                        })
                        .Executes(ctx =>
                        {
                            int count = EntitySelectorArgumentType.GetSelector(ctx, "targets").ResolveEntities(ctx.Source).Count;
                            bool pass = invert ? count == 0 : count > 0;
                            if (pass)
                            {
                                ctx.Source.Console?.WriteSuccess($"Test passed (matched {count} entity/entities).");
                                return invert ? 1 : count;
                            }
                            return 0;
                        })))
                .Then(Commands.Literal("block")
                    .Then(Commands.Argument("x", RelativeCoordArgumentType.Coord())
                        .Then(Commands.Argument("y", RelativeCoordArgumentType.Coord())
                            .Then(Commands.Argument("z", RelativeCoordArgumentType.Coord())
                                .Then(Commands.Argument("block", BlockArgumentType.Block())
                                    .Fork(rootNode, ctx =>
                                    {
                                        bool matched = CheckBlock(ctx);
                                        bool pass = invert ? !matched : matched;
                                        return pass ? new[] { ctx.Source } : Array.Empty<CommandSource>();
                                    })
                                    .Executes(ctx =>
                                    {
                                        bool matched = CheckBlock(ctx);
                                        bool pass = invert ? !matched : matched;
                                        if (pass)
                                        {
                                            ctx.Source.Console?.WriteSuccess("Block test passed.");
                                            return 1;
                                        }
                                        return 0;
                                    }))))));
        }

        private static bool CheckBlock(CommandContext<CommandSource> ctx)
        {
            SubsystemTerrain terrain = ctx.Source.SubsystemConsole?.m_subsystemTerrain
                ?? ctx.Source.Project?.FindSubsystem<SubsystemTerrain>(false);
            if (terrain == null) return false;

            Vector3 o = ctx.Source.Position;
            int x = (int)Math.Floor(RelativeCoordArgumentType.GetCoord(ctx, "x").Resolve(o.X));
            int y = (int)Math.Floor(RelativeCoordArgumentType.GetCoord(ctx, "y").Resolve(o.Y));
            int z = (int)Math.Floor(RelativeCoordArgumentType.GetCoord(ctx, "z").Resolve(o.Z));
            Block expected = BlockArgumentType.GetBlock(ctx, "block");
            return Terrain.ExtractContents(terrain.Terrain.GetCellValue(x, y, z)) == expected.BlockIndex;
        }

    }
}
