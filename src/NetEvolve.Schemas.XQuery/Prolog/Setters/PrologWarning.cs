namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A diagnostic that does not stop the query: the prolog is valid, and a part of it has no effect.</summary>
internal sealed class PrologWarning
{
    /// <summary>Initializes a new instance of the <see cref="PrologWarning"/> class.</summary>
    /// <param name="message">The message.</param>
    /// <param name="location">The offset and length of the declaration in the query text.</param>
    public PrologWarning(string message, SourceSpan location)
    {
        Message = message;
        Location = location;
    }

    /// <summary>Gets the message.</summary>
    public string Message { get; }

    /// <summary>Gets the offset and length of the declaration in the query text.</summary>
    public SourceSpan Location { get; }
}
