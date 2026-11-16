using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Engine;
using Game;

namespace ZanJhat.Core
{
    /// <summary>
    /// Represents a world coordinate or angle that can be either absolute (e.g. <c>128.5</c>)
    /// or relative to the executing player's current position (e.g. <c>~</c>, <c>~10</c>, <c>~-5</c>).
    /// </summary>
    public readonly struct RelativeCoord : IFormattable
    {
        public float Value { get; }
        public bool IsRelative { get; }

        public RelativeCoord(float value, bool isRelative)
        {
            Value = value;
            IsRelative = isRelative;
        }

        public float Resolve(float origin) => IsRelative ? origin + Value : Value;

        public static RelativeCoord Parse(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                throw new FormatException("Coordinate cannot be empty.");

            string trimmed = input.Trim();
            if (trimmed == "~")
                return new RelativeCoord(0f, true);

            if (trimmed.StartsWith("~", StringComparison.Ordinal))
            {
                string offsetPart = trimmed.Substring(1);
                if (string.IsNullOrEmpty(offsetPart))
                    return new RelativeCoord(0f, true);

                if (float.TryParse(offsetPart, NumberStyles.Float, CultureInfo.InvariantCulture, out float offset))
                    return new RelativeCoord(offset, true);

                throw new FormatException($"Invalid relative coordinate '{input}'. Expected '~' or '~<number>'.");
            }

            if (float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out float absolute))
                return new RelativeCoord(absolute, false);

            throw new FormatException($"Invalid coordinate '{input}'. Expected a number or '~<offset>'.");
        }

        public override string ToString() => ToString(null, CultureInfo.InvariantCulture);

