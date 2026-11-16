using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace ZanJhat.Core
{
    /// <summary>
    /// Fluent builder for constructing a CliFx-inspired <see cref="TerminalApplication" /> in Survivalcraft 2.
    /// </summary>
    public class TerminalApplicationBuilder
    {
        private readonly List<CommandDescriptor> m_commands = new List<CommandDescriptor>();
        private string m_title = "ZanJhat Core Terminal";
        private string m_executableName = "/";
        private string m_version = "v3.0.0";
        private string m_description = "CliFx-powered interactive command terminal for ZanJhat Core & Survivalcraft 2 API.";
        private string m_previewEnvVar = "ZANJHAT_PREVIEW";
        private ITypeInstantiator m_typeInstantiator = DefaultTypeInstantiator.Instance;

        public TerminalApplicationBuilder SetTitle(string title)
        {
            m_title = title;
            return this;
        }

        public TerminalApplicationBuilder SetExecutableName(string executableName)
        {
            m_executableName = executableName;
            return this;
        }

        public TerminalApplicationBuilder SetVersion(string version)
        {
            m_version = version;
            return this;
        }

        public TerminalApplicationBuilder SetDescription(string description)
        {
            m_description = description;
            return this;
        }

        public TerminalApplicationBuilder AllowPreviewMode(string envVarName = "ZANJHAT_PREVIEW")
        {
            m_previewEnvVar = envVarName;
            return this;
        }

        public TerminalApplicationBuilder UseTypeInstantiator(ITypeInstantiator instantiator)
        {
            m_typeInstantiator = instantiator ?? DefaultTypeInstantiator.Instance;
            return this;
        }

        public TerminalApplicationBuilder AddCommand(CommandDescriptor descriptor)
        {
            if (descriptor == null)
                return this;

            m_commands.RemoveAll(c =>
                !string.IsNullOrWhiteSpace(c.Name) &&
                string.Equals(c.Name, descriptor.Name, StringComparison.OrdinalIgnoreCase));

            m_commands.Add(descriptor);
            return this;
        }

        public TerminalApplicationBuilder AddCommand(Type commandType)
        {
            CommandDescriptor descriptor = CommandDescriptor.Resolve(commandType, m_typeInstantiator);
            return AddCommand(descriptor);
        }

        public TerminalApplicationBuilder AddCommand<TCommand>()
            where TCommand : ICommand
        {
            return AddCommand(typeof(TCommand));
        }

        public TerminalApplicationBuilder AddCommandsFromAssembly(Assembly assembly)
        {
            if (assembly == null)
                return this;

            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray();
            }
            catch
            {
                return this;
            }

            foreach (Type type in types)
            {
                if (type == null || type.IsAbstract || type.IsInterface)
                    continue;

                if (typeof(ICommand).IsAssignableFrom(type) &&
                    type.GetCustomAttribute<CommandAttribute>(false) != null)
                {
                    AddCommand(type);
                }
            }

            return this;
        }

        public TerminalApplication Build()
        {
            var metadata = new TerminalApplicationMetadata(
                m_title,
                m_executableName,
                m_version,
                m_description);

            var config = new TerminalApplicationConfiguration(
                m_commands.ToArray(),
                m_previewEnvVar);

            return new TerminalApplication(metadata, config, m_typeInstantiator);
        }
    }
}
