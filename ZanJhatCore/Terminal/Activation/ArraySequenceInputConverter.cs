using System.Collections.Generic;

namespace ZanJhat.Core
{
    public class ArraySequenceInputConverter<T> : SequenceInputConverter<T[]>
    {
        private readonly IInputConverter m_elementConverter;

        public ArraySequenceInputConverter(IInputConverter elementConverter)
        {
            m_elementConverter = elementConverter;
        }

        public override T[] Convert(IReadOnlyList<string> rawValues)
        {
            if (rawValues == null || rawValues.Count == 0)
                return new T[0];

            var result = new T[rawValues.Count];
            for (int i = 0; i < rawValues.Count; i++)
            {
                result[i] = (T)m_elementConverter.Convert(new[] { rawValues[i] });
            }
            return result;
        }
    }
}
