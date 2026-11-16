using System;
using Engine;

namespace ZanJhat.Core
{
    /// <summary>
    /// Maps <see cref="ConsoleColor" /> values to visually balanced <see cref="Color" /> palettes
    /// and <see cref="RichTextParser" /> tags for the Survivalcraft 2 dark terminal UI.
    /// </summary>
    public static class ConsoleColorMapper
    {
        public static Color ToEngineColor(ConsoleColor consoleColor)
        {
            switch (consoleColor)
            {
                case ConsoleColor.Black: return new Color(30, 30, 30);
                case ConsoleColor.DarkBlue: return new Color(59, 120, 255);
                case ConsoleColor.DarkGreen: return new Color(50, 175, 65);
                case ConsoleColor.DarkCyan: return new Color(60, 195, 210);
                case ConsoleColor.DarkRed: return new Color(215, 60, 60);
                case ConsoleColor.DarkMagenta: return new Color(185, 85, 215);
                case ConsoleColor.DarkYellow: return new Color(230, 180, 50);
                case ConsoleColor.Gray: return new Color(200, 200, 200);
                case ConsoleColor.DarkGray: return new Color(140, 145, 155);
                case ConsoleColor.Blue: return new Color(100, 165, 255);
                case ConsoleColor.Green: return new Color(90, 235, 105);
                case ConsoleColor.Cyan: return new Color(95, 235, 255);
                case ConsoleColor.Red: return new Color(255, 90, 90);
                case ConsoleColor.Magenta: return new Color(235, 115, 255);
                case ConsoleColor.Yellow: return new Color(255, 230, 85);
                case ConsoleColor.White: return Color.White;
                default: return Color.White;
            }
        }

        public static string ToRichTextColorTag(ConsoleColor consoleColor)
        {
            Color c = ToEngineColor(consoleColor);
            return $"<color={c.R},{c.G},{c.B},{c.A}>";
        }

        public static string ToRichTextColorTag(Color c)
        {
            return $"<color={c.R},{c.G},{c.B},{c.A}>";
        }
    }
}
