using System;
using System.Collections.Generic;

namespace ZanJhat.Core
{
    [Command("history", Description = "Displays or clears the session's executed command history.", Category = "System")]
    public class HistoryCommand : SyncCommand
    {
        [CommandOption("clear", 'c', Description = "Clear all recorded command history.")]
        public bool Clear { get; set; }

        [CommandOption("limit", 'n', Description = "Maximum number of recent commands to display.")]
        [RangeValidator(1, 200)]
        public int Limit { get; set; } = 20;

        public override void Execute(IConsole console)
        {
            SubsystemConsole sub = console.SubsystemConsole;
            if (sub == null)
                return;

            if (Clear)
            {
                sub.CommandHistory.Clear();
                console.WriteSuccess("Command history cleared.");
                return;
            }

            IReadOnlyList<string> history = sub.CommandHistory;
            if (history.Count == 0)
            {
                console.WriteInfo("Command history is empty.");
                return;
            }

            int start = Math.Max(0, history.Count - Limit);
            for (int i = start; i < history.Count; i++)
            {
                console.WriteRichText($"  <color=140,145,155>#{i + 1}</color> <color=95,235,255>{history[i]}</color>");
            }
        }
    }
}
