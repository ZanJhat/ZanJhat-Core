using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Engine;
using Game;

namespace ZanJhat.Core
{
    /// <summary>
    /// Bộ đăng ký và điều phối trung tâm cho hệ thống Command thuần Mojang Brigadier 1.3.11 của ZanJhat Core.
    /// Tự động quét mọi lớp triển khai <see cref="ICommandRegistrar" /> trong ZanJhat Core và các mod đã nạp (<c>ModsManager.Dlls</c>).
    /// </summary>
    public static class CommandManager
    {
        public static CommandDispatcher<CommandSource> Dispatcher { get; private set; }

        public static void Initialize()
        {
            Dispatcher = new CommandDispatcher<CommandSource>();

            // 1. Quét và đăng ký toàn bộ lệnh tích hợp sẵn trong assembly ZanJhatCore
            RegisterAssembly(typeof(CommandManager).Assembly);

            // 2. Tự động quét toàn bộ assembly mod phụ thuộc đã nạp trong ModsManager.Dlls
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
        /// Quét một assembly để tìm các lớp không trừu tượng triển khai <see cref="ICommandRegistrar" />
        /// và gọi <see cref="ICommandRegistrar.Register" /> lên <see cref="Dispatcher" />.
        /// </summary>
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

        /// <summary>
        /// Đăng ký trực tiếp một cây lệnh Brigadier vào <see cref="Dispatcher" />.
        /// </summary>
        public static LiteralCommandNode<CommandSource> Register(LiteralArgumentBuilder<CommandSource> command)
        {
            if (Dispatcher == null)
                Initialize();

            return Dispatcher.Register(command);
        }

        /// <summary>
        /// Tạo alias chuyển hướng tới một nút lệnh đã đăng ký.
        /// </summary>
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
