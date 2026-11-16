using System;

namespace ZanJhat.Core
{
    /// <summary>
    /// Abstracts the instantiation of <see cref="ICommand" /> types.
    /// </summary>
    public interface ITypeInstantiator
    {
        object CreateInstance(Type type);
    }

    public static class TypeInstantiatorExtensions
    {
        public static ICommand CreateInstance(this ITypeInstantiator instantiator, CommandDescriptor descriptor)
        {
            if (descriptor.CustomFactory != null)
                return descriptor.CustomFactory();

            return (ICommand)instantiator.CreateInstance(descriptor.Type);
        }
    }
}
