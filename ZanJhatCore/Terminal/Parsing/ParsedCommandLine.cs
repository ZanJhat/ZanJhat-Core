using System;
using System.Collections.Generic;
using System.Linq;

namespace ZanJhat.Core
{
    /// <summary>
    /// Parses a sequence of CLI tokens into a structured <see cref="ParsedCommandLine" /> containing
    /// the matched command name, positional arguments, and named options.
    /// </summary>
    public class ParsedCommandLine
    {
        public string CommandName { get; }
        public IReadOnlyList<ParsedPositionalArgument> PositionalArguments { get; }
        public IReadOnlyList<ParsedOption> Options { get; }

        public bool IsHelpRequested =>
            Options.Any(o =>
                string.Equals(o.Identifier, "help", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(o.Identifier, "h", StringComparison.Ordinal));

        public bool IsVersionRequested =>
            Options.Any(o =>
                string.Equals(o.Identifier, "version", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(o.Identifier, "v", StringComparison.Ordinal));

        public ParsedCommandLine(
            string commandName,
            IReadOnlyList<ParsedPositionalArgument> positionalArguments,
            IReadOnlyList<ParsedOption> options)
        {
            CommandName = commandName;
            PositionalArguments = positionalArguments ?? Array.Empty<ParsedPositionalArgument>();
            Options = options ?? Array.Empty<ParsedOption>();
        }

        private static string ParseCommandName(
            IReadOnlyList<string> commandLineArguments,
            ISet<string> commandNames,
            ref int index)
        {
            var potentialComponents = new List<string>();
            string matchedCommandName = null;
            int lastMatchedIndex = index;

            for (int i = index; i < commandLineArguments.Count; i++)
            {
                string argument = commandLineArguments[i];
                if (IsOptionToken(argument))
                    break;

                potentialComponents.Add(argument);
                string candidate = string.Join(" ", potentialComponents);

                if (commandNames.Contains(candidate))
                {
                    matchedCommandName = candidate;
                    lastMatchedIndex = i;
                }
            }

            if (!string.IsNullOrWhiteSpace(matchedCommandName))
            {
                index = lastMatchedIndex + 1;
            }

            return matchedCommandName;
        }

        private static bool IsLongOption(string arg) =>
            arg.StartsWith("--", StringComparison.Ordinal) &&
            arg.Length > 2 &&
            char.IsLetter(arg[2]);

        private static bool IsShortOptionCluster(string arg) =>
            arg.StartsWith("-", StringComparison.Ordinal) &&
            !arg.StartsWith("--", StringComparison.Ordinal) &&
            arg.Length > 1 &&
            char.IsLetter(arg[1]);

        private static bool IsOptionToken(string arg) =>
            IsLongOption(arg) || IsShortOptionCluster(arg);

        public static ParsedCommandLine Parse(
            IReadOnlyList<string> commandLineArguments,
            IReadOnlyList<string> availableCommandNames,
            CommandDescriptor targetCommand = null)
        {
            int index = 0;
            var commandSet = new HashSet<string>(
                availableCommandNames ?? Array.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);

            string parsedCommandName = ParseCommandName(commandLineArguments, commandSet, ref index);

            var positionalArgs = new List<ParsedPositionalArgument>();
            var parsedOptions = new List<ParsedOption>();

            string currentOptionId = null;
            var currentOptionValues = new List<string>();
            bool endOfOptions = false;

            void FlushCurrentOption()
            {
                if (!string.IsNullOrWhiteSpace(currentOptionId))
                {
                    parsedOptions.Add(new ParsedOption(currentOptionId, currentOptionValues.ToArray()));
                    currentOptionId = null;
                    currentOptionValues = new List<string>();
                }
            }

            bool IsCurrentOptionBooleanSwitch()
            {
                if (string.IsNullOrWhiteSpace(currentOptionId))
                    return false;

                if (string.Equals(currentOptionId, "help", StringComparison.OrdinalIgnoreCase) ||
                    currentOptionId == "h" ||
                    string.Equals(currentOptionId, "version", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (targetCommand != null)
                {
                    CommandOptionDescriptor optDesc = targetCommand.Options
                        .FirstOrDefault(o => o.MatchesIdentifier(currentOptionId));
                    if (optDesc != null && optDesc.IsBooleanSwitch)
                        return true;
                }

                return false;
            }

            bool IsCurrentOptionSingleScalar()
            {
                if (string.IsNullOrWhiteSpace(currentOptionId) || targetCommand == null)
                    return false;

                CommandOptionDescriptor optDesc = targetCommand.Options
                    .FirstOrDefault(o => o.MatchesIdentifier(currentOptionId));
                return optDesc != null && !optDesc.IsSequenceBased;
            }

            for (; index < commandLineArguments.Count; index++)
            {
                string argument = commandLineArguments[index];

                if (endOfOptions)
                {
                    positionalArgs.Add(new ParsedPositionalArgument(argument));
                    continue;
                }

                if (argument == "--")
                {
                    FlushCurrentOption();
                    endOfOptions = true;
                    continue;
                }

                if (IsLongOption(argument))
                {
                    FlushCurrentOption();

                    string body = argument.Substring(2);
                    int eqIdx = body.IndexOf('=');
                    if (eqIdx > 0)
                    {
                        string id = body.Substring(0, eqIdx);
                        string val = body.Substring(eqIdx + 1);
                        parsedOptions.Add(new ParsedOption(id, new[] { val }));
                    }
                    else
                    {
                        currentOptionId = body;
                    }
                }
                else if (IsShortOptionCluster(argument))
                {
                    FlushCurrentOption();

                    string body = argument.Substring(1);
                    int eqIdx = body.IndexOf('=');
                    if (eqIdx > 0)
                    {
                        string flags = body.Substring(0, eqIdx);
                        string val = body.Substring(eqIdx + 1);
                        for (int c = 0; c < flags.Length - 1; c++)
                        {
                            parsedOptions.Add(new ParsedOption(flags[c].ToString(), Array.Empty<string>()));
                        }
                        parsedOptions.Add(new ParsedOption(flags[flags.Length - 1].ToString(), new[] { val }));
                    }
                    else
                    {
                        for (int c = 0; c < body.Length - 1; c++)
                        {
                            parsedOptions.Add(new ParsedOption(body[c].ToString(), Array.Empty<string>()));
                        }
                        currentOptionId = body[body.Length - 1].ToString();
                    }
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(currentOptionId))
                    {
                        // If the active option is a boolean switch and the next token is not a boolean literal,
                        // flush the boolean switch and treat this token as a positional argument!
                        if (IsCurrentOptionBooleanSwitch() && !IsBooleanLiteral(argument))
                        {
                            FlushCurrentOption();
                            positionalArgs.Add(new ParsedPositionalArgument(argument));
                        }
                        else
                        {
                            currentOptionValues.Add(argument);
                            if (IsCurrentOptionSingleScalar())
                            {
                                FlushCurrentOption();
                            }
                        }
                    }
                    else
                    {
                        positionalArgs.Add(new ParsedPositionalArgument(argument));
                    }
                }
            }

            FlushCurrentOption();

            return new ParsedCommandLine(parsedCommandName, positionalArgs, parsedOptions);
        }

        private static bool IsBooleanLiteral(string val)
        {
            return string.Equals(val, "true", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(val, "false", StringComparison.OrdinalIgnoreCase);
        }
    }
}
