using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ZanJhat.Core
{
    /// <summary>
    /// Validates that a numeric command input lies within the specified inclusive [Min, Max] range.
    /// Can be applied directly as an attribute on a command property.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class RangeValidatorAttribute : Attribute, IInputValidator
    {
        public double Min { get; }
        public double Max { get; }

        public RangeValidatorAttribute(double min, double max)
        {
            Min = min;
            Max = max;
        }

        public IEnumerable<InputValidationError> Validate(object value)
        {
            if (value == null)
                yield break;

            if (value is IConvertible convertible)
            {
                double num = convertible.ToDouble(CultureInfo.InvariantCulture);
                if (num < Min || num > Max)
                {
                    yield return new InputValidationError(
                        $"Value must be between {Min.ToString(CultureInfo.InvariantCulture)} and {Max.ToString(CultureInfo.InvariantCulture)} (provided: {num.ToString(CultureInfo.InvariantCulture)}).");
                }
            }
        }
    }

    /// <summary>
    /// Validates that a string input is not null or whitespace.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class NotEmptyValidatorAttribute : Attribute, IInputValidator
    {
        public IEnumerable<InputValidationError> Validate(object value)
        {
            if (value is string str && string.IsNullOrWhiteSpace(str))
            {
                yield return new InputValidationError("Value cannot be empty or whitespace.");
            }
        }
    }

    /// <summary>
    /// Validates that a string input matches a regular expression pattern.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class RegexValidatorAttribute : Attribute, IInputValidator
    {
        public string Pattern { get; }
        public string CustomMessage { get; set; }

        public RegexValidatorAttribute(string pattern)
        {
            Pattern = pattern;
        }

        public IEnumerable<InputValidationError> Validate(object value)
        {
            if (value is string str && !Regex.IsMatch(str, Pattern))
            {
                yield return new InputValidationError(
                    CustomMessage ?? $"Value '{str}' does not match required pattern '{Pattern}'.");
            }
        }
    }
}
