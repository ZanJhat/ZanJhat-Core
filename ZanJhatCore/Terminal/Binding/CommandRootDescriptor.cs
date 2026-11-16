using System;
using System.Collections.Generic;
using System.Linq;

namespace ZanJhat.Core
{
    /// <summary>
    /// Represents the root registry of all available terminal commands and resolves parent/child hierarchies,
    /// including automatic inheritance of parent command aliases by all descendant subcommands.
    /// </summary>
    public class CommandRootDescriptor
    {
        public IReadOnlyList<CommandDescriptor> Commands { get; }

        private readonly Dictionary<string, CommandDescriptor> m_routeMap =
            new Dictionary<string, CommandDescriptor>(StringComparer.OrdinalIgnoreCase);

        public CommandRootDescriptor(IReadOnlyList<CommandDescriptor> commands)
        {
            Commands = commands ?? Array.Empty<CommandDescriptor>();
            BuildRouteMap();
        }

        private void BuildRouteMap()
        {
            m_routeMap.Clear();

            // 1. Register canonical names and direct aliases
            foreach (CommandDescriptor cmd in Commands)
            {
                if (!string.IsNullOrWhiteSpace(cmd.Name))
                {
                    m_routeMap[cmd.Name] = cmd;
                }

                if (cmd.Aliases != null)
                {
                    foreach (string alias in cmd.Aliases)
                    {
                        if (!string.IsNullOrWhiteSpace(alias))
                        {
                            m_routeMap[CommandDescriptor.NormalizeSpaces(alias)] = cmd;
                        }
                    }
                }
            }

            // 2. Propagate parent command aliases to all descendant subcommands (e.g. "inv" alias "inventory" -> "inventory clear", "inventory slot info")
            bool addedNewRoute = true;
            int pass = 0;
            while (addedNewRoute && pass < 5)
            {
                addedNewRoute = false;
                pass++;

                var existingRoutes = m_routeMap.ToArray();
                foreach (var parentRoute in existingRoutes)
                {
                    string routeKey = parentRoute.Key;
                    CommandDescriptor parentCmd = parentRoute.Value;
                    if (string.IsNullOrWhiteSpace(parentCmd.Name))
                        continue;

                    string canonicalPrefix = parentCmd.Name + " ";
                    foreach (CommandDescriptor candidate in Commands)
                    {
                        if (string.IsNullOrWhiteSpace(candidate.Name))
                            continue;

                        if (candidate.Name.StartsWith(canonicalPrefix, StringComparison.OrdinalIgnoreCase))
                        {
                            string suffix = candidate.Name.Substring(parentCmd.Name.Length); // starts with ' '
                            string derivedRoute = CommandDescriptor.NormalizeSpaces(routeKey + suffix);
                            if (!m_routeMap.ContainsKey(derivedRoute))
                            {
                                m_routeMap[derivedRoute] = candidate;
                                addedNewRoute = true;
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Returns all valid command names, direct aliases, and inherited subcommand aliases for command-line routing.
        /// </summary>
        public IReadOnlyList<string> GetCommandNamesAndAliases()
        {
            return m_routeMap.Keys.ToArray();
        }

        public CommandDescriptor TryFindDefaultCommand() =>
            Commands.FirstOrDefault(c => c.IsDefault);

        public CommandDescriptor TryFindCommand(string commandName)
        {
            if (string.IsNullOrWhiteSpace(commandName))
                return TryFindDefaultCommand();

            string normalized = CommandDescriptor.NormalizeSpaces(commandName);
            if (m_routeMap.TryGetValue(normalized, out CommandDescriptor found))
                return found;

            return Commands.FirstOrDefault(c => c.MatchesName(normalized));
        }

        private IReadOnlyList<CommandDescriptor> GetDescendantCommands(
            IReadOnlyList<CommandDescriptor> potentialParentCommands,
            string parentCommandName)
        {
            string canonicalParent = parentCommandName;
            if (!string.IsNullOrWhiteSpace(parentCommandName))
            {
                CommandDescriptor matchedParent = TryFindCommand(parentCommandName);
                if (matchedParent != null && !string.IsNullOrWhiteSpace(matchedParent.Name))
                    canonicalParent = matchedParent.Name;
            }

            var result = new List<CommandDescriptor>();

            foreach (CommandDescriptor candidate in potentialParentCommands)
            {
                if (string.IsNullOrWhiteSpace(candidate.Name))
                    continue;

                if (candidate.MatchesName(canonicalParent))
                    continue;

                bool isDescendant =
                    string.IsNullOrWhiteSpace(canonicalParent) ||
                    candidate.Name.StartsWith(canonicalParent + " ", StringComparison.OrdinalIgnoreCase);

                if (isDescendant)
                    result.Add(candidate);
            }

            return result;
        }

        public IReadOnlyList<CommandDescriptor> GetDescendantCommands(string parentCommandName) =>
            GetDescendantCommands(Commands, parentCommandName);

        public IReadOnlyList<CommandDescriptor> GetChildCommands(string parentCommandName)
        {
            IReadOnlyList<CommandDescriptor> descendants = GetDescendantCommands(parentCommandName);
            var result = descendants.ToList();

            foreach (CommandDescriptor descendant in descendants)
            {
                IReadOnlyList<CommandDescriptor> grandChildren = GetDescendantCommands(descendants, descendant.Name);
                foreach (CommandDescriptor gc in grandChildren)
                {
                    result.Remove(gc);
                }
            }

            return result;
        }
    }
}
