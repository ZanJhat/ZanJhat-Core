using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace ZanJhat.Core
{
    /// <summary>
    /// Describes a binding between a command CLR type (or legacy Command) and its CLI metadata.
    /// Supports automatic runtime attribute resolution without external source generators.
    /// </summary>
    public class CommandDescriptor
    {
        public Type Type { get; }
        public string Name { get; }
        public string Description { get; }
        public string Category { get; }
        public IReadOnlyList<string> Aliases { get; }
        public IReadOnlyList<CommandInputDescriptor> Inputs { get; }
        public IReadOnlyList<CommandParameterDescriptor> Parameters { get; }
        public IReadOnlyList<CommandOptionDescriptor> Options { get; }

        public bool IsDefault => string.IsNullOrWhiteSpace(Name);

        /// <summary>
        /// Optional factory for legacy Command adapters or pre-constructed instances.
        /// </summary>
        internal Func<ICommand> CustomFactory { get; set; }

        public CommandDescriptor(
            Type type,
            string name,
            string description,
            IReadOnlyList<CommandInputDescriptor> inputs,
            IReadOnlyList<string> aliases = null,
            string category = "General",
            Func<ICommand> customFactory = null)
        {
            Type = type;
            Name = string.IsNullOrWhiteSpace(name) ? null : NormalizeSpaces(name);
            Description = description;
            Category = string.IsNullOrWhiteSpace(category) ? "General" : category;
            Aliases = aliases?
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Select(NormalizeSpaces)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray() ?? Array.Empty<string>();
            Inputs = inputs ?? Array.Empty<CommandInputDescriptor>();
            Parameters = Inputs.OfType<CommandParameterDescriptor>().OrderBy(p => p.Order).ToArray();
            Options = Inputs.OfType<CommandOptionDescriptor>().ToArray();
            CustomFactory = customFactory;
        }

        public bool MatchesName(string name)
        {
            if (IsDefault)
                return string.IsNullOrWhiteSpace(name);

            if (string.IsNullOrWhiteSpace(name))
                return false;

            string normalized = NormalizeSpaces(name);
            if (string.Equals(Name, normalized, StringComparison.OrdinalIgnoreCase))
                return true;

            for (int i = 0; i < Aliases.Count; i++)
            {
                if (string.Equals(Aliases[i], normalized, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        public override string ToString() => !IsDefault ? Name : "<default>";

        internal static string NormalizeSpaces(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            string[] parts = input.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", parts);
        }

        /// <summary>
        /// Resolves a <see cref="CommandDescriptor" /> from a class decorated with <see cref="CommandAttribute" />.
        /// </summary>
        public static CommandDescriptor Resolve(Type commandType, ITypeInstantiator instantiator = null)
        {
            if (commandType == null)
                throw new ArgumentNullException(nameof(commandType));

            if (!typeof(ICommand).IsAssignableFrom(commandType))
                throw new ArgumentException($"Command type '{commandType.FullName}' must implement ICommand.");

            CommandAttribute cmdAttr = commandType.GetCustomAttribute<CommandAttribute>(false)
                ?? new CommandAttribute(InferCommandName(commandType.Name));

            object sampleInstance = null;
            try
            {
                sampleInstance = (instantiator ?? DefaultTypeInstantiator.Instance).CreateInstance(commandType);
            }
            catch
            {
                // Ignore if type requires runtime context to instantiate
            }

            var inputs = new List<CommandInputDescriptor>();
            PropertyInfo[] properties = commandType.GetProperties(BindingFlags.Public | BindingFlags.Instance);

            foreach (PropertyInfo prop in properties)
            {
                CommandParameterAttribute paramAttr = prop.GetCustomAttribute<CommandParameterAttribute>(true);
                CommandOptionAttribute optAttr = prop.GetCustomAttribute<CommandOptionAttribute>(true);

                if (paramAttr == null && optAttr == null)
                    continue;

                if (!prop.CanWrite)
                {
                    throw CliFxException.InternalError(
                        $"Property '{commandType.Name}.{prop.Name}' is marked as a command input but has no setter.");
                }

                PropertyDescriptor propDesc = PropertyDescriptor.FromPropertyInfo(prop);
                CommandInputAttribute inputAttr = (CommandInputAttribute)paramAttr ?? optAttr;

                IInputConverter converter = ResolveConverter(prop.PropertyType, inputAttr.Converter);
                IReadOnlyList<IInputValidator> validators = ResolveValidators(prop, inputAttr.Validators);

                if (paramAttr != null)
                {
                    string paramName = !string.IsNullOrWhiteSpace(paramAttr.Name)
                        ? paramAttr.Name.Trim()
                        : ToKebabCase(prop.Name);

                    bool isRequired = DetermineIsParameterRequired(prop, paramAttr, sampleInstance);

                    inputs.Add(new CommandParameterDescriptor(
                        propDesc,
                        paramAttr.Order,
                        paramName,
                        isRequired,
                        paramAttr.Description,
                        converter,
                        validators));
                }
                else if (optAttr != null)
                {
                    string optName = optAttr.Name;
                    char? shortName = optAttr.ShortName;

                    if (string.IsNullOrWhiteSpace(optName) && !shortName.HasValue)
                    {
                        optName = ToKebabCase(prop.Name);
                    }

                    bool isRequired = DetermineIsOptionRequired(prop, optAttr);

                    inputs.Add(new CommandOptionDescriptor(
                        propDesc,
                        optName,
                        shortName,
                        optAttr.EnvironmentVariable,
                        isRequired,
                        optAttr.Description,
                        converter,
                        validators));
                }
            }

            ValidateInputs(commandType, inputs);

            return new CommandDescriptor(
                commandType,
                cmdAttr.Name,
                cmdAttr.Description,
                inputs,
                cmdAttr.Aliases,
                cmdAttr.Category);
        }

        private static bool DetermineIsParameterRequired(
            PropertyInfo prop,
            CommandParameterAttribute attr,
            object sampleInstance)
        {
            if (attr.ExplicitIsRequired.HasValue)
                return attr.ExplicitIsRequired.Value;

            if (HasRequiredMemberAttribute(prop))
                return true;

            if (Nullable.GetUnderlyingType(prop.PropertyType) != null)
                return false;

            if (sampleInstance != null)
            {
                try
                {
                    object currentVal = prop.GetValue(sampleInstance);
                    object typeDefault = prop.PropertyType.IsValueType
                        ? Activator.CreateInstance(prop.PropertyType)
                        : null;

                    if (!Equals(currentVal, typeDefault))
                        return false;
                }
                catch
                {
                    // Ignore
                }
            }

            return true;
        }

        private static bool DetermineIsOptionRequired(PropertyInfo prop, CommandOptionAttribute attr)
        {
            if (attr.ExplicitIsRequired.HasValue)
                return attr.ExplicitIsRequired.Value;

            if (HasRequiredMemberAttribute(prop))
                return true;

            return false;
        }

        private static bool HasRequiredMemberAttribute(PropertyInfo prop)
        {
            return prop.GetCustomAttributes(true)
                .Any(a => a.GetType().Name == "RequiredMemberAttribute");
        }

        private static IInputConverter ResolveConverter(Type propertyType, Type customConverterType)
        {
            if (customConverterType != null)
            {
                if (!typeof(IInputConverter).IsAssignableFrom(customConverterType))
                {
                    throw CliFxException.InternalError(
                        $"Custom converter '{customConverterType.FullName}' must implement IInputConverter.");
                }
                return (IInputConverter)Activator.CreateInstance(customConverterType);
            }

            return DefaultInputConverters.GetConverter(propertyType);
        }

        private static IReadOnlyList<IInputValidator> ResolveValidators(PropertyInfo prop, Type[] validatorTypes)
        {
            var list = new List<IInputValidator>();

            if (validatorTypes != null)
            {
                foreach (Type vt in validatorTypes)
                {
                    if (vt != null && typeof(IInputValidator).IsAssignableFrom(vt))
                    {
                        list.Add((IInputValidator)Activator.CreateInstance(vt));
                    }
                }
            }

            // Also support attribute-based validators placed directly on the property
            foreach (object attr in prop.GetCustomAttributes(true))
            {
                if (attr is IInputValidator validatorAttr && !list.Contains(validatorAttr))
                {
                    list.Add(validatorAttr);
                }
            }

            return list;
        }

        private static void ValidateInputs(Type commandType, List<CommandInputDescriptor> inputs)
        {
            var parameters = inputs.OfType<CommandParameterDescriptor>().OrderBy(p => p.Order).ToList();
            var seenOrders = new HashSet<int>();

            for (int i = 0; i < parameters.Count; i++)
            {
                CommandParameterDescriptor p = parameters[i];
                if (!seenOrders.Add(p.Order))
                {
                    throw CliFxException.InternalError(
                        $"Command '{commandType.Name}' has duplicate parameter order {p.Order}.");
                }

                if (p.IsSequenceBased && i != parameters.Count - 1)
                {
                    throw CliFxException.InternalError(
                        $"Sequence parameter '{p.Name}' in command '{commandType.Name}' must have the highest Order (appear last).");
                }
            }
        }

        public static string ToKebabCase(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return string.Empty;

            var sb = new StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (char.IsUpper(c))
                {
                    if (i > 0 && name[i - 1] != '-' && !char.IsUpper(name[i - 1]))
                        sb.Append('-');
                    sb.Append(char.ToLowerInvariant(c));
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private static string InferCommandName(string typeName)
        {
            if (typeName.EndsWith("Command", StringComparison.OrdinalIgnoreCase) && typeName.Length > 7)
                typeName = typeName.Substring(0, typeName.Length - 7);
            return ToKebabCase(typeName);
        }
    }
}
