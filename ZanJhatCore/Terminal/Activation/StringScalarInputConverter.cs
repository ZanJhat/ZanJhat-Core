namespace ZanJhat.Core
{
    public class StringScalarInputConverter : ScalarInputConverter<string>
    {
        public static readonly StringScalarInputConverter Instance = new StringScalarInputConverter();

        public override string Convert(string rawValue) => rawValue;
    }
}
