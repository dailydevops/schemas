namespace NetEvolve.Schemas.XPath.Functions.Files;

/// <summary>A path that the guard has accepted: canonical, inside a root, and (where it touches the file system) free of links.</summary>
internal readonly struct GuardedPath
{
    internal GuardedPath(string full, bool isRoot, bool trailing)
    {
        Full = full;
        IsRoot = isRoot;
        Trailing = trailing;
    }

    /// <summary>Gets the canonical path without a trailing separator.</summary>
    internal string Full { get; }

    /// <summary>Gets a value indicating whether the path is a root directory itself.</summary>
    internal bool IsRoot { get; }

    /// <summary>Gets a value indicating whether the text of the path ended with a separator.</summary>
    internal bool Trailing { get; }
}
