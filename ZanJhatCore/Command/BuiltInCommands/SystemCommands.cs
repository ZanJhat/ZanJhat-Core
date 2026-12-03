using System;
using System.Collections.Generic;
using System.Linq;

namespace ZanJhat.Core
{
    /// <summary>
    /// Nhóm lệnh hệ thống thuần Mojang Brigadier 1.3.11:
    /// <c>/clear</c>, <c>/echo</c>, <c>/alias</c>, <c>/env</c>, <c>/history</c>.
    /// </summary>
    public sealed class SystemCommands : ICommandRegistrar
    {
        public void Register(CommandDispatcher<CommandSource> dispatcher)
        {
            LiteralCommandNode<CommandSource> clearNode = dispatcher.Register(
                Commands.Literal("clear", "Xóa toàn bộ log trên màn hình Console.")
                    .Executes(ctx => { ctx.Source.Console?.Clear(); return 1; }));
            Commands.RegisterAlias(dispatcher, "cls", clearNode);

            dispatcher.Register(
                Commands.Literal("echo", "In thông báo văn bản hoặc RichText ra Console (hỗ trợ $var).")
                    .Then(Commands.Argument("message", StringArgumentType.GreedyString())
                        .Executes(ctx =>
                        {
                            ctx.Source.Console?.WriteRichLine(StringArgumentType.GetString(ctx, "message"));
                            return 1;
                        })));

            dispatcher.Register(
                Commands.Literal("alias", "Quản lý bí danh (macro) lệnh người dùng.")
                    .Then(Commands.Literal("set")
                        .Then(Commands.Argument("name", StringArgumentType.Word())
                            .Then(Commands.Argument("expansion", StringArgumentType.GreedyString())
                                .Executes(ctx =>
                                {
                                    string key = StringArgumentType.GetString(ctx, "name").TrimStart('/');
                                    string exp = StringArgumentType.GetString(ctx, "expansion").TrimStart('/');
                                    ctx.Source.SubsystemConsole.Aliases[key] = exp;
                                    ctx.Source.Console?.WriteSuccess($"Alias '/{key}' -> '/{exp}' saved.");
                                    return 1;
                                }))))
                    .Then(Commands.Literal("remove")
                        .Then(Commands.Argument("name", StringArgumentType.Word())
                            .Executes(ctx =>
                            {
                                string key = StringArgumentType.GetString(ctx, "name").TrimStart('/');
                                if (ctx.Source.SubsystemConsole.Aliases.Remove(key))
                                {
                                    ctx.Source.Console?.WriteSuccess($"Removed alias '/{key}'.");
                                    return 1;
                                }
                                throw new CommandException($"Alias '/{key}' does not exist.");
                            })))
                    .Then(Commands.Literal("list")
                        .Executes(ctx =>
                        {
                            Dictionary<string, string> aliases = ctx.Source.SubsystemConsole.Aliases;
                            if (aliases.Count == 0) { ctx.Source.Console?.WriteInfo("No aliases defined."); return 0; }
                            foreach (KeyValuePair<string, string> kv in aliases.OrderBy(k => k.Key))
                                ctx.Source.Console?.WriteRichLine($"  <color=255,230,100>/{kv.Key}</color> -> /{kv.Value}");
                            return aliases.Count;
                        })));

            dispatcher.Register(
                Commands.Literal("env", "Quản lý biến môi trường phiên ($var).")
                    .Then(Commands.Literal("set")
                        .Then(Commands.Argument("key", StringArgumentType.Word())
                            .Then(Commands.Argument("value", StringArgumentType.GreedyString())
                                .Executes(ctx =>
                                {
                                    string key = StringArgumentType.GetString(ctx, "key");
                                    string val = StringArgumentType.GetString(ctx, "value");
                                    ctx.Source.SubsystemConsole.EnvironmentVariables[key] = val;
                                    ctx.Source.Console?.WriteSuccess($"Set ${key} = {val}");
                                    return 1;
                                }))))
                    .Then(Commands.Literal("unset")
                        .Then(Commands.Argument("key", StringArgumentType.Word())
                            .Executes(ctx =>
                            {
                                string key = StringArgumentType.GetString(ctx, "key");
                                if (ctx.Source.SubsystemConsole.EnvironmentVariables.Remove(key))
                                {
                                    ctx.Source.Console?.WriteSuccess($"Unset ${key}.");
                                    return 1;
                                }
                                throw new CommandException($"Variable '${key}' is not set.");
                            })))
                    .Then(Commands.Literal("list")
                        .Executes(ctx =>
                        {
                            IReadOnlyDictionary<string, string> vars = ctx.Source.SubsystemConsole.BuildEffectiveVariables(ctx.Source);
                            foreach (KeyValuePair<string, string> kv in vars.OrderBy(k => k.Key))
                                ctx.Source.Console?.WriteRichLine($"  <color=90,235,255>${kv.Key}</color> = {kv.Value}");
                            return vars.Count;
                        })));

            dispatcher.Register(
                Commands.Literal("history", "Xem hoặc xóa lịch sử lệnh đã chạy trong phiên.")
                    .Executes(ctx => ShowHistory(ctx.Source, 15))
                    .Then(Commands.Literal("clear").Executes(ctx =>
                    {
                        ctx.Source.SubsystemConsole.CommandHistory.Clear();
                        ctx.Source.Console?.WriteSuccess("Cleared command history.");
                        return 1;
                    }))
                    .Then(Commands.Argument("limit", IntegerArgumentType.Integer(1, 128))
                        .Executes(ctx => ShowHistory(ctx.Source, IntegerArgumentType.GetInteger(ctx, "limit")))));
        }

        private static int ShowHistory(CommandSource source, int limit)
        {
            List<string> hist = source.SubsystemConsole.CommandHistory;
            if (hist.Count == 0) { source.Console?.WriteInfo("Command history is empty."); return 0; }
            int start = Math.Max(0, hist.Count - limit);
            for (int i = start; i < hist.Count; i++)
                source.Console?.WriteRichLine($"  <color=160,160,160>{i + 1}.</color> {hist[i]}");
            return hist.Count - start;
        }
    }
}
