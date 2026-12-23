namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System.Collections.Generic;

/// <summary>A node as seen by the streaming matcher: its kind and lexical name, plus the attributes of an element or the value of an attribute for predicates; no tree links.</summary>
internal sealed class StxNodeEvent
{
    internal StxNodeEvent(
        StxNodeKind kind,
        string? prefix = null,
        string? localName = null,
        string? namespaceUri = null,
        IReadOnlyDictionary<string, string>? attributes = null,
        string? value = null
    )
    {
        Kind = kind;
        Prefix = prefix;
        LocalName = localName;
        NamespaceUri = namespaceUri;
        Attributes = attributes;
        Value = value;
    }

    /// <summary>Gets the kind.</summary>
    internal StxNodeKind Kind { get; }

    /// <summary>Gets the namespace prefix of an element or attribute, or <see langword="null"/>.</summary>
    internal string? Prefix { get; }

    /// <summary>Gets the namespace name of an element or attribute, or <see langword="null"/> for none.</summary>
    internal string? NamespaceUri { get; }

    /// <summary>Gets the local name of an element or attribute, or the target of a processing instruction.</summary>
    internal string? LocalName { get; }

    /// <summary>Gets the attributes of an element by <see cref="StxAttributeKey"/>, or <see langword="null"/> when none were captured. Only a predicate reads them.</summary>
    internal IReadOnlyDictionary<string, string>? Attributes { get; }

    /// <summary>Gets the string value of an attribute node, or <see langword="null"/> when it is not known at the time of the event.</summary>
    internal string? Value { get; }
}
