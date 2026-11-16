using System.Globalization;
using Engine;
using Game;

namespace ZanJhat.Core
{
    [Command("position", Description = "Displays the player's current coordinates, block cell, and look angles.", Aliases = new[] { "pos", "where" }, Category = "Player")]
    public class PositionCommand : SyncCommand
    {
        [CommandOption("copy", 'c', Description = "Copy the formatted coordinates to the system clipboard.")]
        public bool CopyToClipboard { get; set; }

        [CommandOption("target", 't', Description = "Inspect position of a specific player (@s, @p, @r, or name).")]
        public PlayerTarget Target { get; set; } = PlayerTarget.Self;

        public override void Execute(IConsole console)
        {
            var players = Target.Resolve(console);
            if (players.Count == 0)
            {
                throw new CommandException($"No player found matching '{Target}'.");
            }

            foreach (ComponentPlayer player in players)
            {
                ComponentBody body = player.ComponentBody ?? player.Entity?.FindComponent<ComponentBody>();
                if (body == null)
                    continue;

                Vector3 pos = body.Position;
                Point3 cell = Terrain.ToCell(pos);
                Point2 chunk = Terrain.ToChunk(pos.XZ);

                string coordText = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0:0.0} {1:0.0} {2:0.0}",
                    pos.X, pos.Y, pos.Z);

                console.WriteRichText(
                    $"<color=95,235,255>{player.PlayerData?.Name ?? "Player"}</color> Position: " +
                    $"<color=90,235,105>{pos.X:0.0}, {pos.Y:0.0}, {pos.Z:0.0}</color> " +
                    $"| Cell: ({cell.X}, {cell.Y}, {cell.Z}) | Chunk: ({chunk.X}, {chunk.Y})");

                if (CopyToClipboard)
                {
                    ClipboardManager.ClipboardString = coordText;
                    console.WriteInfo($"Copied '{coordText}' to clipboard.");
                }
            }
        }
    }
}
