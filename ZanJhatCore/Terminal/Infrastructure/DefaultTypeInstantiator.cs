using System;
using System.Reflection;

namespace ZanJhat.Core
{
    /// <summary>
    /// Default command instantiator that creates command instances via their public or non-public parameterless constructor.
    /// </summary>
    public class DefaultTypeInstantiator : ITypeInstantiator
    {
        public static readonly DefaultTypeInstantiator Instance = new DefaultTypeInstantiator();

        public object CreateInstance(Type type)
        {
            if (type == null)
                throw new ArgumentNullException(nameof(type));

            try
            {
                return Activator.CreateInstance(type, true);
            }
            catch (Exception ex)
            {
                throw CliFxException.InternalError(
                    $"Failed to create an instance of command type '{type.FullName}'. Ensure it has a parameterless constructor.",
                    ex);
            }
        }
    }
}
