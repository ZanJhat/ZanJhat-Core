using System.Collections.Generic;

namespace ZanJhat.Core
{
    /// <summary>
    /// Base class for strongly-typed command input validators.
    /// </summary>
    public abstract class InputValidator<T> : IInputValidator<T>
    {
        protected InputValidationError Error(string message) => new InputValidationError(message);

        public abstract IEnumerable<InputValidationError> Validate(T value);

        IEnumerable<InputValidationError> IInputValidator.Validate(object value)
        {
            if (value is T typedValue)
                return Validate(typedValue);

            if (value == null && default(T) == null)
                return Validate(default);

            throw CliFxException.InternalError(
                $"Validator expected a value of type '{typeof(T)}', but received '{value?.GetType()}'.");
        }
    }
}
