using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Engine;
using Game;

namespace ZanJhat.Core
{
    /// <summary>
    /// Central registry and coordinator for the ZanJhat Core Terminal & CliFx Command Engine.
    /// Automatically discovers <see cref="CommandAttribute" /> classes across ZanJhat Core and loaded mods,
    /// while maintaining full backward compatibility with legacy <see cref="Command" /> registrations.
    /// </summary>
    public static class CommandManager
    {
        private static readonly Dictionary<string, CommandDescriptor> m_descriptors =
            new Dictionary<string, CommandDescriptor>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, Command> m_legacyCommands =
            new Dictionary<string, Command>(StringComparer.OrdinalIgnoreCase);

        public static TerminalApplication Application { get; private set; }

        public static void Initialize()
        {
            m_descriptors.Clear();
            m_legacyCommands.Clear();

            var builder = new TerminalApplicationBuilder()
                .SetTitle("ZanJhat Core Terminal")
                .SetExecutableName("/")
                .SetVersion("v3.0.0")
                .SetDescription("CliFx-inspired interactive terminal for ZanJhat Core and Survivalcraft 2 API.")
                .AllowPreviewMode("ZANJHAT_PREVIEW");

            Application = builder.Build();

            // 1. Register all [Command] classes in ZanJhatCore assembly
            RegisterAssembly(typeof(CommandManager).Assembly);

            // 2. Automatically scan all loaded mod assemblies in Survivalcraft 2 API ModsManager.Dlls
            if (ModsManager.Dlls != null)
            {
                foreach (Assembly modAssembly in ModsManager.Dlls.Values)
                {
                    if (modAssembly != null && modAssembly != typeof(CommandManager).Assembly)
                    {
                        RegisterAssembly(modAssembly);
                    }
                }
            }
        }

        /// <summary>
        /// Scans an assembly for non-abstract classes implementing <see cref="ICommand" /> and decorated with <see cref="CommandAttribute" />.
        /// </summary>
        public static void RegisterAssembly(Assembly assembly)
        {
            if (assembly == null)
                return;

            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray();
            }
            catch (Exception ex)
            {
                Log.Warning($"[CommandManager] Could not scan assembly '{assembly.FullName}': {ex.Message}");
                return;
            }

            foreach (Type type in types)
            {
                if (type == null || type.IsAbstract || type.IsInterface)
                    continue;

                if (typeof(ICommand).IsAssignableFrom(type) &&
                    type.GetCustomAttribute<CommandAttribute>(false) != null)
                {
                    try
                    {
                        CommandDescriptor descriptor = CommandDescriptor.Resolve(type);
                        Register(descriptor);
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"[CommandManager] Failed to register command '{type.FullName}': {ex.Message}");
                    }
                }
            }
        }

        /// <summary>
        /// Registers a strongly-typed CliFx-style <see cref="ICommand" /> class.
        /// </summary>
        public static void Register<TCommand>()
            where TCommand : ICommand
        {
            Register(typeof(TCommand));
        }

        /// <summary>
        /// Registers a <see cref="ICommand" /> type by resolving its attributes.
        /// </summary>
        public static void Register(Type commandType)
        {
            CommandDescriptor descriptor = CommandDescriptor.Resolve(commandType);
            Register(descriptor);
        }

        /// <summary>
        /// Registers a pre-built <see cref="CommandDescriptor" />.
        /// </summary>
        public static void Register(CommandDescriptor descriptor)
        {
            if (descriptor == null)
                return;

            string key = descriptor.Name ?? "<default>";
            m_descriptors[key] = descriptor;
            RebuildApplicationRoot();
        }

        /// <summary>
        /// Registers a legacy <see cref="Command" /> instance and bridges it into the new Terminal engine.
        /// </summary>
        public static void Register(Command command)
        {
            if (command == null || string.IsNullOrWhiteSpace(command.Name))
                return;

            string name = command.Name.ToLowerInvariant();
            m_legacyCommands[name] = command;

            if (!m_descriptors.ContainsKey(name))
            {
                CommandDescriptor bridged = LegacyCommandAdapter.CreateDescriptor(command);
                m_descriptors[name] = bridged;
                RebuildApplicationRoot();
            }
        }

        public static bool Unregister(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return false;

            bool removedDesc = m_descriptors.Remove(name.Trim());
            bool removedLegacy = m_legacyCommands.Remove(name.Trim().ToLowerInvariant());

            if (removedDesc)
                RebuildApplicationRoot();

            return removedDesc || removedLegacy;
        }

        public static IEnumerable<CommandDescriptor> GetAllDescriptors() => m_descriptors.Values;

        public static IEnumerable<Command> GetAll() => m_legacyCommands.Values;

        public static bool TryGetDescriptor(string name, out CommandDescriptor descriptor)
        {
            descriptor = Application?.Root.TryFindCommand(name);
            return descriptor != null;
        }

        public static bool TryGet(string name, out Command command)
        {
            return m_legacyCommands.TryGetValue(name.ToLowerInvariant(), out command);
        }

        private static void RebuildApplicationRoot()
        {
            if (Application == null)
            {
                Initialize();
                return;
            }

            Application.RebuildRoot(m_descriptors.Values.ToArray());
        }
    }
}
