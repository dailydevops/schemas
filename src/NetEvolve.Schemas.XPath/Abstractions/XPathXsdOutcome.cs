namespace NetEvolve.Schemas.XPath.Abstractions;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>The outcome of one validation of <c>fn:xsd-validator</c>.</summary>
internal sealed class XPathXsdOutcome
{
    /// <summary>Initializes a new instance of the <see cref="XPathXsdOutcome"/> class.</summary>
    /// <param name="isValid">Whether the node is valid.</param>
    /// <param name="typed">The annotated copy of a valid node, <see langword="null"/> when none was asked for or the node is invalid.</param>
    /// <param name="typedRoot">The root of the copy that is the typed node, as a node of <see cref="XPathValidatedDocument.Document"/>.</param>
    /// <param name="issues">The invalidities.</param>
    internal XPathXsdOutcome(
        bool isValid,
        XPathValidatedDocument? typed,
        XmlNode typedRoot,
        IReadOnlyList<XPathXsdIssue> issues
    )
    {
        IsValid = isValid;
        Typed = typed;
        TypedRoot = typedRoot;
        Issues = issues;
    }

    /// <summary>Gets a value indicating whether the node is valid; a lax assessment without a declaration is valid.</summary>
    internal bool IsValid { get; }

    /// <summary>Gets the annotated copy; <see langword="null"/> unless the node is valid and the typed node was asked for.</summary>
    internal XPathValidatedDocument? Typed { get; }

    /// <summary>Gets the root of the typed node inside <see cref="Typed"/>: its document node for a document node, its parentless element for an element, its parentless attribute for an attribute.</summary>
    internal XmlNode TypedRoot { get; }

    /// <summary>Gets the invalidities; empty when the node is valid or the details were not asked for.</summary>
    internal IReadOnlyList<XPathXsdIssue> Issues { get; }
}
