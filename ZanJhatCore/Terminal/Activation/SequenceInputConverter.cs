namespace ZanJhat.Core
{
    /// <summary>
    /// Base type for sequence (multi-value) input converters (arrays, lists, variadic arguments).
    /// </summary>
    public abstract class SequenceInputConverter<T> : InputConverter<T>
    {
        public override bool CanConvertSequence => true;
    }
}
