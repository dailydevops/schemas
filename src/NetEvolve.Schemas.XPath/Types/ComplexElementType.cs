namespace NetEvolve.Schemas.XPath.Types;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The type name of an element test that names a complex type of the schema provider: <c>element(*, T)</c> matches an element that was assessed against
/// <c>T</c> or a type derived from it (#3720).
/// </summary>
/// <remarks>
/// <para>
/// A complex type has no handle, so the match goes by the identity of the type definition: the complex type that the annotation source reports for the
/// node, and then its chain of base types. A provider without <see cref="IXdmSchemaTypeSource"/> defines no complex type for the query, so the name stays
/// unknown as before. An element that no validation assessed, or that an annotation source without <see cref="IXdmNodeTypeSource"/> describes, does not match.
/// Nothing is loaded and nothing is read: the lookup only consults the schema that the host already supplied.
/// </para>
/// </remarks>
internal sealed class ComplexElementType
{
    private const int MaxDerivationDepth = 128;

    private readonly IXdmSchemaTypeSource _source;
    private readonly object _identity;

    private ComplexElementType(IXdmSchemaTypeSource source, object identity)
    {
        _source = source;
        _identity = identity;
    }

    /// <summary>Binds the type name of an element test.</summary>
    /// <param name="name">The type name as written.</param>
    /// <param name="context">The static context.</param>
    /// <returns>The binding; <see langword="null"/> when the name is a built-in type, or the provider defines no complex type of that name.</returns>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081).</exception>
    internal static ComplexElementType? TryBind(QualifiedName name, XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(context);

        if (context.SchemaProvider is not IXdmSchemaTypeSource source)
        {
            return null;
        }

        var namespaceUri = ItemTypeMatcher.ExpandNamespace(name, context);
        if (XdmTypes.TryGet(namespaceUri, name.LocalName, out _))
        {
            return null;
        }

        return source.TryGetComplexType(new XPathQName(namespaceUri, name.LocalName), out var view) && view is not null
            ? new ComplexElementType(source, view.Identity)
            : null;
    }

    /// <summary>Determines whether the type of an element is the bound type or derived from it.</summary>
    /// <param name="node">The node.</param>
    /// <param name="annotations">The slot that supplies the annotations of a node.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    internal bool Matches(in XPathNode node, IXdmTypeAnnotationSource annotations)
    {
        if (
            node.Kind != XdmNodeKind.Element
            || annotations is not IXdmNodeTypeSource source
            || !source.TryGetComplexType(in node, out var view)
        )
        {
            return false;
        }

        var current = view;
        for (var i = 0; current is not null && i < MaxDerivationDepth; i++)
        {
            if (ReferenceEquals(current.Identity, _identity))
            {
                return true;
            }

            // A named base type is a reference by name, which the provider of the query resolves; the built-in types are not complex types of it.
            var baseType = current.BaseType;
            current = baseType.Complex
                ?? (baseType.Name != default && _source.TryGetComplexType(baseType.Name, out var named) ? named : null);
        }

        return false;
    }
}
