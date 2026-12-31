namespace NetEvolve.Schemas.Xsd.XPathSchema;

using System;
using System.Collections.Concurrent;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using NetEvolve.Schemas.Xsd.Validation.Core;
using NetEvolve.Schemas.Xsd.Validation.Tree;

/// <summary>The simple types of a compiled schema set as an <see cref="IXPathSchemaProvider"/>, and the set as the validator of loaded documents.</summary>
/// <remarks>
/// The set is immutable and read from many threads, so the provider is thread-safe and answers the same for the same name for as long as
/// it lives. It holds the set, the assessor, and the tree validator of one validator only, so one provider per validator is shared and collects with it. Limitations: only named
/// simple types are in scope for an expression, besides the element declarations of the set; the built-in types of the XML Schema namespace are resolved by the XPath engine and are not found here.
/// It also implements the internal <see cref="IXdmSchemaTypeSource"/>, so that <c>fn:schema-type</c> finds the named complex types, and it
/// gives a handle to the anonymous atomic types of the annotated nodes (<see cref="TryGetHandle"/>), which the type annotation functions describe.
/// </remarks>
internal sealed class XsdXPathSchemaProvider : IXPathSchemaProvider, IXPathTypedDocumentValidator, IXdmSchemaTypeSource
{
    private const string SchemaNamespace = "http://www.w3.org/2001/XMLSchema";
    private const int MaxDerivationDepth = 128;

    // The handles that were found, by definition; a type without a handle is not cached, so the cache is as large as the registry allows.
    private readonly ConcurrentDictionary<SimpleTypeDefinition, XdmTypeId> _handles = new(
        ReferenceIdentityComparer.Instance
    );

    private readonly XsdSchemaSet _set;
    private readonly ISimpleValueAssessor _assessor;
    private readonly XsdDocumentValidator _validator;

    internal XsdXPathSchemaProvider(XsdSchemaSet set, ISimpleValueAssessor assessor, TreeValidator tree)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(assessor);

        _set = set;
        _assessor = assessor;
        _validator = new XsdDocumentValidator(tree, set);
    }

    /// <inheritdoc />
    /// <remarks>The simple and complex types share one symbol space, and the built-in types of the XML Schema namespace are in it.</remarks>
    public bool HasType(string namespaceName, string localName)
    {
        ArgumentNullException.ThrowIfNull(namespaceName);
        ArgumentNullException.ThrowIfNull(localName);

        return _set.TryGet(XsdComponentKind.SimpleType, new XPathQName(namespaceName, localName), out _);
    }

    /// <inheritdoc />
    public XPathValidatedDocument? Validate(
        XmlDocumentTree document,
        XPathDocumentLoadOptions options,
        IResourceResolver? hintResolver,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        return _validator.Validate(document, options, hintResolver, cancellationToken);
    }

    /// <inheritdoc />
    public bool TryGetSimpleType(in XPathQName name, out IXPathSchemaType? type)
    {
        type = null;
        if (
            string.Equals(name.NamespaceName, SchemaNamespace, StringComparison.Ordinal)
            || !_set.TryGet(XsdComponentKind.SimpleType, name, out var component)
            || component is not SimpleTypeDefinition definition
        )
        {
            return false;
        }

        type = new XsdXPathSimpleType(definition, _assessor);
        return true;
    }

    /// <inheritdoc />
    public bool TryGetElementDeclaration(in XPathQName name, out IXPathElementDeclaration? declaration)
    {
        declaration =
            _set.TryGet(XsdComponentKind.ElementDeclaration, name, out var component)
            && component is ElementDeclaration element
                ? new XsdXPathElementDeclaration(element, this)
                : null;
        return declaration is not null;
    }

    /// <inheritdoc />
    /// <remarks>Limitation: attribute declarations are not exposed yet (#2306).</remarks>
    public bool TryGetAttributeDeclaration(in XPathQName name, out IXPathAttributeDeclaration? declaration)
    {
        declaration = null;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetComplexType(in XPathQName name, out IXdmComplexTypeView? view)
    {
        view = null;
        if (
            string.Equals(name.NamespaceName, SchemaNamespace, StringComparison.Ordinal)
            || !_set.TryGet(XsdComponentKind.ComplexType, name, out var component)
            || component is not ComplexTypeDefinition definition
        )
        {
            return false;
        }

        view = new XsdXPathComplexType(definition, this);
        return true;
    }

    /// <summary>Gets the handle of an atomic type: the named types of the provider and the anonymous types of a schema document get one, the built-in types are their own.</summary>
    /// <param name="type">The simple type definition.</param>
    /// <param name="id">The handle.</param>
    /// <returns><see langword="true"/> for an atomic type whose chain of base types ends in a built-in atomic type; <see langword="false"/> for a list or union type, which has no handle.</returns>
    internal bool TryGetHandle(SimpleTypeDefinition type, out XdmTypeId id)
    {
        ArgumentNullException.ThrowIfNull(type);

        if (_handles.TryGetValue(type, out id))
        {
            return true;
        }

        id = Resolve(type, 0);
        if (id == default)
        {
            return false;
        }

        _handles[type] = id;
        return true;
    }

    /// <summary>Refers to a type of the schema by name, by view, or by handle.</summary>
    /// <param name="type">The type, <see langword="null"/> for none.</param>
    /// <returns>The reference; absent for a type that has neither a name nor a handle, which is an anonymous list or union type.</returns>
    internal XdmTypeRef ReferenceTo(IXsdComponent? type) =>
        type switch
        {
            null => default,
            _ when type.Name != default => new XdmTypeRef(type.Name),
            ComplexTypeDefinition complex => new XdmTypeRef(new XsdXPathComplexType(complex, this)),
            SimpleTypeDefinition simple when TryGetHandle(simple, out var id) => new XdmTypeRef(id),
            _ => default,
        };

    private XdmTypeId Resolve(SimpleTypeDefinition type, int depth)
    {
        if (depth > MaxDerivationDepth || type.Variety != DatatypeVariety.Atomic)
        {
            return default;
        }

        var name = type.Name;
        if (string.Equals(name.NamespaceName, SchemaNamespace, StringComparison.Ordinal))
        {
            return XdmTypes.TryGet(name.NamespaceName, name.LocalName, out var builtIn) && XdmTypes.IsAtomic(builtIn)
                ? builtIn
                : default;
        }

        if (name != default)
        {
            return XdmUserTypes.TryResolve(this, in name, out var named, out _) ? named : default;
        }

        var parent = type.BaseType is { } baseType ? Resolve(baseType, depth + 1) : default;
        return
            parent != default
            && XdmUserTypes.TryRegisterAnonymous(
                this,
                type,
                parent,
                new XsdXPathSimpleType(type, _assessor),
                out var id
            )
            ? id
            : default;
    }
}
