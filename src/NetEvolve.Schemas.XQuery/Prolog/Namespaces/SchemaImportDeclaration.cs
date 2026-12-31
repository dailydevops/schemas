namespace NetEvolve.Schemas.XQuery.Prolog.Namespaces;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>The declaration <c>import schema (namespace p = | default element namespace)? "uri" (at "hint", ...)?;</c> of a host that opted in to schema awareness.</summary>
internal sealed class SchemaImportDeclaration : PrologDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="SchemaImportDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="prefix">The prefix that the import binds, <see langword="null"/> when it binds none.</param>
    /// <param name="isDefaultElementNamespace">Whether the import sets the default element namespace.</param>
    /// <param name="targetNamespace">The target namespace; empty for none.</param>
    public SchemaImportDeclaration(
        SourceSpan location,
        string? prefix,
        bool isDefaultElementNamespace,
        string targetNamespace
    )
        : base(location)
    {
        Prefix = prefix;
        IsDefaultElementNamespace = isDefaultElementNamespace;
        TargetNamespace = targetNamespace;
    }

    /// <summary>Gets the prefix that the import binds, <see langword="null"/> when it binds none.</summary>
    public string? Prefix { get; }

    /// <summary>Gets a value indicating whether the import sets the default element namespace.</summary>
    public bool IsDefaultElementNamespace { get; }

    /// <summary>Gets the target namespace.</summary>
    public string TargetNamespace { get; }

    /// <inheritdoc/>
    public override bool IsFirstPart => true;
}
