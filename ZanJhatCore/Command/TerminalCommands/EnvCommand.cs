using System.Collections.Generic;

namespace ZanJhat.Core
{
    [Command("env", Description = "Inspects or modifies terminal session variables (usable via $var or Option EnvironmentVariable).", Category = "System")]
    public class EnvCommand : ContainerCommandStub
    {
    }

    [Command("env set", Description = "Sets a terminal session environment variable.", Category = "System")]
    public class EnvSetCommand : SyncCommand
    {
        [CommandParameter(0, Name = "key", Description = "Variable name (e.g. ZANJHAT_PREVIEW or home).")]
        [NotEmptyValidator]
        public string Key { get; set; }

        [CommandParameter(1, Name = "value", Description = "Variable value.")]
        public string Value { get; set; }

        public override void Execute(IConsole console)
        {
            console.SubsystemConsole.EnvironmentVariables[Key.Trim()] = Value ?? string.Empty;
            console.WriteSuccess($"Set ${Key.Trim()} = \"{Value}\".");
        }
    }

    [Command("env unset", Description = "Removes a terminal session variable.", Category = "System")]
    public class EnvUnsetCommand : SyncCommand
    {
        [CommandParameter(0, Name = "key", Description = "Variable name to remove.")]
        public string Key { get; set; }

        public override void Execute(IConsole console)
        {
            if (console.SubsystemConsole.EnvironmentVariables.Remove(Key.Trim()))
            {
                console.WriteSuccess($"Removed variable ${Key.Trim()}.");
            }
            else
            {
                throw new CommandException($"Variable '${Key}' is not set.");
            }
        }
    }

    [Command("env list", Description = "Lists all custom and dynamic session variables.", Category = "System")]
    public class EnvListCommand : SyncCommand
    {
        public override void Execute(IConsole console)
        {
            IReadOnlyDictionary<string, string> vars = console.SubsystemConsole.BuildEffectiveVariables(console.Executor);
            console.WriteRichText("<color=255,230,85>Active Session & Dynamic Variables:</color>");
            foreach (KeyValuePair<string, string> kvp in vars)
            {
                console.WriteRichText($"  <color=95,235,255>${kvp.Key}</color> = {kvp.Value}");
            }
        }
    }
}
