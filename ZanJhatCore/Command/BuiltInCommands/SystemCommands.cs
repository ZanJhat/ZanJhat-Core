using System;
using System.Collections.Generic;

namespace ZanJhat.Core
{
    public sealed class SystemCommands : ICommandRegistrar
    {
        public void Register(CommandDispatcher<CommandSource> dispatcher)
        {
            dispatcher.Register(
                Commands.Literal("say", "Gửi thông báo văn bản hoặc RichText ra Console (chuẩn Minecraft).")
                    .Requires(s => s.HasPermission(2))
                    .Then(Commands.Argument("message", StringArgumentType.GreedyString())
                        .Executes(ctx =>
                        {
                            string message = StringArgumentType.GetString(ctx, "message");
                            string sender = string.IsNullOrEmpty(ctx.Source.Name) ? "Server" : ctx.Source.Name;
                            ctx.Source.Console?.WriteRichLine($"[{sender}] {message}");
                            return 1;
                        })));

            dispatcher.Register(
                Commands.Literal("clearlog", "Xóa toàn bộ log trên màn hình Console.")
                    .Executes(ctx =>
                    {
                        ctx.Source.Console?.Clear();
                        return 1;
                    }));

            dispatcher.Register(
                Commands.Literal("history", "Xem hoặc xóa lịch sử lệnh đã chạy trong phiên.")
                    .Executes(ctx => ShowHistory(ctx.Source, 15))
                    .Then(Commands.Literal("clear").Executes(ctx =>
                    {
                        if (ctx.Source.SubsystemConsole == null)
                            throw new CommandException("SubsystemConsole is unavailable.");

                        ctx.Source.SubsystemConsole.CommandHistory.Clear();
                        ctx.Source.Console?.WriteSuccess("Cleared command history.");
                        return 1;
                    }))
                    .Then(Commands.Argument("limit", IntegerArgumentType.Integer(1, 128))
                        .Executes(ctx => ShowHistory(ctx.Source, IntegerArgumentType.GetInteger(ctx, "limit")))));
        }

        private static int ShowHistory(CommandSource source, int limit)
        {
            if (source.SubsystemConsole == null)
                throw new CommandException("SubsystemConsole is unavailable.");

            List<string> hist = source.SubsystemConsole.CommandHistory;
            if (hist.Count == 0) { source.Console?.WriteInfo("Command history is empty."); return 0; }
            int start = Math.Max(0, hist.Count - limit);
            for (int i = start; i < hist.Count; i++)
                source.Console?.WriteRichLine($"  <color=160,160,160>{i + 1}.</color> {hist[i]}");
            return hist.Count - start;
        }
    }
}
