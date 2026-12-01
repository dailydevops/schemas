namespace NetEvolve.Schemas.Xml.Contracts;

using System;
using NetEvolve.Schemas.Xml.Dtd.Contracts;

/// <summary>
/// A struct wrapper that lets a sink of a value type receive <see cref="IXmlAttributeInfoSink.AttributeInfo"/>: the reader
/// offers the event to a class sink and to this wrapper, but not to a bare struct sink (#879).
/// </summary>
/// <typeparam name="TSink">The struct sink that receives the events of <see cref="IXmlSink"/> and the attribute info events.</typeparam>
/// <remarks>
/// <para>
/// The wrapper moves the sink into a heap object that it references, so the reader reaches the attribute info event through
/// that reference and never boxes or copies the sink. The cost is one allocation when the wrapper is created. A copy of the
/// wrapper shares the sink; read the state after the read through <see cref="Sink"/>, not through the struct that was passed
/// to the wrapper. A <see langword="default"/> wrapper holds no sink and must not be used.
/// </para>
/// <para>
/// The wrapper forwards the events of <see cref="IXmlSink"/> and <see cref="IXmlAttributeInfoSink"/> only; it does not offer
/// <see cref="IXmlSkippedEntitySink"/> to the wrapped sink. On netstandard2.0 the reader boxes the wrapper, a single reference,
/// for each start tag that has attributes.
/// </para>
/// </remarks>
public readonly struct XmlAttributeInfoStructSink<TSink>
    : IXmlAttributeInfoSink,
        IEquatable<XmlAttributeInfoStructSink<TSink>>
    where TSink : struct, IXmlAttributeInfoSink
{
    private readonly StructSinkHolder<TSink> _holder;

    /// <summary>Initializes a new instance of the <see cref="XmlAttributeInfoStructSink{TSink}"/> struct.</summary>
    /// <param name="sink">The struct sink to wrap; the wrapper owns this copy.</param>
    public XmlAttributeInfoStructSink(TSink sink) => _holder = new StructSinkHolder<TSink>(sink);

    /// <summary>Gets a reference to the wrapped sink, whose state the events changed.</summary>
    public ref TSink Sink => ref _holder.Sink;

    /// <inheritdoc />
    public XmlNameTable Names => _holder.Names;

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration) => _holder.StartDocument(in declaration);

    /// <inheritdoc />
    public void EndDocument() => _holder.EndDocument();

    /// <inheritdoc />
    public void StartElement(XmlName name, XmlPosition position) => _holder.StartElement(name, position);

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => _holder.NamespaceDeclaration(prefix, uri);

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value) => _holder.Attribute(name, value);

    /// <inheritdoc />
    public void AttributeInfo(in ValidationAttributeInfo attribute) => _holder.AttributeInfo(in attribute);

    /// <inheritdoc />
    public void EndAttributes() => _holder.EndAttributes();

    /// <inheritdoc />
    public void EndElement(XmlName name) => _holder.EndElement(name);

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind) => _holder.Text(text, kind);

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text) => _holder.Comment(text);

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
        _holder.ProcessingInstruction(target, data);

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype) => _holder.Doctype(in doctype);

    /// <inheritdoc />
    public bool Equals(XmlAttributeInfoStructSink<TSink> other) => ReferenceEquals(_holder, other._holder);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XmlAttributeInfoStructSink<TSink> other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        _holder is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_holder);

    /// <summary>Determines whether both wrappers share the same wrapped sink.</summary>
    /// <param name="left">The first wrapper.</param>
    /// <param name="right">The second wrapper.</param>
    /// <returns><see langword="true"/> when both wrap the same sink.</returns>
    public static bool operator ==(XmlAttributeInfoStructSink<TSink> left, XmlAttributeInfoStructSink<TSink> right) =>
        left.Equals(right);

    /// <summary>Determines whether the wrappers wrap different sinks.</summary>
    /// <param name="left">The first wrapper.</param>
    /// <param name="right">The second wrapper.</param>
    /// <returns><see langword="true"/> when they wrap different sinks.</returns>
    public static bool operator !=(XmlAttributeInfoStructSink<TSink> left, XmlAttributeInfoStructSink<TSink> right) =>
        !left.Equals(right);
}
