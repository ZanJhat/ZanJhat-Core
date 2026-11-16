using System;
using System.Globalization;

namespace ZanJhat.Core
{
    public class EnumScalarInputConverter<T> : ScalarInputConverter<T>
        where T : struct, Enum
    {
        public override T Convert(string rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
                throw new FormatException($"Cannot convert empty value to {typeof(T).Name}.");

            if (long.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out long longVal))
            {
                return (T)Enum.ToObject(typeof(T), longVal);
            }

            if (Enum.TryParse<T>(rawValue, true, out T parsed))
            {
                return parsed;
            }

            string validChoices = string.Join(", ", Enum.GetNames(typeof(T)));
            throw new FormatException($"Invalid value '{rawValue}' for {typeof(T).Name}. Valid choices: {validChoices}.");
        }
    }
}
