using System;
using System.Collections.Generic;
using Game;

namespace ZanJhat.Core
{
    [Command("export furniture", Description = "Exports uncategorized world furniture designs into a .scfpack file.", Category = "Tools")]
    public class ExportFurnitureCommand : SyncCommand
    {
        [CommandOption("name", 'n', Description = "Custom furniture pack name prefix.")]
        public string PackPrefix { get; set; } = "Uncategorized_Export";

        public override void Execute(IConsole console)
        {
            if (console.Project == null)
            {
                throw new CommandException("No active world project found.");
            }

            SubsystemFurnitureBlockBehavior subsystemFurniture =
                console.Project.FindSubsystem<SubsystemFurnitureBlockBehavior>(true);

            var uncategorizedDesigns = new List<FurnitureDesign>();
            foreach (FurnitureDesign design in subsystemFurniture.m_furnitureDesigns)
            {
                if (design != null && design.FurnitureSet == null)
                {
                    uncategorizedDesigns.Add(design);
                }
            }

            if (uncategorizedDesigns.Count == 0)
            {
                console.WriteWarning("No uncategorized furniture designs were found in this world.");
                return;
            }

            string packName = $"{PackPrefix}_{DateTime.Now:yyyyMMdd_HHmmss}";
            string importedName = FurniturePacksManager.CreateFurniturePack(packName, uncategorizedDesigns);
            console.WriteSuccess($"Exported {uncategorizedDesigns.Count} furniture design(s) to '{importedName}.scfpack'.");
        }
    }
}
