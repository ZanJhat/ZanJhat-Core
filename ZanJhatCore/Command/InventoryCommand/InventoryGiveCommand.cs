using System;
using System.Linq;
using Game;

namespace ZanJhat.Core
{
    [Command("inv give", Description = "Gives block/item(s) to a player's inventory by block ID or class name.", Aliases = new[] { "give" }, Category = "Inventory")]
    public class InventoryGiveCommand : SyncCommand
    {
        [CommandParameter(0, Name = "block", Description = "Block contents ID (e.g. 4) or Block class/craftingId name (e.g. DiamondAxeBlock).")]
        public string BlockIdentifier { get; set; }

        [CommandParameter(1, Name = "count", IsRequired = false, Description = "Number of items to add.")]
        [RangeValidator(1, 9999)]
        public int Count { get; set; } = 1;

        [CommandOption("data", 'd', Description = "Block data/variant value.")]
        [RangeValidator(0, 65535)]
        public int Data { get; set; } = 0;

        [CommandOption("slot", 's', Description = "Target slot index (defaults to first available slot).")]
        public int? TargetSlot { get; set; }

        [CommandOption("target", 't', Description = "Target player (@s, @a, @p, @r, or player name).")]
        public PlayerTarget Target { get; set; } = PlayerTarget.Self;

        public override void Execute(IConsole console)
        {
            Block matchedBlock = ResolveBlock(BlockIdentifier);
            if (matchedBlock == null || matchedBlock is AirBlock)
            {
                throw new CommandException($"Block '{BlockIdentifier}' was not found.");
            }

            int value = Terrain.MakeBlockValue(matchedBlock.BlockIndex, 0, Data);
            var players = Target.Resolve(console);
            if (players.Count == 0)
            {
                throw new CommandException($"No target player found for '{Target}'.");
            }

            foreach (ComponentPlayer player in players)
            {
                IInventory inv = player.ComponentMiner?.Inventory;
                if (inv == null)
                    continue;

                int remaining = Count;
                if (TargetSlot.HasValue)
                {
                    int s = TargetSlot.Value;
                    if (s < 0 || s >= inv.SlotsCount)
                        throw new CommandException($"Slot {s} is out of range (0..{inv.SlotsCount - 1}).");

                    int cap = inv.GetSlotCapacity(s, value);
                    int cur = inv.GetSlotCount(s);
                    int toAdd = Math.Min(remaining, Math.Max(0, cap - cur));
                    if (toAdd > 0)
                    {
                        inv.AddSlotItems(s, value, toAdd);
                        remaining -= toAdd;
                    }
                }
                else
                {
                    for (int i = 0; i < inv.SlotsCount && remaining > 0; i++)
                    {
                        int curVal = inv.GetSlotValue(i);
                        int curCnt = inv.GetSlotCount(i);
                        if (curCnt == 0 || curVal == value)
                        {
                            int cap = inv.GetSlotCapacity(i, value);
                            int canAdd = Math.Min(remaining, Math.Max(0, cap - curCnt));
                            if (canAdd > 0)
                            {
                                inv.AddSlotItems(i, value, canAdd);
                                remaining -= canAdd;
                            }
                        }
                    }
                }

                int given = Count - remaining;
                console.WriteSuccess(
                    $"Gave {given}x {matchedBlock.GetType().Name} (ID {matchedBlock.BlockIndex}, Data {Data}) to {player.PlayerData?.Name ?? "Player"}.");
            }
        }

        private static Block ResolveBlock(string identifier)
        {
            if (string.IsNullOrWhiteSpace(identifier))
                return null;

            if (int.TryParse(identifier, out int id))
            {
                if (id >= 0 && id < BlocksManager.Blocks.Length)
                    return BlocksManager.Blocks[id];
                return null;
            }

            return BlocksManager.Blocks.FirstOrDefault(b =>
                       b != null &&
                       (string.Equals(b.GetType().Name, identifier, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(b.GetType().Name, identifier + "Block", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(b.CraftingId, identifier, StringComparison.OrdinalIgnoreCase)))
                   ?? BlocksManager.Blocks.FirstOrDefault(b =>
                       b != null &&
                       b.GetType().Name.Contains(identifier, StringComparison.OrdinalIgnoreCase));
        }
    }
}
