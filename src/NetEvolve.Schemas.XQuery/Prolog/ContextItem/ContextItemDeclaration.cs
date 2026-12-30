namespace NetEvolve.Schemas.XQuery.Prolog.ContextItem;

using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The declaration <c>declare context item as T := E;</c> or <c>declare context item as T external := E;</c> (XQuery 3.0, section 4.15), or its XQuery 4.0
/// form <c>declare context value</c>, whose value may be any sequence. It is kept among the
/// variable declarations: the initial context item is computed and checked like the value of a global variable, in the same order of declarations, and
/// the modules of a program share one table of them. Its name lies in a namespace that no query can write.
/// </summary>
internal sealed class ContextItemDeclaration : VariableDeclaration
{
    /// <summary>The namespace of the reserved name; a library module appends its target namespace, so that every module has a name of its own.</summary>
    internal const string ReservedNamespace = "urn:netevolve:schemas:xquery:context-item:";

    /// <summary>The local name of the reserved name; it is no NCName, so no variable declaration can have it.</summary>
    internal const string LocalName = ".";

    /// <summary>Initializes a new instance of the <see cref="ContextItemDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="type">The declared type, <see langword="null"/> when the declaration has none.</param>
    /// <param name="initializer">The initial value or the default value of an external context item, <see langword="null"/> for none.</param>
    /// <param name="isExternal">Whether the host may supply the context item.</param>
    /// <param name="isValue">Whether the declaration is <c>declare context value</c>.</param>
    public ContextItemDeclaration(
        SourceSpan location,
        SequenceType? type,
        Expression? initializer,
        bool isExternal,
        bool isValue
    )
        : base(
            location,
            new QualifiedName(location, null, LocalName, ReservedNamespace),
            type,
            initializer,
            isExternal
        ) => IsValue = isValue;

    /// <summary>Gets a value indicating whether the declaration is <c>declare context value</c>, so the context value need not be one item.</summary>
    public bool IsValue { get; }
}
