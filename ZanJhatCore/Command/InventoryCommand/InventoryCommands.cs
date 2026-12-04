using System;
using System.Collections.Generic;
using Game;

namespace ZanJhat.Core
{
    /// <summary>
    /// Nhóm lệnh quản lý túi đồ chuẩn Mojang Brigadier 1.3.11:
    /// <c>/give</c>, <c>/clear</c> (chuẩn Minecraft), cùng tiện ích SC2 <c>/inv list</c>, <c>/inv slot info</c>.
    /// </summary>
    public sealed class InventoryCommands : ICommandRegistrar
    {
        public void Register(CommandDispatcher<CommandSource> dispatcher)
        {
            // /give <targets> <block> [count] [data] (chuẩn Minecraft)
            dispatcher.Register(
                Commands.Literal("give", "Cấp vật phẩm/block vào túi đồ người chơi (chuẩn Minecraft).")
                    .Requires(s => s.HasPermission(2))
                    .Then(Commands.Argument("targets", EntitySelectorArgumentType.Entities())
                        .Then(Commands.Argument("block", BlockArgumentType.Block())
                            .Executes(ctx => DoGive(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), BlockArgumentType.GetBlock(ctx, "block"), 1, 0))
                            .Then(Commands.Argument("count", IntegerArgumentType.Integer(1, 9999))
                                .Executes(ctx => DoGive(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), BlockArgumentType.GetBlock(ctx, "block"), IntegerArgumentType.GetInteger(ctx, "count"), 0))
                                .Then(Commands.Argument("data", IntegerArgumentType.Integer(0, 65535))
                                    .Executes(ctx => DoGive(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), BlockArgumentType.GetBlock(ctx, "block"), IntegerArgumentType.GetInteger(ctx, "count"), IntegerArgumentType.GetInteger(ctx, "data"))))))));

            // /clear [targets] [block] [maxCount] (chuẩn Minecraft)
            dispatcher.Register(
                Commands.Literal("clear", "Xóa vật phẩm trong túi đồ người chơi (chuẩn Minecraft).")
                    .Requires(s => s.HasPermission(2))
                    .Executes(ctx => DoClear(ctx.Source, EntitySelector.Self, null, -1))
                    .Then(Commands.Argument("targets", EntitySelectorArgumentType.Entities())
                        .Executes(ctx => DoClear(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), null, -1))
                        .Then(Commands.Argument("block", BlockArgumentType.Block())
                            .Executes(ctx => DoClear(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), BlockArgumentType.GetBlock(ctx, "block"), -1))
                            .Then(Commands.Argument("maxCount", IntegerArgumentType.Integer(0))
                                .Executes(ctx => DoClear(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets"), BlockArgumentType.GetBlock(ctx, "block"), IntegerArgumentType.GetInteger(ctx, "maxCount")))))));

            // Tiện ích kiểm tra túi đồ SC2
            dispatcher.Register(
                Commands.Literal("inv", "Kiểm tra danh sách và chi tiết ô túi đồ của người chơi.")
                    .Requires(s => s.HasPermission(2))
                    .Then(Commands.Literal("list")
                        .Executes(ctx => DoList(ctx.Source, EntitySelector.Self))
                        .Then(Commands.Argument("targets", EntitySelectorArgumentType.Entities())
                            .Executes(ctx => DoList(ctx.Source, EntitySelectorArgumentType.GetSelector(ctx, "targets")))))
                    .Then(Commands.Literal("slot")
                        .Then(Commands.Literal("info")
                            .Executes(ctx => DoSlotInfo(ctx.Source, null))
                            .Then(Commands.Argument("slot", IntegerArgumentType.Integer(0, 64))
                                .Executes(ctx => DoSlotInfo(ctx.Source, IntegerArgumentType.GetInteger(ctx, "slot")))))));
        }

        private static int GetWritableSlotsCount(IInventory inv) =>
            inv is ComponentCreativeInventory creative ? creative.OpenSlotsCount : inv.SlotsCount;

        private static int DoGive(CommandSource source, EntitySelector selector, Block block, int count, int data)
        {
            if (block == null || block is AirBlock)
                throw new CommandException("Cannot give AirBlock.");

            int value = Terrain.MakeBlockValue(block.BlockIndex, 0, data);
            List<ComponentPlayer> players = selector.ResolvePlayers(source);
            if (players.Count == 0) throw new CommandException($"No target player found for '{selector}'.");

            int totalGiven = 0;
            foreach (ComponentPlayer player in players)
            {
                IInventory inv = player.ComponentMiner?.Inventory;
                if (inv == null) continue;
                int remaining = count;
                int slotsCount = GetWritableSlotsCount(inv);
                for (int i = 0; i < slotsCount && remaining > 0; i++)
                {
                    int curVal = inv.GetSlotValue(i);
                    int curCnt = inv.GetSlotCount(i);
                    if (curCnt == 0 || curVal == value)
                    {
                        int canAdd = Math.Min(remaining, Math.Max(0, inv.GetSlotCapacity(i, value) - curCnt));
                        if (canAdd > 0) { inv.AddSlotItems(i, value, canAdd); remaining -= canAdd; }
                    }
                }
                int given = count - remaining;
                totalGiven += given;
                source.Console?.WriteSuccess($"Gave {given}x {block.GetType().Name} (ID {block.BlockIndex}, Data {data}) to {player.PlayerData?.Name ?? "Player"}.");
            }
            return totalGiven;
        }

        private static int DoClear(CommandSource source, EntitySelector selector, Block filterBlock, int maxCount)
        {
            List<ComponentPlayer> players = selector.ResolvePlayers(source);
            if (players.Count == 0) throw new CommandException($"No target player found for '{selector}'.");

            bool testOnly = maxCount == 0;
            int totalAffected = 0;

            foreach (ComponentPlayer player in players)
            {
                IInventory inv = player.ComponentMiner?.Inventory;
                if (inv == null) continue;

                int remainingLimit = maxCount;
                int playerAffected = 0;
                int slotsCount = GetWritableSlotsCount(inv);

                for (int i = 0; i < slotsCount; i++)
                {
                    int cnt = inv.GetSlotCount(i);
                    if (cnt <= 0) continue;

                    if (filterBlock != null)
                    {
                        int val = inv.GetSlotValue(i);
                        if (Terrain.ExtractContents(val) != filterBlock.BlockIndex)
                            continue;
                    }

                    if (testOnly)
                    {
                        playerAffected += cnt;
                        continue;
                    }

                    int toRemove = remainingLimit < 0 ? cnt : Math.Min(cnt, remainingLimit);
                    if (toRemove > 0)
                    {
                        inv.RemoveSlotItems(i, toRemove);
                        playerAffected += toRemove;
                        if (remainingLimit > 0)
                        {
                            remainingLimit -= toRemove;
                            if (remainingLimit <= 0) break;
                        }
                    }
                }

                totalAffected += playerAffected;
                string playerName = player.PlayerData?.Name ?? "Player";
                if (testOnly)
                    source.Console?.WriteInfo($"Found {playerAffected} matching item(s) on {playerName}.");
                else
                    source.Console?.WriteSuccess($"Removed {playerAffected} item(s) from {playerName}.");
            }

            if (totalAffected == 0)
                throw new CommandException("No items were found to clear.");

            return totalAffected;
        }

        private static int DoList(CommandSource source, EntitySelector selector)
        {
            List<ComponentPlayer> players = selector.ResolvePlayers(source);
            if (players.Count == 0) throw new CommandException($"No target player found for '{selector}'.");

            int shown = 0;
            foreach (ComponentPlayer player in players)
            {
                IInventory inv = player.ComponentMiner?.Inventory;
                if (inv == null) continue;
                source.Console?.WriteInfo($"Inventory of {player.PlayerData?.Name ?? "Player"}:");
                int slotsCount = GetWritableSlotsCount(inv);
                for (int i = 0; i < slotsCount; i++)
                {
                    int cnt = inv.GetSlotCount(i);
                    if (cnt <= 0) continue;
                    int val = inv.GetSlotValue(i);
                    int id = Terrain.ExtractContents(val);
                    Block b = BlocksManager.Blocks[id];
                    source.Console?.WriteRichLine($"  [{i}] <color=255,230,100>{b.GetType().Name}</color> x{cnt} (ID {id}, Data {Terrain.ExtractData(val)})");
                    shown++;
                }
            }
            return shown;
        }

        private static int DoSlotInfo(CommandSource source, int? slotOpt)
        {
            ComponentPlayer player = source.RequirePlayer();
            IInventory inv = player.ComponentMiner?.Inventory;
            if (inv == null) throw new CommandException("Active player has no inventory.");

            int slot = slotOpt ?? inv.ActiveSlotIndex;
            if (slot < 0 || slot >= inv.SlotsCount) throw new CommandException($"Slot {slot} out of range.");

            int val = inv.GetSlotValue(slot);
            int cnt = inv.GetSlotCount(slot);
            if (cnt <= 0 || val == 0)
            {
                source.Console?.WriteInfo($"Slot {slot} is empty.");
                return 0;
            }

            int id = Terrain.ExtractContents(val);
            int data = Terrain.ExtractData(val);
            Block block = BlocksManager.Blocks[id];
            source.Console?.WriteInfo($"Slot {slot}: {block.GetType().Name} | Value={val}, ID={id}, Data={data}, Count={cnt}, Durability={block.GetDurability(val)}");
            return 1;
        }
    }
}
