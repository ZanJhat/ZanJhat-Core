using System.Collections.Generic;

namespace ZanJhat.Core
{
    [Command("alias", Description = "Manages custom command shortcuts/macros (e.g. '/alias set day \"time set day\"').", Category = "System")]
    public class AliasCommand : ContainerCommandStub
    {
    }

    [Command("alias set", Description = "Creates or updates a command alias.", Category = "System")]
    public class AliasSetCommand : SyncCommand
    {
        [CommandParameter(0, Name = "name", Description = "Shortcut name (without leading slash).")]
        [NotEmptyValidator]
        public string Name { get; set; }

        [CommandParameter(1, Name = "expansion", Description = "Target command string to execute.")]
        public string[] ExpansionTokens { get; set; }

        public override void Execute(IConsole console)
        {
            string key = Name.Trim().TrimStart('/');
            string expansion = string.Join(" ", ExpansionTokens ?? new string[0]).Trim();
            if (string.IsNullOrWhiteSpace(expansion))
            {
                throw new CommandException("Alias expansion cannot be empty.");
            }

            console.SubsystemConsole.Aliases[key] = expansion;
            console.WriteSuccess($"Alias '/{key}' -> '{expansion}' saved.");
        }
    }

    [Command("alias remove", Description = "Removes an existing command alias.", Category = "System")]
    public class AliasRemoveCommand : SyncCommand
    {
        [CommandParameter(0, Name = "name", Description = "Alias name to remove.")]
        public string Name { get; set; }

        public override void Execute(IConsole console)
        {
            string key = Name.Trim().TrimStart('/');
            if (console.SubsystemConsole.Aliases.Remove(key))
            {
                console.WriteSuccess($"Alias '/{key}' removed.");
            }
            else
            {
                throw new CommandException($"Alias '/{key}' does not exist.");
            }
        }
    }

    [Command("alias list", Description = "Lists all active command aliases.", Category = "System")]
    public class AliasListCommand : SyncCommand
    {
        public override void Execute(IConsole console)
        {
            IDictionary<string, string> aliases = console.SubsystemConsole.Aliases;
            if (aliases.Count == 0)
            {
                console.WriteInfo("No custom aliases defined. Use '/alias set <name> <command>' to create one.");
                return;
            }

            foreach (KeyValuePair<string, string> kvp in aliases)
            {
                console.WriteRichText($"  <color=95,235,255>/{kvp.Key}</color> = <color=255,230,85>{kvp.Value}</color>");
            }
        }
    }
}
