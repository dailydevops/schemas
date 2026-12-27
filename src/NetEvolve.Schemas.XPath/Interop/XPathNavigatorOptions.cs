namespace NetEvolve.Schemas.XPath.Interop;

using NetEvolve.Schemas.XPath.Abstractions;

/// <summary>
/// The options of a navigator over the library tree. The type is immutable; <see cref="Default"/> holds the defaults and every <c>With</c> method returns a copy,
/// so the type can grow without breaking callers.
/// </summary>
/// <remarks>
/// A tree that carries no type information, which is every tree after parsing, reports untyped values. A validation result supplies the annotations
/// through <see cref="TypedDocument"/>: the annotated result of the Xsd package implements <see cref="IXPathTypedDocument"/>, so a validated tree needs no further dependency.
/// </remarks>
public sealed class XPathNavigatorOptions
{
    private XPathNavigatorOptions() { }

    /// <summary>Gets the options with every option at its default: no typed document, so every node is untyped.</summary>
    public static XPathNavigatorOptions Default { get; } = new();

    /// <summary>Gets the typed document that supplies the type annotations and typed values of the nodes, <see langword="null"/> for an untyped navigator (the default).</summary>
    public IXPathTypedDocument? TypedDocument { get; private set; }

    /// <summary>Returns options with the typed document set.</summary>
    /// <param name="value">The typed document; <see langword="null"/> for an untyped navigator.</param>
    /// <returns>The options; this instance when the value does not change.</returns>
    public XPathNavigatorOptions WithTypedDocument(IXPathTypedDocument? value) =>
        ReferenceEquals(value, TypedDocument) ? this : new XPathNavigatorOptions { TypedDocument = value };
}
