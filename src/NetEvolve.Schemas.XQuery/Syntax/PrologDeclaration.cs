namespace NetEvolve.Schemas.XQuery.Syntax;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Base of the prolog declarations a feature adds, such as <c>declare namespace</c>.</summary>
internal abstract class PrologDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="PrologDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration in the query text, with its separator.</param>
    protected PrologDeclaration(SourceSpan location) => Location = location;

    /// <summary>Gets the offset and length of the declaration in the query text.</summary>
    public SourceSpan Location { get; }
}
