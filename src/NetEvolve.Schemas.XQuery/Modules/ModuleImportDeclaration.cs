namespace NetEvolve.Schemas.XQuery.Modules;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>The declaration <c>import module (namespace p =)? "uri" (at "hint", ...)?;</c> (XQuery 1.0, section 4.11). It belongs to the first part of the prolog.</summary>
internal sealed class ModuleImportDeclaration : PrologDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="ModuleImportDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="prefix">The prefix that the import binds, <see langword="null"/> when it binds none.</param>
    /// <param name="targetNamespace">The target namespace, with its white space collapsed.</param>
    /// <param name="locationHints">The location hints in the order they are written.</param>
    public ModuleImportDeclaration(
        SourceSpan location,
        string? prefix,
        string targetNamespace,
        IReadOnlyList<string> locationHints
    )
        : base(location)
    {
        Prefix = prefix;
        TargetNamespace = targetNamespace;
        LocationHints = locationHints;
    }

    /// <summary>Gets the prefix that the import binds, <see langword="null"/> when it binds none.</summary>
    public string? Prefix { get; }

    /// <summary>Gets the target namespace.</summary>
    public string TargetNamespace { get; }

    /// <summary>Gets the location hints in the order they are written; empty when the import has none.</summary>
    public IReadOnlyList<string> LocationHints { get; }

    /// <inheritdoc/>
    public override bool IsFirstPart => true;
}
