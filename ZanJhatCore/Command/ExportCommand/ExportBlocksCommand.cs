using System.IO;

namespace ZanJhat.Core
{
    [Command("export blocks", Description = "Exports block database information to BlocksList.txt.", Category = "Tools")]
    public class ExportBlocksCommand : SyncCommand
    {
        [CommandParameter(0, Name = "skipInvalid", IsRequired = false, Description = "Skip invalid/air blocks.")]
        public bool SkipInvalid { get; set; } = true;

        [CommandParameter(1, Name = "includeMods", IsRequired = false, Description = "Include blocks added by mods.")]
        public bool IncludeMods { get; set; } = true;

        [CommandOption("file", 'f', Description = "Custom output file name inside the Export folder.")]
        public string FileName { get; set; } = "BlocksList.txt";

        public override void Execute(IConsole console)
        {
            string safeName = string.IsNullOrWhiteSpace(FileName) ? "BlocksList.txt" : Path.GetFileName(FileName);
            string filePath = Path.Combine(PathManager.ExportDirectory, safeName);

            Result<bool> result = GameDataExporter.ExportBlocks(filePath, SkipInvalid, IncludeMods);
            if (result.Success)
            {
                console.WriteSuccess($"Blocks exported to: {filePath}");
            }
            else
            {
                throw new CommandException($"Blocks export failed: {result.Error}");
            }
        }
    }
}
