namespace ZanJhat.Core
{
    [Command("dm", Description = "Enables, disables, or toggles ZanJhat Core developer mode.", Aliases = new[] { "devmode" }, Category = "Dev")]
    public class DevModeCommand : SyncCommand
    {
        [CommandParameter(0, Name = "enable", IsRequired = false, Description = "Set true/false explicitly, or omit to toggle current state.")]
        public bool? Enable { get; set; }

        public override void Execute(IConsole console)
        {
            CoreSettingsManager.DevMode = Enable ?? !CoreSettingsManager.DevMode;
            string statusColor = CoreSettingsManager.DevMode ? "<color=90,235,105>ON</color>" : "<color=255,90,90>OFF</color>";
            console.WriteRichText($"Developer mode is now {statusColor}.");
        }
    }
}
