namespace NetEvolve.Schemas.XPath.Evaluation.Axes;

using System;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A node test with its names resolved to namespace URIs; <see cref="Bind(XmlNameTable)"/> ties it to the name table of a tree.</summary>
/// <remarks>
/// A <see langword="null"/> local name or namespace URI is a wildcard; the empty namespace URI is the absent namespace. Limitations:
/// <c>schema-element()</c> and <c>schema-attribute()</c> (#52) and type names in <c>element()</c> and <c>attribute()</c> (XP-21) are not
/// handled here; <see cref="TryFromSyntax"/> reports them as unsupported.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
internal readonly struct XPathNodeTest
{
    private readonly XPathNodeTestKind _kind;
    private readonly string? _local;
    private readonly string? _namespaceUri;
    private readonly bool _requireDocumentElement;
    private readonly XPathNameForm _nameForm;
    private readonly bool _implicitXml;

    private XPathNodeTest(
        XPathNodeTestKind kind,
        string? local,
        string? namespaceUri,
        bool requireDocumentElement,
        XPathNameForm nameForm = XPathNameForm.None,
        bool implicitXml = false
    )
    {
        _implicitXml = implicitXml;
        _nameForm = nameForm;
        _kind = kind;
        _local = local;
        _namespaceUri = namespaceUri;
        _requireDocumentElement = requireDocumentElement;
    }

    /// <summary>Returns the test with the implicit <c>xml</c> namespace node of the namespace axis switched on or off (XPath 4.0); the lowering switches it on under V40.</summary>
    /// <param name="implicitXml">Whether the namespace axis delivers the node.</param>
    /// <returns>The test.</returns>
    public XPathNodeTest WithImplicitXml(bool implicitXml) =>
        new(_kind, _local, _namespaceUri, _requireDocumentElement, _nameForm, implicitXml);

    /// <summary>Determines whether the namespace axis delivers the implicit <c>xml</c> namespace node, see <see cref="WithImplicitXml"/>.</summary>
    /// <returns><see langword="true"/> when it does.</returns>
    /// <remarks>A method and not a property: the characterization of the lowered trees renders the properties of the nodes, and this is no part of what a step means before XPath 4.0.</remarks>
    internal bool HasImplicitXml() => _implicitXml;

    /// <summary>Gets the kind of the test.</summary>
    public XPathNodeTestKind Kind => _kind;

    /// <summary>Gets how the test came about: a name test or wildcard of a step (which selects JNodes by key), an unprefixed one of them (which selects the string key whatever the default element namespace is), or a kind test such as <c>element()</c> (which selects no JNode) (XPath 4.0, "Selectors for JNodes").</summary>
    /// <returns>The form.</returns>
    public XPathNameForm NameForm() => _nameForm;

    /// <summary>Returns the parts of the test, for a holder that keeps them in fields of its own and rebuilds the test with <see cref="FromParts"/>.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="local">The local name, or the target of a processing instruction test; <see langword="null"/> for any.</param>
    /// <param name="namespaceUri">The namespace URI, <see langword="null"/> for any.</param>
    /// <param name="requireDocumentElement">Whether a document test names the element of the document.</param>
    /// <param name="nameForm">How a name test came about.</param>
    internal void Deconstruct(
        out XPathNodeTestKind kind,
        out string? local,
        out string? namespaceUri,
        out bool requireDocumentElement,
        out XPathNameForm nameForm
    )
    {
        nameForm = _nameForm;
        kind = _kind;
        local = _local;
        namespaceUri = _namespaceUri;
        requireDocumentElement = _requireDocumentElement;
    }

    /// <summary>Creates a test from the parts that <see cref="Deconstruct"/> returns.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="local">The local name.</param>
    /// <param name="namespaceUri">The namespace URI.</param>
    /// <param name="requireDocumentElement">Whether a document test names the element of the document.</param>
    /// <param name="nameForm">How a name test came about.</param>
    /// <returns>The test.</returns>
    internal static XPathNodeTest FromParts(
        XPathNodeTestKind kind,
        string? local,
        string? namespaceUri,
        bool requireDocumentElement,
        XPathNameForm nameForm = XPathNameForm.None
    ) => new(kind, local, namespaceUri, requireDocumentElement, nameForm);

    /// <summary>Gets <c>node()</c>.</summary>
    public static XPathNodeTest AnyNode => new(XPathNodeTestKind.AnyNode, null, null, false);

    /// <summary>Gets <c>text()</c>.</summary>
    public static XPathNodeTest Text => new(XPathNodeTestKind.Text, null, null, false);

    /// <summary>Gets <c>comment()</c>.</summary>
    public static XPathNodeTest Comment => new(XPathNodeTestKind.Comment, null, null, false);

    /// <summary>Gets <c>document-node()</c>.</summary>
    public static XPathNodeTest Document => new(XPathNodeTestKind.Document, null, null, false);

    /// <summary>Creates <c>processing-instruction()</c> or <c>processing-instruction(target)</c>.</summary>
    /// <param name="target">The target, <see langword="null"/> for any.</param>
    /// <returns>The test.</returns>
    public static XPathNodeTest ProcessingInstruction(string? target) =>
        new(XPathNodeTestKind.ProcessingInstruction, target, null, false);

    /// <summary>Creates an element test: <c>element()</c>, <c>element(name)</c>, or a name test on an element axis.</summary>
    /// <param name="local">The local name, <see langword="null"/> for any.</param>
    /// <param name="namespaceUri">The namespace URI, <see langword="null"/> for any.</param>
    /// <returns>The test.</returns>
    public static XPathNodeTest Element(string? local, string? namespaceUri) =>
        new(XPathNodeTestKind.Element, local, namespaceUri, false);

    /// <summary>Creates an attribute test: <c>attribute()</c>, <c>attribute(name)</c>, or a name test on the attribute axis.</summary>
    /// <param name="local">The local name, <see langword="null"/> for any.</param>
    /// <param name="namespaceUri">The namespace URI, <see langword="null"/> for any.</param>
    /// <returns>The test.</returns>
    public static XPathNodeTest Attribute(string? local, string? namespaceUri) =>
        new(XPathNodeTestKind.Attribute, local, namespaceUri, false);

    /// <summary>Creates a name test on the namespace axis, which matches the prefix of a namespace node.</summary>
    /// <param name="local">The prefix, <see langword="null"/> for any.</param>
    /// <param name="namespaceUri">The namespace URI that the name test resolves to, <see langword="null"/> for any; a namespace node has none.</param>
    /// <returns>The test.</returns>
    public static XPathNodeTest Namespace(string? local, string? namespaceUri) =>
        new(XPathNodeTestKind.Namespace, local, namespaceUri, false);

    /// <summary>Creates <c>document-node(element(name))</c>.</summary>
    /// <param name="local">The local name of the element, <see langword="null"/> for any.</param>
    /// <param name="namespaceUri">The namespace URI of the element, <see langword="null"/> for any.</param>
    /// <returns>The test.</returns>
    public static XPathNodeTest DocumentWithElement(string? local, string? namespaceUri) =>
        new(XPathNodeTestKind.Document, local, namespaceUri, true);

    /// <summary>Resolves a node test of the syntax tree against the static context.</summary>
    /// <param name="test">The syntax node.</param>
    /// <param name="axis">The axis of the step, which decides the principal node kind of a name test.</param>
    /// <param name="context">The static context that resolves prefixes and supplies the default element namespace.</param>
    /// <param name="result">The resolved test.</param>
    /// <returns><see langword="false"/> for a test this package does not handle yet (see the remarks of the type).</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081); the error carries the location of <paramref name="test"/>.</exception>
    public static bool TryFromSyntax(NodeTest test, Axis axis, XPathStaticContext context, out XPathNodeTest result)
    {
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(context);

        switch (test)
        {
            case NameTest name:
                result = FromNameTest(name, axis, context);
                return true;
            case AnyKindTest or AnyXNodeTest:
                result = AnyNode;
                return true;
            case TextTest:
                result = Text;
                return true;
            case CommentTest:
                result = Comment;
                return true;
            case NamespaceNodeTest:
                result = Namespace(null, null);
                return true;
            case ProcessingInstructionTest pi:
                result = ProcessingInstruction(pi.Target);
                return true;
            case ElementTest { TypeName: null, NameUnion: null } element:
                result = FromName(element.Name, context, isAttribute: false, test.Location);
                return true;
            case AttributeTest { TypeName: null, NameUnion: null } attribute:
                result = FromName(attribute.Name, context, isAttribute: true, test.Location);
                return true;
            case DocumentTest { Element: null }:
                result = Document;
                return true;
            case DocumentTest { Element: ElementTest { TypeName: null, NameUnion: null } documentElement }:
                var inner = FromName(documentElement.Name, context, isAttribute: false, test.Location);
                result = DocumentWithElement(inner._local, inner._namespaceUri);
                return true;
            default:
                result = default;
                return false;
        }
    }

    /// <summary>Binds the test to a name table, resolving the names to integer handles once.</summary>
    /// <param name="names">The name table of the tree to search; a name the table does not contain cannot match any node of it.</param>
    /// <returns>The matcher.</returns>
    public XPathNodeMatcher Bind(XmlNameTable names) =>
        Bind(_kind, _local, _namespaceUri, _requireDocumentElement, names, _implicitXml);

    /// <summary>Binds a test given as its parts, see <see cref="Deconstruct"/>; the same as <see cref="Bind(XmlNameTable)"/> without the struct.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="local">The local name, or the target of a processing instruction test; <see langword="null"/> for any.</param>
    /// <param name="namespaceUri">The namespace URI, <see langword="null"/> for any.</param>
    /// <param name="requireDocumentElement">Whether a document test names the element of the document.</param>
    /// <param name="names">The name table of the tree to search.</param>
    /// <param name="implicitXml">Whether the namespace axis delivers the implicit <c>xml</c> namespace node.</param>
    /// <returns>The matcher.</returns>
    internal static XPathNodeMatcher Bind(
        XPathNodeTestKind kind,
        string? local,
        string? namespaceUri,
        bool requireDocumentElement,
        XmlNameTable names,
        bool implicitXml = false
    )
    {
        ArgumentNullException.ThrowIfNull(names);

        var localSymbol = default(XmlSymbol);
        var namespaceSymbol = default(XmlSymbol);
        var missing =
            (local is not null && !TryGet(names, local, out localSymbol))
            || (namespaceUri is not null && !TryGet(names, namespaceUri, out namespaceSymbol));

        return new XPathNodeMatcher(
            kind,
            localSymbol,
            namespaceSymbol,
            local is null,
            namespaceUri is null,
            requireDocumentElement,
            missing,
            implicitXml,
            string.Equals(local, "xml", StringComparison.Ordinal)
        );
    }

    /// <summary>Binds the test to a name table, trying the symbols of earlier binds first.</summary>
    /// <param name="names">The name table of the tree to search.</param>
    /// <param name="localHint">The symbol the local name had in an earlier table; only a guess, updated on a miss.</param>
    /// <param name="namespaceHint">The symbol the namespace URI had in an earlier table; only a guess, updated on a miss.</param>
    /// <returns>The matcher.</returns>
    public XPathNodeMatcher Bind(XmlNameTable names, ref int localHint, ref int namespaceHint)
    {
        ArgumentNullException.ThrowIfNull(names);

        var local = default(XmlSymbol);
        var namespaceUri = default(XmlSymbol);
        var missing =
            (_local is not null && !TryGet(names, _local, ref localHint, out local))
            || (_namespaceUri is not null && !TryGet(names, _namespaceUri, ref namespaceHint, out namespaceUri));

        return new XPathNodeMatcher(
            _kind,
            local,
            namespaceUri,
            _local is null,
            _namespaceUri is null,
            _requireDocumentElement,
            missing,
            _implicitXml,
            string.Equals(_local, "xml", StringComparison.Ordinal)
        );
    }

    // The hint is validated against the table's own string, so a table with another layout can only cause a miss, never a wrong symbol.
    private static bool TryGet(XmlNameTable names, string text, ref int hint, out XmlSymbol symbol)
    {
        if (text.Length == 0)
        {
            symbol = default;
            return true;
        }

        var guess = hint;
        if (
            guess > 0
            && names.TryGetString(new XmlSymbol(guess), out var known)
            && string.Equals(known, text, StringComparison.Ordinal)
        )
        {
            symbol = new XmlSymbol(guess);
            return true;
        }

        if (names.TryGet(text.AsSpan(), out symbol))
        {
            hint = symbol.Value;
            return true;
        }

        return false;
    }

    private static bool TryGet(XmlNameTable names, string text, out XmlSymbol symbol)
    {
        if (text.Length == 0)
        {
            symbol = default;
            return true;
        }

        return names.TryGet(text.AsSpan(), out symbol);
    }

    /// <summary>Resolves one name test of a name test union in <c>element()</c> or <c>attribute()</c> (XPath 4.0).</summary>
    /// <param name="name">The name test, possibly a wildcard.</param>
    /// <param name="isAttribute"><see langword="true"/> for <c>attribute()</c>, <see langword="false"/> for <c>element()</c>.</param>
    /// <param name="context">The static context that resolves prefixes and supplies the default element namespace.</param>
    /// <returns>The test.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081).</exception>
    public static XPathNodeTest FromUnionName(NameTest name, bool isAttribute, XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(context);

        return FromNameTest(name, isAttribute ? Axis.Attribute : Axis.Child, context);
    }

    private static XPathNodeTest FromNameTest(NameTest name, Axis axis, XPathStaticContext context)
    {
        var isAttribute = axis == Axis.Attribute;
        var isNamespace = axis == Axis.Namespace;
        var (local, namespaceUri) = name.Kind switch
        {
            NameTestKind.AnyName => ((string?)null, (string?)null),
            NameTestKind.AnyNamespace => (name.LocalName, null),
            NameTestKind.AnyLocalName => (
                null,
                CheckBraced(name.NamespaceUri, name.Location)
                    ?? Resolve(name.Prefix, context, useDefaultElementNamespace: false, name.Location)
            ),
            _ when IsAnyNamespaceName(name.Prefix, name.NamespaceUri, context, !isAttribute && !isNamespace) => (
                name.LocalName,
                null
            ),
            _ => (
                name.LocalName,
                CheckBraced(name.NamespaceUri, name.Location)
                    ?? Resolve(
                        name.Prefix,
                        context,
                        useDefaultElementNamespace: !isAttribute && !isNamespace,
                        name.Location
                    )
            ),
        };
        return isNamespace ? Namespace(local, namespaceUri)
            : isAttribute ? Attribute(local, namespaceUri)
            : new XPathNodeTest(
                XPathNodeTestKind.Element,
                local,
                namespaceUri,
                false,
                name.Kind == NameTestKind.QualifiedName && name.Prefix is null && name.NamespaceUri is null
                    ? XPathNameForm.Unprefixed
                    : XPathNameForm.Name
            );
    }

    // element(*), element(), attribute(*) and attribute() carry no name.
    private static XPathNodeTest FromName(
        QualifiedName? name,
        XPathStaticContext context,
        bool isAttribute,
        SourceSpan location
    )
    {
        var local = name?.LocalName;
        var namespaceUri =
            name is null || IsAnyNamespaceName(name.Prefix, name.NamespaceUri, context, !isAttribute)
                ? null
                : name.NamespaceUri ?? Resolve(name.Prefix, context, !isAttribute, location);
        return isAttribute ? Attribute(local, namespaceUri) : Element(local, namespaceUri);
    }

    // xpath-default-namespace="##any": an unprefixed element name matches the local name in every namespace.
    private static bool IsAnyNamespaceName(
        string? prefix,
        string? namespaceUri,
        XPathStaticContext context,
        bool isElementName
    ) => isElementName && prefix is null && namespaceUri is null && context.AnyElementNamespace;

    // The reserved xmlns namespace is not allowed in a URIQualifiedName (XQST0070).
    private static string? CheckBraced(string? namespaceUri, SourceSpan location) =>
        string.Equals(namespaceUri, "http://www.w3.org/2000/xmlns/", StringComparison.Ordinal)
            ? throw XPathErrors.Exception(XPathErrorCodes.XQST0070, location.Offset, location.Length)
            : namespaceUri;

    private static string Resolve(
        string? prefix,
        XPathStaticContext context,
        bool useDefaultElementNamespace,
        SourceSpan location
    )
    {
        if (prefix is null)
        {
            return useDefaultElementNamespace ? context.DefaultElementNamespace ?? string.Empty : string.Empty;
        }

        return context.TryResolveNamespace(prefix, out var namespaceUri)
            ? namespaceUri ?? string.Empty
            : throw XPathErrors.Exception(XPathErrorCodes.XPST0081, location.Offset, location.Length);
    }
}
