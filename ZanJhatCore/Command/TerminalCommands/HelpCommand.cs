using System;
using System.Collections.Generic;
using System.Linq;

namespace ZanJhat.Core
{
    [Command("help", Description = "Displays an overview of all registered commands or detailed help for a specific command.", Aliases = new[] { "?" }, Category = "System")]
    public class HelpCommand : SyncCommand
    {
        [CommandParameter(0, Name = "command", IsRequired = false, Description = "Command name to inspect (e.g. 'tp', 'inv slot info').")]
        public string[] TargetCommandTokens { get; set; }

        [CommandOption("category", 'c', Description = "Filter command list by category (System, Player, Inventory, World, Effect, Tools, Dev).")]
        public string CategoryFilter { get; set; }

        public override void Execute(IConsole console)
        {
            TerminalApplication app = CommandManager.Application;
            if (app == null)
                return;

            if (TargetCommandTokens != null && TargetCommandTokens.Length > 0)
            {
                string targetName = string.Join(" ", TargetCommandTokens).TrimStart('/');
                CommandDescriptor found = app.Root.TryFindCommand(targetName);
                if (found == null)
                {
                    throw new CommandException($"Unknown command '{targetName}'. Run '/help' to list all commands.");
                }

                ICommand sample = null;
                var defaults = new Dictionary<CommandInputDescriptor, object>();
                try
                {
                    sample = app.TypeInstantiator.CreateInstance(found);
                    foreach (CommandInputDescriptor input in found.Inputs)
                    {
                        defaults[input] = input.Property.GetValue(sample);
                    }
                }
                catch
                {
                    // Ignore
                }

                var helpCtx = new HelpContext(app.Metadata, app.Root, found, defaults);
                console.WriteHelp(helpCtx);
                return;
            }

            // Print grouped overview of all top-level commands
            console.WriteRichText(
                $"<color=95,235,255>{app.Metadata.Title}</color> <color=255,230,85>{app.Metadata.Version}</color> - Type <color=255,230,85>/help <command></color> or <color=255,230,85>/<command> --help</color> for details.");

            IEnumerable<CommandDescriptor> topCommands = app.Root.GetChildCommands(null);
            if (!string.IsNullOrWhiteSpace(CategoryFilter))
            {
                topCommands = topCommands.Where(c =>
                    string.Equals(c.Category, CategoryFilter, StringComparison.OrdinalIgnoreCase));
            }

            var grouped = topCommands
                .GroupBy(c => c.Category ?? "General", StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase);

            foreach (var group in grouped)
            {
                console.WriteRichText($"<color=255,230,85>[{group.Key.ToUpperInvariant()}]</color>");
                foreach (CommandDescriptor cmd in group.OrderBy(c => c.Name))
                {
                    string aliasText = (cmd.Aliases != null && cmd.Aliases.Count > 0)
                        ? $" <color=140,145,155>({string.Join(", ", cmd.Aliases.Select(a => "/" + a))})</color>"
                        : "";

                    console.WriteRichText(
                        $"  <color=95,235,255>/{cmd.Name}</color>{aliasText} - {cmd.Description}");
                }
            }
        }
    }
}
