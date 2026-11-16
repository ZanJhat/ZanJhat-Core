using System;
using System.Collections.Generic;
using System.Globalization;
using Engine;
using Game;

namespace ZanJhat.Core
{
    /// <summary>
    /// Registry of built-in scalar and sequence converters for .NET and Survivalcraft 2 types.
    /// Zero external dependencies and 100% compatible with Android / Mono / .NET runtimes.
    /// </summary>
    public static class DefaultInputConverters
    {
        private static readonly Dictionary<Type, IInputConverter> m_scalarConverters = new Dictionary<Type, IInputConverter>();

        static DefaultInputConverters()
        {
            RegisterScalar(StringScalarInputConverter.Instance);
            RegisterScalar(BoolScalarInputConverter.Instance);
            RegisterScalar(new DelegateScalarInputConverter<char>(v =>
                !string.IsNullOrEmpty(v) && v.Length == 1
                    ? v[0]
                    : throw new FormatException($"Cannot convert '{v}' to a single character.")));

            RegisterScalar(new DelegateScalarInputConverter<byte>(v => ParseByte(v)));
            RegisterScalar(new DelegateScalarInputConverter<sbyte>(v => sbyte.Parse(v, CultureInfo.InvariantCulture)));
            RegisterScalar(new DelegateScalarInputConverter<short>(v => short.Parse(v, CultureInfo.InvariantCulture)));
            RegisterScalar(new DelegateScalarInputConverter<ushort>(v => ushort.Parse(v, CultureInfo.InvariantCulture)));
            RegisterScalar(new DelegateScalarInputConverter<int>(v => ParseInt32(v)));
            RegisterScalar(new DelegateScalarInputConverter<uint>(v => uint.Parse(v, CultureInfo.InvariantCulture)));
            RegisterScalar(new DelegateScalarInputConverter<long>(v => long.Parse(v, CultureInfo.InvariantCulture)));
            RegisterScalar(new DelegateScalarInputConverter<ulong>(v => ulong.Parse(v, CultureInfo.InvariantCulture)));

            RegisterScalar(new DelegateScalarInputConverter<float>(v => float.Parse(v, CultureInfo.InvariantCulture)));
            RegisterScalar(new DelegateScalarInputConverter<double>(v => double.Parse(v, CultureInfo.InvariantCulture)));
            RegisterScalar(new DelegateScalarInputConverter<decimal>(v => decimal.Parse(v, CultureInfo.InvariantCulture)));

            RegisterScalar(new DelegateScalarInputConverter<DateTime>(v => DateTime.Parse(v, CultureInfo.InvariantCulture)));
            RegisterScalar(new DelegateScalarInputConverter<DateTimeOffset>(v => DateTimeOffset.Parse(v, CultureInfo.InvariantCulture)));
            RegisterScalar(new DelegateScalarInputConverter<TimeSpan>(v => TimeSpan.Parse(v, CultureInfo.InvariantCulture)));
            RegisterScalar(new DelegateScalarInputConverter<Guid>(v => Guid.Parse(v)));

            // Survivalcraft 2 specialized types
            RegisterScalar(RelativeCoordInputConverter.Instance);
            RegisterScalar(Vector2InputConverter.Instance);
            RegisterScalar(Vector3InputConverter.Instance);
            RegisterScalar(Point2InputConverter.Instance);
            RegisterScalar(Point3InputConverter.Instance);
            RegisterScalar(ColorInputConverter.Instance);
            RegisterScalar(PlayerTargetInputConverter.Instance);
        }

        public static void RegisterScalar<T>(ScalarInputConverter<T> converter)
        {
            m_scalarConverters[typeof(T)] = converter;
        }

        public static IInputConverter GetConverter(Type targetType)
        {
            if (targetType == null)
                throw new ArgumentNullException(nameof(targetType));

            // 1. Direct match
            if (m_scalarConverters.TryGetValue(targetType, out IInputConverter directConverter))
                return directConverter;

            // 2. Enum
            if (targetType.IsEnum)
            {
                Type enumConvType = typeof(EnumScalarInputConverter<>).MakeGenericType(targetType);
                var instance = (IInputConverter)Activator.CreateInstance(enumConvType);
                m_scalarConverters[targetType] = instance;
                return instance;
            }

            // 3. Nullable<T>
            Type nullableUnderlying = Nullable.GetUnderlyingType(targetType);
            if (nullableUnderlying != null)
            {
                IInputConverter inner = GetConverter(nullableUnderlying);
                Type nullableConvType = typeof(NullableScalarInputConverter<>).MakeGenericType(nullableUnderlying);
                var instance = (IInputConverter)Activator.CreateInstance(nullableConvType, inner);
                m_scalarConverters[targetType] = instance;
                return instance;
            }

            // 4. Array T[]
            if (targetType.IsArray)
            {
                Type elemType = targetType.GetElementType();
                IInputConverter elemConverter = GetConverter(elemType);
                Type arrConvType = typeof(ArraySequenceInputConverter<>).MakeGenericType(elemType);
                return (IInputConverter)Activator.CreateInstance(arrConvType, elemConverter);
            }

            // 5. List<T> / IReadOnlyList<T> / IEnumerable<T> / IList<T>
            if (targetType.IsGenericType)
            {
                Type genericDef = targetType.GetGenericTypeDefinition();
                if (genericDef == typeof(List<>) ||
                    genericDef == typeof(IReadOnlyList<>) ||
                    genericDef == typeof(IEnumerable<>) ||
                    genericDef == typeof(IList<>) ||
                    genericDef == typeof(ICollection<>))
                {
                    Type elemType = targetType.GetGenericArguments()[0];
                    IInputConverter elemConverter = GetConverter(elemType);
                    Type listConvType = typeof(ListSequenceInputConverter<>).MakeGenericType(elemType);
                    return (IInputConverter)Activator.CreateInstance(listConvType, elemConverter);
                }
            }

            // Fallback to object / string if targetType is object
            if (targetType == typeof(object))
                return StringScalarInputConverter.Instance;

            throw CliFxException.InternalError(
                $"No built-in input converter found for property type '{targetType.FullName}'. Register one via DefaultInputConverters.RegisterScalar or specify Converter on the attribute.");
        }

        private static int ParseInt32(string raw)
        {
            if (raw != null && raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return int.Parse(raw.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return int.Parse(raw, CultureInfo.InvariantCulture);
        }

        private static byte ParseByte(string raw)
        {
            if (raw != null && raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return byte.Parse(raw.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return byte.Parse(raw, CultureInfo.InvariantCulture);
        }
    }
}
