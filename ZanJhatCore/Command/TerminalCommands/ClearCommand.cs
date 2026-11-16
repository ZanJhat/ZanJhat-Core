namespace ZanJhat.Core
{
    [Command("clear", Description = "Clears all log messages from the terminal window.", Aliases = new[] { "cls" }, Category = "System")]
    public class ClearCommand : SyncCommand
    {
        public override void Execute(IConsole console)
        {
            console.Clear();
        }
    }
}
