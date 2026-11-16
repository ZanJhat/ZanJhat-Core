using Game;

namespace ZanJhat.Core
{
    [Command("dat", Description = "Damages or repairs the item/tool in the player's active hotbar slot.", Aliases = new[] { "damagetool" }, Category = "Inventory")]
    public class DamageActiveToolCommand : SyncCommand
    {
        [CommandParameter(0, Name = "count", IsRequired = false, Description = "Amount of durability damage to inflict.")]
        [RangeValidator(0, 100000)]
        public int Count { get; set; } = 1;

        [CommandOption("repair", 'r', Description = "Fully repair the active tool instead of damaging it.")]
        public bool Repair { get; set; }

        public override void Execute(IConsole console)
        {
            ComponentMiner miner = RequireMiner(console);
            IInventory inventory = miner.Inventory;
            if (inventory == null)
            {
                throw new CommandException("Active player has no inventory.");
            }

            int slot = inventory.ActiveSlotIndex;
            int slotCount = inventory.GetSlotCount(slot);
            int value = inventory.GetSlotValue(slot);

            if (slotCount <= 0 || value == 0)
            {
                throw new CommandException("Active hotbar slot is empty.");
            }

            int contents = Terrain.ExtractContents(value);
            Block block = BlocksManager.Blocks[contents];
            int durability = block.GetDurability(value);

            if (durability <= 0)
            {
                throw new CommandException($"Item '{block.GetDisplayName(console.SubsystemConsole.m_subsystemTerrain, value)}' does not have durability.");
            }

            if (Repair)
            {
                int repairedValue = block.SetDamage(value, 0);
                inventory.RemoveSlotItems(slot, slotCount);
                inventory.AddSlotItems(slot, repairedValue, slotCount);
                console.WriteSuccess($"Repaired active tool to full durability ({durability} / {durability}).");
                return;
            }

            miner.DamageActiveTool(Count);

            int updatedValue = inventory.GetSlotValue(slot);
            int updatedCount = inventory.GetSlotCount(slot);
            if (updatedCount <= 0 || updatedValue == 0)
            {
                console.WriteWarning("Active tool broke!");
                return;
            }

            int damage = block.GetDamage(updatedValue);
            console.WriteInfo($"Remaining durability: {durability - damage} / {durability}");
        }
    }
}
