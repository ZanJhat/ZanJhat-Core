using System;
using System.Collections.Generic;
using System.Linq;
using Game;

namespace ZanJhat.Core
{
    /// <summary>
    /// Provides real-time contextual autocomplete suggestions for commands, subcommands,
    /// options (--name / -n), enum values, booleans, target selectors (@s/@a/@p/@r), and player names.
    /// </summary>
    public static class CommandAutoCompleter
    {
        public static List<CompletionSuggestion> GetSuggestions(
            string rawInput,
            CommandRootDescriptor root,
            SubsystemConsole subsystemConsole = null,
            int maxResults = 6)
        {
            var suggestions = new List<CompletionSuggestion>();
            if (root == null)
                return suggestions;

            string input = rawInput ?? string.Empty;
            string trimmedStart = input.TrimStart();

            // Only autocomplete when input starts with '/' or when explicitly invoked
            bool hasSlash = trimmedStart.StartsWith("/");
            string body = hasSlash ? trimmedStart.Substring(1) : trimmedStart;
            bool endsWithSpace = body.Length > 0 && char.IsWhiteSpace(body[body.Length - 1]);

            string[] tokens = body.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            // Case 1: Empty command or typing the first command word
            if (tokens.Length == 0 || (tokens.Length == 1 && !endsWithSpace))
            {
                string prefix = tokens.Length == 1 ? tokens[0] : string.Empty;

                // Top-level commands matching prefix
                IEnumerable<CommandDescriptor> topCommands = root.GetChildCommands(null);
                foreach (CommandDescriptor cmd in topCommands.OrderBy(c => c.Name))
                {
                    if (string.IsNullOrEmpty(prefix) ||
                        cmd.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        suggestions.Add(new CompletionSuggestion
                        {
                            DisplayText = "/" + cmd.Name,
                            ReplacementLine = "/" + cmd.Name + " ",
                            Description = cmd.Description
                        });
                    }
                    else if (cmd.Aliases != null)
                    {
                        string matchedAlias = cmd.Aliases.FirstOrDefault(a =>
                            a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
                        if (matchedAlias != null)
                        {
                            suggestions.Add(new CompletionSuggestion
                            {
                                DisplayText = "/" + matchedAlias,
                                ReplacementLine = "/" + matchedAlias + " ",
                                Description = cmd.Description
                            });
                        }
                    }

                    if (suggestions.Count >= maxResults)
                        return suggestions;
                }

                return suggestions;
            }

            // Case 2: Resolve deepest matched command so far
            int activeTokenCount = endsWithSpace ? tokens.Length : tokens.Length - 1;
            string currentTypingToken = endsWithSpace ? string.Empty : tokens[tokens.Length - 1];

            CommandDescriptor matchedCommand = null;
            int matchedTokenIndex = -1;

            for (int len = activeTokenCount; len >= 1; len--)
            {
                string candidateName = string.Join(" ", tokens.Take(len));
                CommandDescriptor found = root.TryFindCommand(candidateName);
                if (found != null)
                {
                    matchedCommand = found;
                    matchedTokenIndex = len;
                    break;
                }
            }

            if (matchedCommand == null)
            {
                return suggestions;
            }

            string commandPrefixText = "/" + string.Join(" ", tokens.Take(activeTokenCount));
            if (activeTokenCount > 0)
                commandPrefixText += " ";

            // 2a. Check if matched command has child subcommands and we are right after the parent command name
            if (matchedTokenIndex == activeTokenCount && !currentTypingToken.StartsWith("-"))
            {
                IReadOnlyList<CommandDescriptor> children = root.GetChildCommands(matchedCommand.Name);
                if (children.Count > 0)
                {
                    int parentLen = matchedCommand.Name.Length;
                    foreach (CommandDescriptor child in children.OrderBy(c => c.Name))
                    {
                        string subName = child.Name.Length > parentLen
                            ? child.Name.Substring(parentLen).Trim()
                            : child.Name;

                        if (string.IsNullOrEmpty(currentTypingToken) ||
                            subName.StartsWith(currentTypingToken, StringComparison.OrdinalIgnoreCase))
                        {
                            suggestions.Add(new CompletionSuggestion
                            {
                                DisplayText = subName,
                                ReplacementLine = commandPrefixText + subName + " ",
                                Description = child.Description
                            });

                            if (suggestions.Count >= maxResults)
                                return suggestions;
                        }
                    }
                }
            }

            // 2b. If user is typing an option (starts with '-')
            if (currentTypingToken.StartsWith("-"))
            {
                foreach (CommandOptionDescriptor opt in matchedCommand.Options)
                {
                    string longFlag = !string.IsNullOrWhiteSpace(opt.Name) ? $"--{opt.Name}" : null;
                    string shortFlag = opt.ShortName.HasValue ? $"-{opt.ShortName.Value}" : null;

                    string display = longFlag ?? shortFlag;
                    if (display != null && display.StartsWith(currentTypingToken, StringComparison.OrdinalIgnoreCase))
                    {
                        suggestions.Add(new CompletionSuggestion
                        {
                            DisplayText = display,
                            ReplacementLine = commandPrefixText + display + " ",
                            Description = opt.Description
                        });
                    }

                    if (suggestions.Count >= maxResults)
                        return suggestions;
                }

                if ("--help".StartsWith(currentTypingToken, StringComparison.OrdinalIgnoreCase))
                {
                    suggestions.Add(new CompletionSuggestion
                    {
                        DisplayText = "--help",
                        ReplacementLine = commandPrefixText + "--help",
                        Description = "Show command help"
                    });
                }

                return suggestions;
            }

            // 2c. Check if previous token is an option expecting a value
            if (activeTokenCount > matchedTokenIndex)
            {
                string prevToken = tokens[activeTokenCount - 1];
                if (prevToken.StartsWith("-") && prevToken.Length > 1)
                {
                    string optId = prevToken.TrimStart('-');
                    CommandOptionDescriptor optDesc = matchedCommand.Options
                        .FirstOrDefault(o => o.MatchesIdentifier(optId));

                    if (optDesc != null && !optDesc.IsBooleanSwitch)
                    {
                        AddTypeValueSuggestions(
                            optDesc.Property,
                            currentTypingToken,
                            commandPrefixText,
                            subsystemConsole,
                            suggestions,
                            maxResults);

                        if (suggestions.Count > 0)
                            return suggestions;
                    }
                }
            }

            // 2d. Suggest positional parameter values or options for the current command
            int positionalIndex = 0;
            for (int i = matchedTokenIndex; i < activeTokenCount; i++)
            {
                if (!tokens[i].StartsWith("-"))
                    positionalIndex++;
            }

            if (positionalIndex < matchedCommand.Parameters.Count)
            {
                CommandParameterDescriptor paramDesc = matchedCommand.Parameters[positionalIndex];
                AddTypeValueSuggestions(
                    paramDesc.Property,
                    currentTypingToken,
                    commandPrefixText,
                    subsystemConsole,
                    suggestions,
                    maxResults);

                if (suggestions.Count == 0 && string.IsNullOrEmpty(currentTypingToken))
                {
                    suggestions.Add(new CompletionSuggestion
                    {
                        DisplayText = paramDesc.ToString(false),
                        ReplacementLine = input,
                        Description = paramDesc.Description
                    });
                }
            }

            // Also offer options if room remains
            foreach (CommandOptionDescriptor opt in matchedCommand.Options)
            {
                if (suggestions.Count >= maxResults)
                    break;

                string flag = !string.IsNullOrWhiteSpace(opt.Name)
                    ? $"--{opt.Name}"
                    : opt.ShortName.HasValue ? $"-{opt.ShortName.Value}" : null;

                if (flag != null &&
                    (string.IsNullOrEmpty(currentTypingToken) || flag.StartsWith(currentTypingToken, StringComparison.OrdinalIgnoreCase)))
                {
                    suggestions.Add(new CompletionSuggestion
                    {
                        DisplayText = flag,
                        ReplacementLine = commandPrefixText + flag + " ",
                        Description = opt.Description
                    });
                }
            }

            return suggestions;
        }

        private static void AddTypeValueSuggestions(
            PropertyDescriptor prop,
            string prefix,
            string commandPrefixText,
            SubsystemConsole subsystemConsole,
            List<CompletionSuggestion> suggestions,
            int maxResults)
        {
            if (prop == null)
                return;

            Type type = Nullable.GetUnderlyingType(prop.Type) ?? prop.Type;

            if (type == typeof(RelativeCoord))
            {
                string[] relCandidates = { "~", "~5", "~-5", "0" };
                foreach (string c in relCandidates)
                {
                    if (string.IsNullOrEmpty(prefix) || c.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        suggestions.Add(new CompletionSuggestion
                        {
                            DisplayText = c,
                            ReplacementLine = commandPrefixText + c + " ",
                            Description = "Coordinate"
                        });
                        if (suggestions.Count >= maxResults)
                            return;
                    }
                }
                return;
            }

            if (type == typeof(PlayerTarget))
            {
                string[] selectors = { "@s", "@a", "@p", "@r" };
                foreach (string sel in selectors)
                {
                    if (string.IsNullOrEmpty(prefix) || sel.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        suggestions.Add(new CompletionSuggestion
                        {
                            DisplayText = sel,
                            ReplacementLine = commandPrefixText + sel + " ",
                            Description = "Target selector"
                        });
                    }
                }

                if (subsystemConsole?.m_subsystemPlayers != null)
                {
                    foreach (ComponentPlayer p in subsystemConsole.m_subsystemPlayers.ComponentPlayers)
                    {
                        string name = p.PlayerData?.Name;
                        if (!string.IsNullOrEmpty(name) &&
                            (string.IsNullOrEmpty(prefix) || name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                        {
                            string quoted = name.Contains(' ') ? $"\"{name}\"" : name;
                            suggestions.Add(new CompletionSuggestion
                            {
                                DisplayText = name,
                                ReplacementLine = commandPrefixText + quoted + " ",
                                Description = "Player"
                            });
                        }
                    }
                }
                return;
            }

            IReadOnlyList<string> validValues = prop.TryGetValidValues();
            if (validValues != null)
            {
                foreach (string val in validValues)
                {
                    if (string.IsNullOrEmpty(prefix) || val.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        suggestions.Add(new CompletionSuggestion
                        {
                            DisplayText = val,
                            ReplacementLine = commandPrefixText + val + " ",
                            Description = type.Name
                        });
                        if (suggestions.Count >= maxResults)
                            return;
                    }
                }
            }
        }
    }
}
