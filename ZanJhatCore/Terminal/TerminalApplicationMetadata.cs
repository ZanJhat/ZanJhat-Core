namespace ZanJhat.Core
{
    /// <summary>
    /// Metadata describing the ZanJhat Core Terminal application for help and version output.
    /// </summary>
    public class TerminalApplicationMetadata
    {
        public string Title { get; }
        public string ExecutableName { get; }
        public string Version { get; }
        public string Description { get; }

        public TerminalApplicationMetadata(
            string title,
            string executableName,
            string version,
            string description)
        {
            Title = title ?? "ZanJhat Terminal";
            ExecutableName = executableName ?? "/";
            Version = version ?? "v3.0.0";
            Description = description;
        }
    }
}
