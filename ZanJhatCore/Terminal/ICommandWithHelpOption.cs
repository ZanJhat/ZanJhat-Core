namespace ZanJhat.Core
{
    /// <summary>
    /// Optional interface for commands that explicitly bind a custom help property.
    /// Note: The terminal automatically handles <c>--help</c> and <c>-h</c> for all commands even without this interface.
    /// </summary>
    public interface ICommandWithHelpOption
    {
        bool IsHelpRequested { get; }
    }
}
