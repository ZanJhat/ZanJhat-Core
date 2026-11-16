using System;

namespace ZanJhat.Core
{
    public class DelegateScalarInputConverter<T> : ScalarInputConverter<T>
    {
        private readonly Func<string, T> m_convert;

        public DelegateScalarInputConverter(Func<string, T> convert)
        {
            m_convert = convert ?? throw new ArgumentNullException(nameof(convert));
        }

        public override T Convert(string rawValue) => m_convert(rawValue);
    }
}