        public string ToString(string format, IFormatProvider formatProvider)
        {
            if (IsRelative)
            {
                return Math.Abs(Value) < 0.0001f
                    ? "~"
                    : $"~{Value.ToString(format ?? "0.##", formatProvider)}";
            }
            return Value.ToString(format ?? "0.##", formatProvider);
        }
    }

    public class RelativeCoordInputConverter : ScalarInputConverter<RelativeCoord>
    {
        public static readonly RelativeCoordInputConverter Instance = new RelativeCoordInputConverter();

        public override RelativeCoord Convert(string rawValue) => RelativeCoord.Parse(rawValue);
    }

    /// <summary>
    /// Represents a target selector for players (<c>@s</c>, <c>@a</c>, <c>@p</c>, <c>@r</c>, or a player name).
    /// </summary>
    public readonly struct PlayerTarget : IFormattable
    {
        public string Selector { get; }

        public static PlayerTarget Self => new PlayerTarget("@s");
        public static PlayerTarget All => new PlayerTarget("@a");

        public PlayerTarget(string selector)
        {
            Selector = string.IsNullOrWhiteSpace(selector) ? "@s" : selector.Trim();
        }

        public List<ComponentPlayer> Resolve(IConsole console) =>
            Resolve(console?.SubsystemConsole, console?.Executor);

        public List<ComponentPlayer> Resolve(SubsystemConsole subsystemConsole, ComponentConsole executor)
        {
            var results = new List<ComponentPlayer>();
            SubsystemPlayers subsystemPlayers = subsystemConsole?.m_subsystemPlayers;
            if (subsystemPlayers == null)
                return results;

            string sel = string.IsNullOrWhiteSpace(Selector) ? "@s" : Selector.Trim();

            if (string.Equals(sel, "@s", StringComparison.OrdinalIgnoreCase))
            {
                if (executor?.m_componentPlayer != null)
                    results.Add(executor.m_componentPlayer);
                else if (subsystemPlayers.ComponentPlayers.Count > 0)
                    results.Add(subsystemPlayers.ComponentPlayers[0]);
                return results;
            }

            if (string.Equals(sel, "@a", StringComparison.OrdinalIgnoreCase))
            {
                results.AddRange(subsystemPlayers.ComponentPlayers);
                return results;
            }

            if (string.Equals(sel, "@r", StringComparison.OrdinalIgnoreCase))
            {
                var list = subsystemPlayers.ComponentPlayers;
                if (list.Count > 0)
                {
                    int idx = subsystemConsole.m_random.Int(list.Count);
                    results.Add(list[idx]);
                }
                return results;
            }

            if (string.Equals(sel, "@p", StringComparison.OrdinalIgnoreCase))
            {
                Vector3 origin = executor?.m_componentBody?.Position ?? Vector3.Zero;
                ComponentPlayer nearest = subsystemPlayers.ComponentPlayers
                    .OrderBy(p => Vector3.DistanceSquared(p.ComponentBody?.Position ?? Vector3.Zero, origin))
                    .FirstOrDefault();
                if (nearest != null)
                    results.Add(nearest);
                return results;
            }

            // Match by exact or partial player name
            foreach (ComponentPlayer p in subsystemPlayers.ComponentPlayers)
            {
                if (string.Equals(p.PlayerData?.Name, sel, StringComparison.OrdinalIgnoreCase))
                {
                    results.Add(p);
                }
            }

            if (results.Count == 0)
            {
                foreach (ComponentPlayer p in subsystemPlayers.ComponentPlayers)
                {
                    if (p.PlayerData?.Name != null &&
                        p.PlayerData.Name.Contains(sel, StringComparison.OrdinalIgnoreCase))
                    {
                        results.Add(p);
                    }
                }
            }

            return results;
        }

        public override string ToString() => Selector ?? "@s";

        public string ToString(string format, IFormatProvider formatProvider) => ToString();
    }

    public class PlayerTargetInputConverter : ScalarInputConverter<PlayerTarget>
    {
        public static readonly PlayerTargetInputConverter Instance = new PlayerTargetInputConverter();

        public override PlayerTarget Convert(string rawValue) => new PlayerTarget(rawValue);
    }

    public class Vector2InputConverter : ScalarInputConverter<Vector2>
    {
        public static readonly Vector2InputConverter Instance = new Vector2InputConverter();

        public override Vector2 Convert(string rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
                throw new FormatException("Vector2 value cannot be empty (expected 'x,y').");

            string[] parts = rawValue.Split(',');
            if (parts.Length != 2)
                throw new FormatException($"Invalid Vector2 '{rawValue}'. Expected format 'x,y' (e.g. '10,20').");

            float x = float.Parse(parts[0].Trim(), CultureInfo.InvariantCulture);
            float y = float.Parse(parts[1].Trim(), CultureInfo.InvariantCulture);
            return new Vector2(x, y);
        }
    }

    public class Vector3InputConverter : ScalarInputConverter<Vector3>
    {
        public static readonly Vector3InputConverter Instance = new Vector3InputConverter();

        public override Vector3 Convert(string rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
                throw new FormatException("Vector3 value cannot be empty (expected 'x,y,z').");

            string[] parts = rawValue.Split(',');
            if (parts.Length != 3)
                throw new FormatException($"Invalid Vector3 '{rawValue}'. Expected format 'x,y,z' (e.g. '10,64,20').");

            float x = float.Parse(parts[0].Trim(), CultureInfo.InvariantCulture);
            float y = float.Parse(parts[1].Trim(), CultureInfo.InvariantCulture);
            float z = float.Parse(parts[2].Trim(), CultureInfo.InvariantCulture);
            return new Vector3(x, y, z);
        }
    }

    public class Point2InputConverter : ScalarInputConverter<Point2>
    {
        public static readonly Point2InputConverter Instance = new Point2InputConverter();

        public override Point2 Convert(string rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
                throw new FormatException("Point2 value cannot be empty (expected 'x,y').");

            string[] parts = rawValue.Split(',');
            if (parts.Length != 2)
                throw new FormatException($"Invalid Point2 '{rawValue}'. Expected format 'x,y'.");

            int x = int.Parse(parts[0].Trim(), CultureInfo.InvariantCulture);
            int y = int.Parse(parts[1].Trim(), CultureInfo.InvariantCulture);
            return new Point2(x, y);
        }
    }

    public class Point3InputConverter : ScalarInputConverter<Point3>
    {
        public static readonly Point3InputConverter Instance = new Point3InputConverter();

        public override Point3 Convert(string rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
                throw new FormatException("Point3 value cannot be empty (expected 'x,y,z').");

            string[] parts = rawValue.Split(',');
            if (parts.Length != 3)
                throw new FormatException($"Invalid Point3 '{rawValue}'. Expected format 'x,y,z'.");

            int x = int.Parse(parts[0].Trim(), CultureInfo.InvariantCulture);
            int y = int.Parse(parts[1].Trim(), CultureInfo.InvariantCulture);
            int z = int.Parse(parts[2].Trim(), CultureInfo.InvariantCulture);
            return new Point3(x, y, z);
        }
    }

    public class ColorInputConverter : ScalarInputConverter<Color>
    {
        public static readonly ColorInputConverter Instance = new ColorInputConverter();

        public override Color Convert(string rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
                return Color.White;

            string s = rawValue.Trim();

            // Named colors
            switch (s.ToLowerInvariant())
            {
                case "white": return Color.White;
                case "black": return Color.Black;
                case "red": return Color.Red;
                case "green": return Color.Green;
                case "blue": return Color.Blue;
                case "yellow": return Color.Yellow;
                case "cyan": return Color.Cyan;
                case "magenta": return Color.Magenta;
                case "orange": return Color.Orange;
                case "purple": return Color.Purple;
                case "pink": return Color.Pink;
                case "gray":
                case "grey": return Color.Gray;
                case "lightgray":
                case "lightgrey": return Color.LightGray;
                case "darkgray":
                case "darkgrey": return Color.DarkGray;
                case "accent": return ColorPalette.GameAccentColor;
            }

            // Hex format #RRGGBB or #RRGGBBAA
            if (s.StartsWith("#", StringComparison.Ordinal))
            {
                string hex = s.Substring(1);
                if (hex.Length == 6)
                {
                    byte r = byte.Parse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    byte g = byte.Parse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    byte b = byte.Parse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    return new Color(r, g, b, (byte)255);
                }
                if (hex.Length == 8)
                {
                    byte r = byte.Parse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    byte g = byte.Parse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    byte b = byte.Parse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    byte a = byte.Parse(hex.Substring(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    return new Color(r, g, b, a);
                }
            }

            // Comma-separated R,G,B or R,G,B,A
            string[] comps = s.Split(',');
            if (comps.Length == 3 || comps.Length == 4)
            {
                byte r = byte.Parse(comps[0].Trim(), CultureInfo.InvariantCulture);
                byte g = byte.Parse(comps[1].Trim(), CultureInfo.InvariantCulture);
                byte b = byte.Parse(comps[2].Trim(), CultureInfo.InvariantCulture);
                byte a = comps.Length == 4
                    ? byte.Parse(comps[3].Trim(), CultureInfo.InvariantCulture)
                    : (byte)255;
                return new Color(r, g, b, a);
            }

            throw new FormatException(
                $"Invalid Color '{rawValue}'. Use a color name (red, cyan, yellow...), '#RRGGBB', or 'R,G,B[,A]'.");
        }
    }
}
