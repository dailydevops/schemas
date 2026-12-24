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

    /// <summary>
    /// Gets a value indicating whether the declaration belongs to the first part of the prolog (XQuery 1.0, section 4.2): a default namespace
    /// declaration, a setter, a namespace declaration, or an import. Those may come in any order, but all of them in front of the second part, which
    /// holds the variable, function, and option declarations. The default is the second part.
    /// </summary>
    public virtual bool IsFirstPart => false;
}
