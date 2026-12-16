using System;
using System.Collections.Generic;
using System.IO;
using Game;

namespace ZanJhat.Core
{
    public sealed class ExportCommands : ICommandRegistrar
    {
        public void Register(CommandDispatcher<CommandSource> dispatcher)
        {
            dispatcher.Register(
                Commands.Literal("export", "Xuất dữ liệu block hoặc đồ nội thất chưa phân loại ra tệp ngoài.")
                    .Requires(s => s.HasPermission(2))
                    .Then(Commands.Literal("blocks")
                        .Executes(ctx => DoExportBlocks(ctx.Source, true, true, "BlocksList.txt"))
                        .Then(Commands.Argument("skipInvalid", BoolArgumentType.Bool())
                            .Executes(ctx => DoExportBlocks(ctx.Source, BoolArgumentType.GetBool(ctx, "skipInvalid"), true, "BlocksList.txt"))
                            .Then(Commands.Argument("includeMods", BoolArgumentType.Bool())
                                .Executes(ctx => DoExportBlocks(ctx.Source, BoolArgumentType.GetBool(ctx, "skipInvalid"), BoolArgumentType.GetBool(ctx, "includeMods"), "BlocksList.txt"))
                                .Then(Commands.Argument("fileName", StringArgumentType.String())
                                    .Executes(ctx => DoExportBlocks(ctx.Source, BoolArgumentType.GetBool(ctx, "skipInvalid"), BoolArgumentType.GetBool(ctx, "includeMods"), StringArgumentType.GetString(ctx, "fileName")))))))
                    .Then(Commands.Literal("furniture")
                        .Executes(ctx => DoExportFurniture(ctx.Source, "Uncategorized_Export"))
                        .Then(Commands.Argument("prefix", StringArgumentType.String())
                            .Executes(ctx => DoExportFurniture(ctx.Source, StringArgumentType.GetString(ctx, "prefix"))))));
        }

        private static int DoExportBlocks(CommandSource source, bool skipInvalid, bool includeMods, string fileName)
        {
            string safeName = SanitizeFileName(fileName, "BlocksList.txt", true);
            string filePath = Path.Combine(PathManager.ExportDirectory, safeName);
            Result<bool> result = GameDataExporter.ExportBlocks(filePath, skipInvalid, includeMods);
            if (!result.Success)
                throw new CommandException($"Blocks export failed: {result.Error}");

            source.Console?.WriteSuccess($"Blocks exported to: {filePath}");
            return 1;
        }

        private static int DoExportFurniture(CommandSource source, string prefix)
        {
            if (source.Project == null) throw new CommandException("No active world project found.");
            SubsystemFurnitureBlockBehavior furniture = source.Project.FindSubsystem<SubsystemFurnitureBlockBehavior>(true);

            List<FurnitureDesign> designs = new List<FurnitureDesign>();
            foreach (FurnitureDesign d in furniture.m_furnitureDesigns)
            {
                if (d != null && d.FurnitureSet == null)
                    designs.Add(d);
            }

            if (designs.Count == 0)
            {
                source.Console?.WriteWarning("No uncategorized furniture designs found.");
                return 0;
            }

            prefix = SanitizeFileName(prefix, "Uncategorized_Export", false);

            string packName = $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss}";
            string importedName = FurniturePacksManager.CreateFurniturePack(packName, designs);
            source.Console?.WriteSuccess($"Exported {designs.Count} furniture design(s) to '{importedName}.scfpack'.");
            return designs.Count;
        }

        // Lọc ký tự phân tách thư mục (\ và /) cùng ký tự không hợp lệ trên cả Windows lẫn Android/Linux, đồng thời chặn "." và "..".
        private static string SanitizeFileName(string rawName, string fallback, bool extractFileNameOnly)
        {
            if (string.IsNullOrWhiteSpace(rawName))
                return fallback;

            string cleaned = rawName.Trim();
            if (extractFileNameOnly)
            {
                cleaned = cleaned.Replace('\\', '/');
                cleaned = Path.GetFileName(cleaned);
            }

            foreach (char invalid in Path.GetInvalidFileNameChars())
                cleaned = cleaned.Replace(invalid, '_');

            cleaned = cleaned.Replace('\\', '_').Replace('/', '_').Replace(':', '_');

            if (string.IsNullOrWhiteSpace(cleaned) || cleaned == "." || cleaned == ".." || cleaned.Trim('.', '_', ' ').Length == 0)
                return fallback;

            return cleaned;
        }
    }
}
