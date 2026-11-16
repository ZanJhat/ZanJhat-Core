using System;
using System.Collections.Generic;
using System.Reflection;

namespace ZanJhat.Core
{
    /// <summary>
    /// Provides fast read and write access to a bound command property.
    /// </summary>
    public class PropertyDescriptor
    {
        public string Name { get; }
        public Type Type { get; }
        public PropertyInfo PropertyInfo { get; }

        private readonly Func<object, object> m_getter;
        private readonly Action<object, object> m_setter;

        public PropertyDescriptor(
            string name,
            Type type,
            Func<object, object> getValue,
            Action<object, object> setValue,
            PropertyInfo propertyInfo = null)
        {
            Name = name;
            Type = type;
            m_getter = getValue;
            m_setter = setValue;
            PropertyInfo = propertyInfo;
        }

        public static PropertyDescriptor FromPropertyInfo(PropertyInfo propertyInfo)
        {
            return new PropertyDescriptor(
                propertyInfo.Name,
                propertyInfo.PropertyType,
                instance => propertyInfo.GetValue(instance),
                (instance, value) => propertyInfo.SetValue(instance, value),
                propertyInfo
            );
        }

        public object GetValue(object instance) => m_getter(instance);

        public void SetValue(object instance, object value) => m_setter(instance, value);

        public IReadOnlyList<string> TryGetValidValues()
        {
            Type targetType = Nullable.GetUnderlyingType(Type) ?? Type;

            if (targetType.IsEnum)
            {
                return Enum.GetNames(targetType);
            }

            if (targetType == typeof(bool))
            {
                return new[] { "true", "false" };
            }

            if (targetType == typeof(PlayerTarget))
            {
                return new[] { "@s", "@a", "@p", "@r" };
            }

            return null;
        }
    }
}
