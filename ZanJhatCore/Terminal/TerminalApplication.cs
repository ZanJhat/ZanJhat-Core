using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ZanJhat.Core
{
    /// <summary>
    /// Core facade that parses, binds, validates, and executes commands in the Survivalcraft 2 Terminal.
    /// Modeled directly after CliFx's <c>CommandLineApplication</c>.
    /// </summary>
    public class TerminalApplication
    {
        public TerminalApplicationMetadata Metadata { get; }
        public TerminalApplicationConfiguration Configuration { get; }
        public ITypeInstantiator TypeInstantiator { get; }
        public CommandRootDescriptor Root { get; private set; }

        public TerminalApplication(
            TerminalApplicationMetadata metadata,
            TerminalApplicationConfiguration configuration,
            ITypeInstantiator typeInstantiator)
        {
            Metadata = metadata;
            Configuration = configuration;
            TypeInstantiator = typeInstantiator ?? DefaultTypeInstantiator.Instance;
            Root = new CommandRootDescriptor(configuration.Commands);
        }

        public void RebuildRoot(IReadOnlyList<CommandDescriptor> commands)
        {
            Root = new CommandRootDescriptor(commands);
        }

        public async ValueTask<int> RunAsync(
            IConsole console,
            IReadOnlyList<string> commandLineArguments,
            IReadOnlyDictionary<string, string> environmentVariables)
        {
            console.ResetColor();

            try
            {
                IReadOnlyList<string> availableNames = Root.GetCommandNamesAndAliases();

                // First pass to resolve the target command name
                ParsedCommandLine initialParse = ParsedCommandLine.Parse(commandLineArguments, availableNames);

                CommandDescriptor command = !string.IsNullOrWhiteSpace(initialParse.CommandName)
                    ? Root.TryFindCommand(initialParse.CommandName)
                    : Root.TryFindDefaultCommand();

                if (command == null)
                {
                    string attempted = commandLineArguments.Count > 0 ? commandLineArguments[0] : string.Empty;
                    if (!string.IsNullOrWhiteSpace(attempted) && !attempted.StartsWith("-"))
                    {
                        console.WriteError($"Unknown command: '/{attempted}'. Type '/help' to view all available commands.");
                        SuggestSimilarCommands(console, attempted);
                        return 1;
                    }

                    // Show root application help
                    var rootDummy = new CommandDescriptor(
                        typeof(ICommand),
                        null,
                        Metadata.Description,
                        Array.Empty<CommandInputDescriptor>());
                    var rootHelpCtx = new HelpContext(Metadata, Root, rootDummy, null);
                    console.WriteHelp(rootHelpCtx);
                    return 0;
                }

                // Re-parse with full awareness of target command's boolean switches & scalar options
                ParsedCommandLine commandLine = ParsedCommandLine.Parse(commandLineArguments, availableNames, command);

                // Preview mode check
                if (!string.IsNullOrWhiteSpace(Configuration.PreviewModeEnvironmentVariable) &&
                    environmentVariables != null &&
                    environmentVariables.TryGetValue(Configuration.PreviewModeEnvironmentVariable, out string previewVal) &&
                    string.Equals(previewVal, "true", StringComparison.OrdinalIgnoreCase))
                {
                    WriteCommandLinePreview(console, commandLine);
                }

                // Instantiate command
                ICommand instance = TypeInstantiator.CreateInstance(command);

                // Capture default property values for Help rendering
                var defaultValues = new Dictionary<CommandInputDescriptor, object>();
                foreach (CommandInputDescriptor input in command.Inputs)
                {
                    try
                    {
                        defaultValues[input] = input.Property.GetValue(instance);
                    }
                    catch
                    {
                        // Ignore
                    }
                }

                var helpContext = new HelpContext(Metadata, Root, command, defaultValues);
                var activator = new CommandActivator(command, instance, environmentVariables);

                activator.ActivateHelpAndVersionOptions(commandLine);

                // Handle --help / -h automatically for all commands
                if (commandLine.IsHelpRequested ||
                    (instance is ICommandWithHelpOption helpCmd && helpCmd.IsHelpRequested))
                {
                    console.WriteHelp(helpContext);
                    return 0;
                }

                // Handle --version / -v
                if (commandLine.IsVersionRequested ||
                    (instance is ICommandWithVersionOption verCmd && verCmd.IsVersionRequested))
                {
                    console.WriteLine($"{Metadata.Title} {Metadata.Version}");
                    return 0;
                }

                // If this is a parent container command with child subcommands and no inputs/execution body
                if (instance is ContainerCommandStub)
                {
                    if (commandLine.PositionalArguments.Count > 0)
                    {
                        string unknownSub = commandLine.PositionalArguments[0].Value;
                        console.WriteError($"Unknown subcommand '{unknownSub}' for '/{command.Name}'.");
                    }
                    console.WriteHelp(helpContext);
                    return commandLine.PositionalArguments.Count > 0 ? 1 : 0;
                }

                try
                {
                    activator.Activate(commandLine);
                    await instance.ExecuteAsync(console);
                    return 0;
                }
                catch (CliFxException ex)
                {
                    console.WriteException(ex);

                    if (ex.ShowHelp)
                    {
                        console.WriteLine();
                        console.WriteHelp(helpContext);
                    }

                    return ex.ExitCode;
                }
            }
            catch (Exception ex)
            {
                console.WriteException(ex);
                return 1;
            }
            finally
            {
                if (console is SurvivalcraftConsole scConsole)
                {
                    scConsole.FlushAll();
                }
            }
        }

        private void SuggestSimilarCommands(IConsole console, string attempted)
        {
            string[] candidates = Root.GetCommandNamesAndAliases()
                .Where(n => n.Contains(attempted, StringComparison.OrdinalIgnoreCase) ||
                            LevenshteinDistance(n.ToLowerInvariant(), attempted.ToLowerInvariant()) <= 2)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(4)
                .Select(n => "/" + n)
                .ToArray();

            if (candidates.Length > 0)
            {
                console.WriteInfo($"Did you mean: {string.Join(", ", candidates)}?");
            }
        }

        private static void WriteCommandLinePreview(IConsole console, ParsedCommandLine commandLine)
        {
            using (console.WithForegroundColor(ConsoleColor.DarkGray))
            {
                console.Write("[PREVIEW] ");
                console.Write($"Command='{commandLine.CommandName ?? "<default>"}' ");
                if (commandLine.PositionalArguments.Count > 0)
                {
                    console.Write($"Params=[{string.Join(", ", commandLine.PositionalArguments)}] ");
                }
                if (commandLine.Options.Count > 0)
                {
                    console.Write($"Options=[{string.Join(", ", commandLine.Options)}]");
                }
                console.WriteLine();
            }
        }

        private static int LevenshteinDistance(string s, string t)
        {
            if (string.IsNullOrEmpty(s)) return t?.Length ?? 0;
            if (string.IsNullOrEmpty(t)) return s.Length;

            int[,] d = new int[s.Length + 1, t.Length + 1];
            for (int i = 0; i <= s.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= t.Length; j++) d[0, j] = j;

            for (int i = 1; i <= s.Length; i++)
            {
                for (int j = 1; j <= t.Length; j++)
                {
                    int cost = (t[j - 1] == s[i - 1]) ? 0 : 1;
                    d[i, j] = Math.Min(
                        Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                        d[i - 1, j - 1] + cost);
                }
            }
            return d[s.Length, t.Length];
        }
    }

    /// <summary>
    /// Base class for parent command groups (e.g. <c>/inv</c>, <c>/export</c>, <c>/effect</c>)
    /// that route to subcommands and display their subcommand list when invoked directly.
    /// </summary>
    public abstract class ContainerCommandStub : ICommand
    {
        public ValueTask ExecuteAsync(IConsole console) => default;
    }
}
