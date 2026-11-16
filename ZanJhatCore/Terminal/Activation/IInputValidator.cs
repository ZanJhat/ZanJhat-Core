using System.Collections.Generic;

namespace ZanJhat.Core
{
    /// <summary>
    /// Validates a converted command input value before it is assigned to the command instance.
    /// </summary>
    public interface IInputValidator
    {
        IEnumerable<InputValidationError> Validate(object value);
    }

    public interface IInputValidator<in T> : IInputValidator
    {
        IEnumerable<InputValidationError> Validate(T value);
    }
}
