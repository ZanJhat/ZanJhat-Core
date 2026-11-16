using System;

namespace ZanJhat.Core
{
    public class BoolScalarInputConverter : ScalarInputConverter<bool>
    {
        public static readonly BoolScalarInputConverter Instance = new BoolScalarInputConverter(true);

        private readonly bool m_valueWhenEmpty;

        public BoolScalarInputConverter(bool valueWhenEmpty = true)
        {
            m_valueWhenEmpty = valueWhenEmpty;
        }

        public override bool Convert(string rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
                return m_valueWhenEmpty;

            string trimmed = rawValue.Trim();
            if (bool.TryParse(trimmed, out bool result))
                return result;

            if (string.Equals(trimmed, "1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "on", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "yes", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "y", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "enable", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "enabled", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(trimmed, "0", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "off", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "no", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "n", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "disable", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "disabled", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            throw new FormatException($"Cannot convert '{rawValue}' to Boolean (expected true/false, on/off, 1/0).");
        }
    }
}
