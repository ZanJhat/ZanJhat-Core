using Game;

namespace ZanJhat.Core
{
    [Command("gamemode", Description = "Changes the world's active GameMode.", Aliases = new[] { "gm" }, Category = "World")]
    public class GameModeCommand : SyncCommand
    {
        [CommandParameter(0, Name = "mode", Description = "Target GameMode (Creative, Survival, Challenging, Harmless, Cruel, Adventure).")]
        public GameMode Mode { get; set; }

        public override void Execute(IConsole console)
        {
            SubsystemGameInfo info = console.SubsystemConsole?.m_subsystemGameInfo;
            if (info?.WorldSettings == null)
            {
                throw new CommandException("WorldSettings is unavailable.");
            }

            GameMode oldMode = info.WorldSettings.GameMode;
            info.WorldSettings.GameMode = Mode;
            console.WriteSuccess($"GameMode changed from {oldMode} to {Mode}.");
        }
    }
}
