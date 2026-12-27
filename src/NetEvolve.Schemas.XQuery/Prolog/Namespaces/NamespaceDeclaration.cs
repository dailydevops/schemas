namespace NetEvolve.Schemas.XQuery.Prolog.Namespaces;

using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>The declaration <c>declare namespace prefix = "uri";</c> (XQuery 1.0, section 4.13).</summary>
internal sealed class NamespaceDeclaration : PrologDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="NamespaceDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="prefix">The prefix.</param>
    /// <param name="namespaceName">The namespace name; the empty string removes the binding of the prefix.</param>
    /// <param name="isModuleDeclaration">Whether the binding is the one that the module declaration of a library module makes (section 4.2).</param>
    public NamespaceDeclaration(
        SourceSpan location,
        string prefix,
        string namespaceName,
        bool isModuleDeclaration = false
    )
        : base(location)
    {
        Prefix = prefix;
        NamespaceName = namespaceName;
        IsModuleDeclaration = isModuleDeclaration;
    }

    /// <summary>Gets the prefix.</summary>
    public string Prefix { get; }

    /// <summary>Gets the namespace name, with its white space collapsed.</summary>
    public string NamespaceName { get; }

    /// <summary>Gets a value indicating whether the binding is the one of the module declaration of a library module; an import of that namespace may bind the same prefix again.</summary>
    public bool IsModuleDeclaration { get; }

    /// <inheritdoc/>
    public override bool IsFirstPart => true;
}
