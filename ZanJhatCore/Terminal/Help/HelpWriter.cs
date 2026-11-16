using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ZanJhat.Core
{
    /// <summary>
    /// Automatically generates rich, colored CliFx-style help documentation for any registered command.
    /// </summary>
    internal class HelpWriter : FormattedConsoleWriter
    {
        private readonly HelpContext m_context;

        public HelpWriter(HelpContext context, ConsoleWriter consoleWriter)
            : base(consoleWriter)
        {
            m_context = context;
        }

        private void WriteHeader(string text)
        {
            Write(ConsoleColor.White, text.ToUpperInvariant());
            WriteLine();
        }

        private void WriteCommandInvocation()
        {
            Write(ConsoleColor.Green, m_context.Metadata.ExecutableName);

            if (!string.IsNullOrWhiteSpace(m_context.Command.Name))
            {
                if (!m_context.Metadata.ExecutableName.EndsWith("/"))
                    Write(' ');
                Write(ConsoleColor.Cyan, m_context.Command.Name);
            }
        }

        private void WriteCommandUsage()
        {
            if (!IsEmpty)
                WriteVerticalMargin();

            WriteHeader("Usage");

            // Current command signature
            {
                WriteHorizontalMargin();
                WriteCommandInvocation();
                Write(' ');

                foreach (CommandParameterDescriptor parameter in m_context.Command.Parameters.OrderBy(p => p.Order))
                {
                    Write(ConsoleColor.DarkCyan, parameter.ToString(false));
                    Write(' ');
                }

                foreach (CommandOptionDescriptor option in m_context.Command.Options.Where(o => o.IsRequired))
                {
                    Write(ConsoleColor.Yellow, option.ToString(false, false, true));
                    Write(' ');
                }

                if (m_context.Command.Options.Any(o => !o.IsRequired))
                {
                    Write(ConsoleColor.Yellow, "[options]");
                }

                WriteLine();
            }

            // Child subcommands signature
            if (m_context.Root.GetChildCommands(m_context.Command.Name).Count > 0)
            {
                WriteHorizontalMargin();
                WriteCommandInvocation();
                Write(' ');
                Write(ConsoleColor.Cyan, "[subcommand]");
                Write(" ...");
                WriteLine();
            }
        }

        private void WriteCommandDescription()
        {
            if (string.IsNullOrWhiteSpace(m_context.Command.Description) &&
                (m_context.Command.Aliases == null || m_context.Command.Aliases.Count == 0))
            {
                return;
            }

            if (!IsEmpty)
                WriteVerticalMargin();

            WriteHeader("Description");

            if (!string.IsNullOrWhiteSpace(m_context.Command.Description))
            {
                WriteHorizontalMargin();
                Write(m_context.Command.Description);
                WriteLine();
            }

            if (m_context.Command.Aliases != null && m_context.Command.Aliases.Count > 0)
            {
                WriteHorizontalMargin();
                Write(ConsoleColor.White, "Aliases: ");
                Write(ConsoleColor.Cyan, string.Join(", ", m_context.Command.Aliases.Select(a => "/" + a)));
                WriteLine();
            }
        }

        private void WriteCommandInputDefaultValue(CommandInputDescriptor input)
        {
            if (m_context.CommandDefaultValues == null ||
                !m_context.CommandDefaultValues.TryGetValue(input, out object defaultValue) ||
                defaultValue == null)
            {
                return;
            }

            object[] defaultValues = !(defaultValue is string) && defaultValue is IEnumerable enumerable
                ? enumerable.Cast<object>().ToArray()
                : new[] { defaultValue };

            if (defaultValues.Length == 0)
                return;

            if (!defaultValues.All(v => v is string || v is char || v is bool || v is IFormattable || v is Enum))
                return;

            bool isFirst = true;
            foreach (object val in defaultValues)
            {
                if (val == null)
                    continue;

                if (isFirst)
                {
                    Write(ConsoleColor.White, "Default: ");
                    isFirst = false;
                }
                else
                {
                    Write(", ");
                }

                Write(ConsoleColor.DarkGray, '<');
                string formatted = val is bool b
                    ? b.ToString().ToLowerInvariant()
                    : val is IFormattable formattable
                        ? formattable.ToString(null, CultureInfo.InvariantCulture)
                        : val.ToString();
                Write(formatted);
                Write(ConsoleColor.DarkGray, '>');
            }

            if (!isFirst)
                Write('.');
        }

        private void WriteCommandParameters()
        {
            if (m_context.Command.Parameters.Count == 0)
                return;

            if (!IsEmpty)
                WriteVerticalMargin();

            WriteHeader("Parameters");

            foreach (CommandParameterDescriptor parameter in m_context.Command.Parameters.OrderBy(p => p.Order))
            {
                if (parameter.IsRequired)
                    Write(ConsoleColor.Red, "* ");
                else
                    WriteHorizontalMargin();

                Write(ConsoleColor.DarkCyan, parameter.Name);
                WriteColumnMargin();

                if (!string.IsNullOrWhiteSpace(parameter.Description))
                {
                    Write(parameter.Description);
                    Write(' ');
                }

                IReadOnlyList<string> validValues = parameter.Property.TryGetValidValues();
                if (validValues != null && validValues.Count > 0)
                {
                    Write(ConsoleColor.White, "Choices: ");
                    Write(string.Join(", ", validValues.Select(v => $"\"{v}\"")));
                    Write(". ");
                }

                if (!parameter.IsRequired)
                {
                    WriteCommandInputDefaultValue(parameter);
                }

                WriteLine();
            }
        }

        private void WriteCommandOptions()
        {
            if (!IsEmpty)
                WriteVerticalMargin();

            WriteHeader("Options");

            foreach (CommandOptionDescriptor option in m_context.Command.Options.OrderByDescending(o => o.IsRequired))
            {
                if (option.IsRequired)
                    Write(ConsoleColor.Red, "* ");
                else
                    WriteHorizontalMargin();

                if (option.ShortName.HasValue)
                    Write(ConsoleColor.Yellow, $"-{option.ShortName.Value}");

                if (!string.IsNullOrWhiteSpace(option.Name) && option.ShortName.HasValue)
                    Write('|');

                if (!string.IsNullOrWhiteSpace(option.Name))
                    Write(ConsoleColor.Yellow, $"--{option.Name}");

                WriteColumnMargin();

                if (!string.IsNullOrWhiteSpace(option.Description))
                {
                    Write(option.Description);
                    Write(' ');
                }

                IReadOnlyList<string> validValues = option.Property.TryGetValidValues();
                if (validValues != null && validValues.Count > 0 && !option.IsBooleanSwitch)
                {
                    Write(ConsoleColor.White, "Choices: ");
                    Write(string.Join(", ", validValues.Select(v => $"\"{v}\"")));
                    Write(". ");
                }

                if (!string.IsNullOrWhiteSpace(option.EnvironmentVariable))
                {
                    Write(ConsoleColor.White, "Env: ");
                    Write($"${option.EnvironmentVariable}. ");
                }

                if (!option.IsRequired)
                {
                    WriteCommandInputDefaultValue(option);
                }

                WriteLine();
            }

            // Always show the built-in -h|--help option
            WriteHorizontalMargin();
            Write(ConsoleColor.Yellow, "-h");
            Write('|');
            Write(ConsoleColor.Yellow, "--help");
            WriteColumnMargin();
            Write("Shows help text for this command.");
            WriteLine();
        }

        private void WriteCommandChildren()
        {
            CommandDescriptor[] childCommands = m_context.Root
                .GetChildCommands(m_context.Command.Name)
                .OrderBy(c => c.Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (childCommands.Length == 0)
                return;

            if (!IsEmpty)
                WriteVerticalMargin();

            WriteHeader("Commands");

            int parentPrefixLen = m_context.Command.Name?.Length ?? 0;

            foreach (CommandDescriptor childCommand in childCommands)
            {
                WriteHorizontalMargin();

                string relativeName = childCommand.Name != null && childCommand.Name.Length > parentPrefixLen
                    ? childCommand.Name.Substring(parentPrefixLen).Trim()
                    : childCommand.Name;

                Write(ConsoleColor.Cyan, relativeName);
                WriteColumnMargin();

                if (!string.IsNullOrWhiteSpace(childCommand.Description))
                {
                    Write(childCommand.Description);
                    Write(' ');
                }

                CommandDescriptor[] grandChildren = m_context.Root
                    .GetChildCommands(childCommand.Name)
                    .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                if (grandChildren.Length > 0)
                {
                    Write(ConsoleColor.White, "Subcommands: ");
                    bool isFirst = true;
                    foreach (CommandDescriptor gc in grandChildren)
                    {
                        if (!isFirst)
                            Write(", ");
                        isFirst = false;

                        string gcRel = gc.Name != null && gc.Name.Length > parentPrefixLen
                            ? gc.Name.Substring(parentPrefixLen).Trim()
                            : gc.Name;
                        Write(ConsoleColor.Cyan, gcRel);
                    }
                    Write('.');
                }

                WriteLine();
            }

            WriteVerticalMargin();
            Write("Tip: Run \"");
            WriteCommandInvocation();
            if (!m_context.Metadata.ExecutableName.EndsWith("/") || !string.IsNullOrWhiteSpace(m_context.Command.Name))
                Write(' ');
            Write(ConsoleColor.Cyan, "<command>");
            Write(' ');
            Write(ConsoleColor.Yellow, "--help");
            Write("\" for detailed command usage.");
            WriteLine();
        }

        public void WriteHelpText()
        {
            Write(ConsoleColor.White, m_context.Metadata.Title);
            Write(' ');
            Write(ConsoleColor.Yellow, m_context.Metadata.Version);
            WriteLine();

            if (!string.IsNullOrWhiteSpace(m_context.Metadata.Description) && m_context.Command.IsDefault)
            {
                WriteHorizontalMargin();
                Write(m_context.Metadata.Description);
                WriteLine();
            }

            WriteCommandUsage();
            WriteCommandDescription();
            WriteCommandParameters();
            WriteCommandOptions();
            WriteCommandChildren();
        }
    }
}
