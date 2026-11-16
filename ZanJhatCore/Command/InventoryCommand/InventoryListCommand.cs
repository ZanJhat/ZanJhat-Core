using Game;

namespace ZanJhat.Core
{
    [Command("inv list", Description = "Lists all non-empty slots in the player's inventory.", Category = "Inventory")]
    public class InventoryListCommand : SyncCommand
    {
        public override void Execute(IConsole console)
        {
            ComponentMiner miner = RequireMiner(console);
            IInventory inv = miner.Inventory;
            if (inv == null)
            {
                throw new CommandException("Player has no inventory.");
            }

            int nonEmptyCount = 0;
            for (int i = 0; i < inv.SlotsCount; i++)
            {
                int count = inv.GetSlotCount(i);
                if (count <= 0)
                    continue;

                nonEmptyCount++;
                int value = inv.GetSlotValue(i);
                int contents = Terrain.ExtractContents(value);
                int data = Terrain.ExtractData(value);
                Block block = BlocksManager.Blocks[contents];
                string activeMarker = (i == inv.ActiveSlotIndex) ? " <color=90,235,105>[ACTIVE]</color>" : "";

                console.WriteRichText(
                    $"  <color=95,235,255>[Slot {i}]</color> {block?.GetType().Name ?? "Unknown"} x{count} (Value={value}, ID={contents}, Data={data}){activeMarker}");
            }

            if (nonEmptyCount == 0)
            {
                console.WriteInfo("Inventory is completely empty.");
            }
        }
    }
}
