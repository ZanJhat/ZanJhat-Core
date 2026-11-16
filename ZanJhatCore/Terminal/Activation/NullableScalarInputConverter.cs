namespace ZanJhat.Core
{
    public class NullableScalarInputConverter<T> : ScalarInputConverter<T?>
        where T : struct
    {
        private readonly ScalarInputConverter<T> m_innerConverter;

        public NullableScalarInputConverter(ScalarInputConverter<T> innerConverter)
        {
            m_innerConverter = innerConverter;
        }

        public override T? Convert(string rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
                return null;

            return m_innerConverter.Convert(rawValue);
        }
    }
}
