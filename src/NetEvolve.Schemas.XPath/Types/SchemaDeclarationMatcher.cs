namespace NetEvolve.Schemas.XPath.Types;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The match of <c>schema-element(N)</c> and <c>schema-attribute(N)</c> (XPath 2.0, 2.5.4.3 and 2.5.4.5): the name is the declared name, or for
/// an element a member of its substitution group, and the annotated type is the declared type or derived from it.
/// </summary>
/// <remarks>
/// Limitations: a declared type that is neither built-in nor an atomic type of the provider (a complex type) is not compared; blocks of
/// type derivation are not evaluated, only <c>block="substitution"</c> of the head; a member is found by walking its chain of
/// substitution group heads through the provider, so the cost of a match grows with the depth of the chain (capped).
/// </remarks>
internal sealed class SchemaDeclarationMatcher
{
    private const int MaxChainLength = 128;

    private readonly IXPathSchemaProvider _provider;
    private readonly XPathQName _name;
    private readonly bool _isElement;
    private readonly bool _nillable;
    private readonly bool _blocksSubstitution;
    private readonly XdmTypeId _type;
    private readonly IXdmElementDeclaration? _complex;
    private readonly bool _assessedOnly;

    private SchemaDeclarationMatcher(
        IXPathSchemaProvider provider,
        XPathQName name,
        bool isElement,
        bool nillable,
        bool blocksSubstitution,
        XdmTypeId type,
        IXdmElementDeclaration? compiled = null
    )
    {
        _complex = compiled is { HasComplexType: true } ? compiled : null;
        _assessedOnly = compiled is { HasSimpleType: true };
        _provider = provider;
        _name = name;
        _isElement = isElement;
        _nillable = nillable;
        _blocksSubstitution = blocksSubstitution;
        _type = type;
    }

    /// <summary>Binds an element declaration.</summary>
    /// <param name="provider">The provider.</param>
    /// <param name="name">The expanded name of the element.</param>
    /// <param name="matcher">The matcher.</param>
    /// <returns><see langword="true"/> when the provider declares the element.</returns>
    public static bool TryBindElement(
        IXPathSchemaProvider provider,
        in XPathQName name,
        out SchemaDeclarationMatcher? matcher
    )
    {
        ArgumentNullException.ThrowIfNull(provider);

        if (!provider.TryGetElementDeclaration(name, out var declaration) || declaration is null)
        {
            matcher = null;
            return false;
        }

        matcher = new(
            provider,
            name,
            isElement: true,
            declaration.IsNillable,
            declaration.BlocksSubstitution,
            declaration is IXdmElementDeclaration { SimpleHandle: var handle } && handle != default
                ? handle
                : ResolveType(provider, declaration.TypeName),
            declaration as IXdmElementDeclaration
        );
        return true;
    }

    /// <summary>Binds an attribute declaration.</summary>
    /// <param name="provider">The provider.</param>
    /// <param name="name">The expanded name of the attribute.</param>
    /// <param name="matcher">The matcher.</param>
    /// <returns><see langword="true"/> when the provider declares the attribute.</returns>
    public static bool TryBindAttribute(
        IXPathSchemaProvider provider,
        in XPathQName name,
        out SchemaDeclarationMatcher? matcher
    )
    {
        ArgumentNullException.ThrowIfNull(provider);

        if (!provider.TryGetAttributeDeclaration(name, out var declaration) || declaration is null)
        {
            matcher = null;
            return false;
        }

        matcher = new(
            provider,
            name,
            isElement: false,
            nillable: false,
            blocksSubstitution: false,
            ResolveType(provider, declaration.TypeName)
        );
        return true;
    }

    /// <summary>Determines whether a node matches.</summary>
    /// <param name="node">The node.</param>
    /// <param name="annotations">The slot that supplies the type annotation of a node.</param>
    /// <returns><see langword="true"/> when the node matches.</returns>
    public bool Matches(in XPathNode node, IXdmTypeAnnotationSource annotations)
    {
        ArgumentNullException.ThrowIfNull(annotations);

        if (node.Kind != (_isElement ? XdmNodeKind.Element : XdmNodeKind.Attribute) || !NameMatches(node))
        {
            return false;
        }

        if (_type.Value != 0 && !XdmTypes.IsDerivedFrom(annotations.GetTypeAnnotation(node), _type))
        {
            return false;
        }

        // A list or union declared type has no handle to compare with: at least the node must have been validated.
        // Any validated type passes for such a declaration, because its type has no handle to compare with.
        if (_assessedOnly && _type.Value == 0 && annotations.GetTypeAnnotation(node) == XdmTypeId.Untyped)
        {
            return false;
        }

        if (
            _complex is not null
            && !(
                annotations is IXdmNodeTypeSource source
                && source.TryGetComplexType(in node, out var nodeType)
                && _complex.AcceptsType(nodeType!)
            )
        )
        {
            return false;
        }

        return !_isElement || _nillable || !annotations.IsNilled(node);
    }

    private bool NameMatches(in XPathNode node)
    {
        var names = node.Tree!.Names;
        var name = node.Node.Name;
        var actual = new XPathQName(Text(names, name.NamespaceUri), Text(names, name.Local));
        if (actual == _name)
        {
            return true;
        }

        return _isElement && !_blocksSubstitution && IsSubstitutionMember(actual);
    }

    private bool IsSubstitutionMember(XPathQName actual)
    {
        var current = actual;
        for (var i = 0; i < MaxChainLength; i++)
        {
            if (
                !_provider.TryGetElementDeclaration(current, out var declaration)
                || declaration?.SubstitutionGroupHead is not { } head
            )
            {
                return false;
            }

            if (head == _name)
            {
                return true;
            }

            current = head;
        }

        return false;
    }

    private static string Text(XmlNameTable names, XmlSymbol symbol) =>
        names.TryGetString(symbol, out var text) ? text ?? string.Empty : string.Empty;

    // A built-in type, or an atomic type of the provider; anything else is not compared (default handle).
    private static XdmTypeId ResolveType(IXPathSchemaProvider provider, in XPathQName name) =>
        XdmTypes.TryGet(name.NamespaceName, name.LocalName, out var builtIn) ? builtIn
        : XdmUserTypes.TryResolve(provider, name, out var user, out _) ? user
        : default;
}
