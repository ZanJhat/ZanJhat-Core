namespace ZanJhat.Core
{
    /// <summary>
    /// Represents a validation error reported by an <see cref="IInputValidator" />.
    /// </summary>
    public class InputValidationError
    {
        public string Message { get; }

        public InputValidationError(string message)
        {
            Message = message;
        }

        public override string ToString() => Message;
    }
}
