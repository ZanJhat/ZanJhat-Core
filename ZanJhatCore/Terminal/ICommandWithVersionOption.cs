namespace ZanJhat.Core
{
    /// <summary>
    /// Optional interface for commands that explicitly bind a version option.
    /// </summary>
    public interface ICommandWithVersionOption
    {
        bool IsVersionRequested { get; }
    }
}
