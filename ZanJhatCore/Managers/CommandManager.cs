using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Engine;
using Game;

namespace ZanJhat.Core
{
    // Quản lý CommandDispatcher trung tâm; tự động quét ICommandRegistrar trong ZanJhatCore và mọi DLL mod trong ModsManager.Dlls.
    public static class CommandManager
    {
        private static bool m_initialized;

        public static CommandDispatcher<CommandSource> Dispatcher { get; private set; }

        public static void Initialize()
        {
            if (m_initialized && Dispatcher != null)
                return;

            Dispatcher = new CommandDispatcher<CommandSource>();
            m_initialized = true;

            RegisterAssembly(typeof(CommandManager).Assembly);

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

        public static void RegisterAssembly(Assembly assembly)
        {
            if (assembly == null)
                return;

            if (Dispatcher == null)
                Dispatcher = new CommandDispatcher<CommandSource>();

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

                if (typeof(ICommandRegistrar).IsAssignableFrom(type))
                {
                    try
                    {
                        ICommandRegistrar registrar = (ICommandRegistrar)Activator.CreateInstance(type, nonPublic: true);
                        registrar?.Register(Dispatcher);
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"[CommandManager] Failed to register commands from '{type.FullName}': {ex.Message}");
                    }
                }
            }
        }

        public static LiteralCommandNode<CommandSource> Register(LiteralArgumentBuilder<CommandSource> command)
        {
            if (Dispatcher == null)
                Initialize();

            return Dispatcher.Register(command);
        }

        public static LiteralCommandNode<CommandSource> RegisterAlias(string aliasName, LiteralCommandNode<CommandSource> target)
        {
            if (Dispatcher == null)
                Initialize();

            return Commands.RegisterAlias(Dispatcher, aliasName, target);
        }

        public static IEnumerable<CommandNode<CommandSource>> GetRootCommands()
        {
            if (Dispatcher == null)
                Initialize();

            return Dispatcher.Root.Children;
        }
    }
}
