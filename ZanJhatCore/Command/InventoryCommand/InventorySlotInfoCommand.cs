using Game;

namespace ZanJhat.Core
{
    [Command("inv slot info", Description = "Displays block value, contents ID, data, durability, and count for a slot.", Category = "Inventory")]
    public class InventorySlotInfoCommand : SyncCommand
    {
        [CommandParameter(0, Name = "slot", IsRequired = false, Description = "Slot index (0..N) or 'a' for active slot.")]
        public string Slot { get; set; } = "a";

        public override void Execute(IConsole console)
        {
            ComponentMiner miner = RequireMiner(console);
            IInventory inventory = miner.Inventory;
            if (inventory == null)
            {
                throw new CommandException("Player has no inventory.");
            }

            int slotIndex;
            if (string.Equals(Slot, "a", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Slot, "active", System.StringComparison.OrdinalIgnoreCase))
            {
                slotIndex = inventory.ActiveSlotIndex;
            }
            else if (!int.TryParse(Slot, out slotIndex))
            {
                throw new CommandException($"Invalid slot '{Slot}'. Use 'a' (active) or a number from 0 to {inventory.SlotsCount - 1}.");
            }

            if (slotIndex < 0 || slotIndex >= inventory.SlotsCount)
            {
                throw new CommandException($"Slot index out of range. Valid range: 0 - {inventory.SlotsCount - 1}.");
            }

            int count = inventory.GetSlotCount(slotIndex);
            int value = inventory.GetSlotValue(slotIndex);
            int contents = Terrain.ExtractContents(value);
            int data = Terrain.ExtractData(value);
            Block block = BlocksManager.Blocks[contents];
            string blockName = block != null ? block.GetType().Name : "Unknown";
            string modPackage = ModEntityHelper.GetPackageName(block);

            console.WriteRichText(
                $"<color=95,235,255>Slot [{slotIndex}]</color>: " +
                $"Block=<color=255,230,85>{blockName}</color> ({modPackage}), " +
                $"Value={value}, Contents={contents}, Data={data}, Count={count}");
        }
    }
}
