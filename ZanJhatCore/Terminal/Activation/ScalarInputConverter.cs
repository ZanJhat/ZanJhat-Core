using System.Collections.Generic;
using System.Linq;

namespace ZanJhat.Core
{
    /// <summary>
    /// Base type for scalar (single-value) input converters.
    /// </summary>
    public abstract class ScalarInputConverter<T> : InputConverter<T>
    {
        public override bool CanConvertSequence => false;

        public abstract T Convert(string rawValue);

        public sealed override T Convert(IReadOnlyList<string> rawValues)
        {
            if (rawValues == null || rawValues.Count == 0)
                return Convert((string)null);

            if (rawValues.Count == 1)
                return Convert(rawValues[0]);

            throw CliFxException.UserError(
                $"Expected a single value, but received multiple: {string.Join(" ", rawValues.Select(v => $"<{v}>"))}");
        }
    }
}
