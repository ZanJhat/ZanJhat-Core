using System.Collections.Generic;

namespace ZanJhat.Core
{
    public class ListSequenceInputConverter<T> : SequenceInputConverter<List<T>>
    {
        private readonly IInputConverter m_elementConverter;

        public ListSequenceInputConverter(IInputConverter elementConverter)
        {
            m_elementConverter = elementConverter;
        }

        public override List<T> Convert(IReadOnlyList<string> rawValues)
        {
            var result = new List<T>(rawValues?.Count ?? 0);
            if (rawValues == null)
                return result;

            for (int i = 0; i < rawValues.Count; i++)
            {
                result.Add((T)m_elementConverter.Convert(new[] { rawValues[i] }));
            }
            return result;
        }
    }
}
