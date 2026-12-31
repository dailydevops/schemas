namespace NetEvolve.Schemas.XPath.Functions.Files;

/// <summary>The kind of access that a path is checked for.</summary>
internal enum FileAccessKind
{
    /// <summary>A read, or a question about the file system: the read roots.</summary>
    Read,

    /// <summary>A creation, a change, or a deletion: the write roots.</summary>
    Write,

    /// <summary>A path function that answers from the text: a read root or a write root.</summary>
    Any,
}
