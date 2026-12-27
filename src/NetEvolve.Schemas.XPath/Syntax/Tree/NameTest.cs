namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>Name test or wildcard (productions NameTest and Wildcard).</summary>
internal sealed class NameTest : NodeTest
{
    /// <summary>Initializes a new instance of the <see cref="NameTest"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="kind">Gets the kind.</param>
    /// <param name="prefix">Gets the prefix; set for a QName that has one and for <c>prefix:*</c>, <see langword="null"/> otherwise.</param>
    /// <param name="localName">Gets the local name; set for a QName and for <c>*:local</c>, <see langword="null"/> otherwise.</param>
    /// <param name="namespaceUri">Gets the namespace URI of a <c>Q{uri}local</c> name or a <c>Q{uri}*</c> wildcard, otherwise <see langword="null"/>.</param>
    public NameTest(
        SourceSpan location,
        NameTestKind kind,
        string? prefix,
        string? localName,
        string? namespaceUri = null
    )
        : base(location)
    {
        Kind = kind;
        LocalName = localName;

        // A prefix and a namespace URI never occur together (a prefix is resolved by the static context, a URI is the namespace itself), so
        // one slot holds the one that is set; a test that is given both keeps a pair, which no parser input produces.
        if (prefix is not null && namespaceUri is not null)
        {
            _form = QualifierForm.Both;
            _qualifier = new string[] { prefix, namespaceUri };
        }
        else if (prefix is not null)
        {
            _form = QualifierForm.Prefix;
            _qualifier = prefix;
        }
        else if (namespaceUri is not null)
        {
            _form = QualifierForm.Uri;
            _qualifier = namespaceUri;
        }
    }

    private enum QualifierForm : byte
    {
        None,
        Prefix,
        Uri,
        Both,
    }

    private readonly object? _qualifier;
    private readonly QualifierForm _form;

    /// <summary>Gets the kind.</summary>
    public NameTestKind Kind { get; }

    /// <summary>Gets the prefix; set for a QName that has one and for <c>prefix:*</c>, <see langword="null"/> otherwise.</summary>
    public string? Prefix =>
        _form switch
        {
            QualifierForm.Prefix => (string?)_qualifier,
            QualifierForm.Both => ((string[])_qualifier!)[0],
            _ => null,
        };

    /// <summary>Gets the local name; set for a QName and for <c>*:local</c>, <see langword="null"/> otherwise.</summary>
    public string? LocalName { get; }

    /// <summary>Gets the namespace URI of a <c>Q{uri}local</c> name or a <c>Q{uri}*</c> wildcard, otherwise <see langword="null"/>.</summary>
    public string? NamespaceUri =>
        _form switch
        {
            QualifierForm.Uri => (string?)_qualifier,
            QualifierForm.Both => ((string[])_qualifier!)[1],
            _ => null,
        };

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitNameTest(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitNameTest(this);
}
