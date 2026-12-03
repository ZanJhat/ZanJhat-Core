using System;
using System.Collections.Generic;
using System.Linq;

namespace ZanJhat.Core
{
    /// <summary>
    /// Lệnh <c>/help [command]</c> đọc trực tiếp cú pháp từ cây lệnh Mojang Brigadier 1.3.11
    /// thông qua <see cref="CommandDispatcher{TSource}.GetSmartUsage" /> và <see cref="CommandDispatcher{TSource}.GetAllUsage" />.
    /// </summary>
    public sealed class HelpCommand : ICommandRegistrar
    {
        public void Register(CommandDispatcher<CommandSource> dispatcher)
        {
            LiteralCommandNode<CommandSource> helpNode = dispatcher.Register(
                Commands.Literal("help", "Hiển thị danh sách lệnh hoặc cú pháp chi tiết của một lệnh.")
                    .Executes(ctx => ShowAll(dispatcher, ctx.Source))
                    .Then(Commands.Argument("command", StringArgumentType.GreedyString())
                        .Suggests((ctx, builder) =>
                        {
                            foreach (CommandNode<CommandSource> node in dispatcher.Root.Children)
                            {
                                if (node.CanUse(ctx.Source) && node.Name.StartsWith(builder.Remaining, StringComparison.OrdinalIgnoreCase))
                                    builder.Suggest(node.Name, node.Description);
                            }
                            return builder.BuildFuture();
                        })
                        .Executes(ctx => ShowSpecific(dispatcher, ctx.Source, StringArgumentType.GetString(ctx, "command")))));

            Commands.RegisterAlias(dispatcher, "?", helpNode);
        }

        private static int ShowAll(CommandDispatcher<CommandSource> dispatcher, CommandSource source)
        {
            IConsole console = source.Console;
            Dictionary<CommandNode<CommandSource>, string> usages = dispatcher.GetSmartUsage(dispatcher.Root, source);
            console?.WriteRichLine("<color=90,235,255>=== ZanJhat Core Command System (Brigadier 1.3.11) ===</color>");
            foreach (KeyValuePair<CommandNode<CommandSource>, string> kv in usages.OrderBy(k => k.Key.Name, StringComparer.OrdinalIgnoreCase))
            {
                string desc = string.IsNullOrEmpty(kv.Key.Description) ? string.Empty : $" <color=160,160,160>- {kv.Key.Description}</color>";
                console?.WriteRichLine($"  <color=255,230,100>/{kv.Value}</color>{desc}");
            }
            return usages.Count;
        }

        private static int ShowSpecific(CommandDispatcher<CommandSource> dispatcher, CommandSource source, string query)
        {
            IConsole console = source.Console;
            ParseResults<CommandSource> parse = dispatcher.Parse(query.TrimStart('/'), source);
            if (parse.Context.Nodes.Count == 0)
                throw new CommandException($"Unknown command '{query}'. Type '/help' to list all commands.");

            CommandNode<CommandSource> target = parse.Context.Nodes[parse.Context.Nodes.Count - 1].Node;
            if (target.Redirect != null)
                target = target.Redirect;

            string[] allUsage = dispatcher.GetAllUsage(target, source, restricted: true);
            string basePath = string.Join(" ", dispatcher.GetPath(target));

            console?.WriteRichLine($"<color=90,235,255>=== /{basePath} ===</color>");
            if (!string.IsNullOrEmpty(target.Description))
                console?.WriteInfo(target.Description);

            if (allUsage.Length == 0)
            {
                console?.WriteRichLine($"  <color=255,230,100>/{basePath}</color>");
                return 1;
            }

            foreach (string u in allUsage)
            {
                string full = string.IsNullOrEmpty(u) ? $"/{basePath}" : $"/{basePath} {u}";
                console?.WriteRichLine($"  <color=255,230,100>{full}</color>");
            }
            return allUsage.Length;
        }
    }
}
