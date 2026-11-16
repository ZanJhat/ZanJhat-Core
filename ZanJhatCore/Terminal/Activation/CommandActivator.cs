using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ZanJhat.Core
{
    /// <summary>
    /// Populates and validates a command instance's properties from a <see cref="ParsedCommandLine" />.
    /// </summary>
    internal class CommandActivator
    {
        private readonly CommandDescriptor m_command;
        private readonly ICommand m_instance;
        private readonly IReadOnlyDictionary<string, string> m_environmentVariables;

        public CommandActivator(
            CommandDescriptor command,
            ICommand instance,
            IReadOnlyDictionary<string, string> environmentVariables)
        {
            m_command = command;
            m_instance = instance;
            m_environmentVariables = environmentVariables ?? new Dictionary<string, string>();
        }

        private static void ActivateInput(
            CommandInputDescriptor input,
            ICommand instance,
            IReadOnlyList<string> rawValues)
        {
            object convertedValue;
            try
            {
                convertedValue = input.Converter.Convert(rawValues);
            }
            catch (CliFxException)
            {
                throw;
            }
            catch (Exception ex)
            {
                string rawDisplay = rawValues != null && rawValues.Count > 0
                    ? string.Join(" ", rawValues.Select(v => $"<{v}>"))
                    : "<empty>";

                throw CliFxException.UserError(
                    $"{input} cannot be converted from argument(s) {rawDisplay}: {ex.Message}",
                    ex);
            }

            if (input.Validators != null && input.Validators.Count > 0)
            {
                var errors = input.Validators
                    .SelectMany(v => v.Validate(convertedValue))
                    .ToArray();

                if (errors.Length > 0)
                {
                    string errList = string.Join("\n", errors.Select(e => "  - " + e.Message));
                    throw CliFxException.UserError(
                        $"{input} has an invalid value:\n{errList}");
                }
            }

            try
            {
                input.Property.SetValue(instance, convertedValue);
            }
            catch (Exception ex) when (!(ex is CliFxException))
            {
                throw CliFxException.UserError(
                    $"{input} could not be assigned: {ex.Message}",
                    ex);
            }
        }

        private void ActivateParameters(
            IReadOnlyList<CommandParameterDescriptor> parameters,
            ParsedCommandLine commandLine,
            bool throwOnUnrecognizedAndMissing = true)
        {
            var remainingPositional = commandLine.PositionalArguments.ToList();
            var remainingRequired = parameters.Where(p => p.IsRequired).ToList();

            int position = 0;
            foreach (CommandParameterDescriptor parameter in parameters.OrderBy(p => p.Order))
            {
                if (position >= commandLine.PositionalArguments.Count)
                    break;

                if (!parameter.IsSequenceBased)
                {
                    ParsedPositionalArgument arg = commandLine.PositionalArguments[position];
                    ActivateInput(parameter, m_instance, new[] { arg.Value });

                    position++;
                    remainingPositional.Remove(arg);
                }
                else
                {
                    ParsedPositionalArgument[] seqArgs = commandLine.PositionalArguments.Skip(position).ToArray();
                    ActivateInput(
                        parameter,
                        m_instance,
                        seqArgs.Select(a => a.Value).ToArray());

                    position += seqArgs.Length;
                    foreach (var s in seqArgs)
                        remainingPositional.Remove(s);
                }

                remainingRequired.Remove(parameter);
            }

            if (throwOnUnrecognizedAndMissing)
            {
                if (remainingPositional.Count > 0)
                {
                    throw CliFxException.UserError(
                        $"Unrecognized argument(s): {string.Join(" ", remainingPositional)}");
                }

                if (remainingRequired.Count > 0)
                {
                    throw CliFxException.UserError(
                        $"Missing required parameter(s): {string.Join(", ", remainingRequired.Select(p => p.ToString(false)))}");
                }
            }
        }

        private void ActivateOptions(
            IReadOnlyList<CommandOptionDescriptor> options,
            ParsedCommandLine commandLine,
            bool throwOnUnrecognizedAndMissing = true)
        {
            var remainingParsedOptions = commandLine.Options.ToList();
            var remainingRequiredOptions = options.Where(o => o.IsRequired).ToList();

            foreach (CommandOptionDescriptor option in options)
            {
                ParsedOption[] matched = commandLine.Options
                    .Where(o => option.MatchesIdentifier(o.Identifier))
                    .ToArray();

                if (matched.Length > 0)
                {
                    string[] rawValues = matched.SelectMany(o => o.Values).ToArray();
                    ActivateInput(option, m_instance, rawValues);

                    if (rawValues.Length > 0 || option.IsBooleanSwitch)
                        remainingRequiredOptions.Remove(option);

                    foreach (ParsedOption m in matched)
                        remainingParsedOptions.Remove(m);
                }
                else if (
                    !string.IsNullOrWhiteSpace(option.EnvironmentVariable) &&
                    m_environmentVariables != null &&
                    m_environmentVariables.TryGetValue(option.EnvironmentVariable, out string envValue))
                {
                    string[] rawValues = !option.IsSequenceBased
                        ? new[] { envValue }
                        : envValue.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries);

                    ActivateInput(option, m_instance, rawValues);

                    if (rawValues.Length > 0)
                        remainingRequiredOptions.Remove(option);
                }
            }

            // Ignore built-in -h / --help / -v / --version if present
            remainingParsedOptions.RemoveAll(o =>
                string.Equals(o.Identifier, "help", StringComparison.OrdinalIgnoreCase) ||
                o.Identifier == "h" ||
                string.Equals(o.Identifier, "version", StringComparison.OrdinalIgnoreCase) ||
                o.Identifier == "v");

            if (throwOnUnrecognizedAndMissing)
            {
                if (remainingParsedOptions.Count > 0)
                {
                    throw CliFxException.UserError(
                        $"Unrecognized option(s): {string.Join(", ", remainingParsedOptions)}");
                }

                if (remainingRequiredOptions.Count > 0)
                {
                    throw CliFxException.UserError(
                        $"Missing required option(s): {string.Join(", ", remainingRequiredOptions.Select(o => o.ToString(false, true, false)))}");
                }
            }
        }

        public void ActivateHelpAndVersionOptions(ParsedCommandLine commandLine)
        {
            if (!(m_instance is ICommandWithHelpOption) && !(m_instance is ICommandWithVersionOption))
                return;

            var specialOptions = new List<CommandOptionDescriptor>();

            if (m_instance is ICommandWithHelpOption)
            {
                CommandOptionDescriptor opt = m_command.Options.FirstOrDefault(o =>
                    string.Equals(o.Property.Name, nameof(ICommandWithHelpOption.IsHelpRequested), StringComparison.OrdinalIgnoreCase));
                if (opt != null)
                    specialOptions.Add(opt);
            }

            if (m_instance is ICommandWithVersionOption)
            {
                CommandOptionDescriptor opt = m_command.Options.FirstOrDefault(o =>
                    string.Equals(o.Property.Name, nameof(ICommandWithVersionOption.IsVersionRequested), StringComparison.OrdinalIgnoreCase));
                if (opt != null)
                    specialOptions.Add(opt);
            }

            if (specialOptions.Count > 0)
            {
                ActivateOptions(specialOptions, commandLine, false);
            }
        }

        public void Activate(ParsedCommandLine commandLine)
        {
            ActivateParameters(m_command.Parameters, commandLine);
            ActivateOptions(m_command.Options, commandLine);
        }
    }
}
