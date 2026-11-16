using Game;

namespace ZanJhat.Core
{
    [Command("inv clear", Description = "Clears all items or a specific slot from a player's inventory.", Category = "Inventory")]
    public class InventoryClearCommand : SyncCommand
    {
        [CommandOption("slot", 's', Description = "Clear only a specific slot index.")]
        public int? Slot { get; set; }

        [CommandOption("target", 't', Description = "Target player (@s, @a, @p, @r, or player name).")]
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
                IInventory inv = player.ComponentMiner?.Inventory;
                if (inv == null)
                    continue;

                int removedTotal = 0;
                if (Slot.HasValue)
                {
                    int s = Slot.Value;
                    if (s < 0 || s >= inv.SlotsCount)
                        throw new CommandException($"Slot {s} is out of range (0..{inv.SlotsCount - 1}).");

                    int cnt = inv.GetSlotCount(s);
                    if (cnt > 0)
                        removedTotal += inv.RemoveSlotItems(s, cnt);
                }
                else
                {
                    for (int i = 0; i < inv.SlotsCount; i++)
                    {
                        int cnt = inv.GetSlotCount(i);
                        if (cnt > 0)
                            removedTotal += inv.RemoveSlotItems(i, cnt);
                    }
                }

                console.WriteSuccess($"Cleared {removedTotal} item(s) from {player.PlayerData?.Name ?? "Player"}'s inventory.");
            }
        }
    }
}
