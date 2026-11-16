using System;
using Engine;

namespace ZanJhat.Core
{
    [Command("echo", Description = "Prints formatted or colored text to the terminal (supports $var interpolation).", Category = "System")]
    public class EchoCommand : SyncCommand
    {
        [CommandParameter(0, Name = "message", Description = "Message words to print.")]
        public string[] Words { get; set; }

        [CommandOption("color", 'c', Description = "Output text color (name, #RRGGBB, or R,G,B).")]
        public Color TextColor { get; set; } = Color.White;

        public override void Execute(IConsole console)
        {
            string msg = Words != null ? string.Join(" ", Words) : string.Empty;
            string tag = ConsoleColorMapper.ToRichTextColorTag(TextColor);
            console.WriteRichText($"{tag}{msg}</color>");
        }
    }
}
