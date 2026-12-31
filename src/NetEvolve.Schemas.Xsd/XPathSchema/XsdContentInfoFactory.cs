namespace NetEvolve.Schemas.Xsd.XPathSchema;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Ordered;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Pattern;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.OpenContent;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;

/// <summary>
/// Describes the type that assessed a node, for the schema-determined layout of <c>fn:element-to-map</c> (Functions and Operators 4.0,
/// "Schema-based conversion"). The function applies the rules; this class reads the facts from the type definition.
/// </summary>
internal static class XsdContentInfoFactory
{
    private const string SchemaNamespace = "http://www.w3.org/2001/XMLSchema";

    /// <summary>Describes a type definition.</summary>
    /// <param name="type">The simple or complex type definition that assessed the node.</param>
    /// <returns>The description; <see langword="null"/> for <c>xs:anyType</c>, <c>xs:anySimpleType</c>, and a component that is no type.</returns>
    internal static XdmContentInfo? Of(IXsdComponent? type)
    {
        switch (type)
        {
            case ComplexTypeDefinition complex when !ReferenceEquals(complex, ComplexTypeDefinition.AnyType):
                return Of(complex);
            case XsdBuiltInType builtIn when IsBuiltIn(builtIn, "anyType"):
                return null;
            case SimpleTypeDefinition or XsdBuiltInType:
                return new XdmContentInfo
                {
                    Kind = XdmContentKind.SimpleType,
                    ZeroLength = ZeroLength(type),
                    IsList = IsList(type),
                    Type = TypeOf(type),
                };
            default:
                return null;
        }
    }

    private static XdmContentInfo Of(ComplexTypeDefinition complex)
    {
        var info = new XdmContentInfo
        {
            HasAttributes = complex.AttributeUses.Count > 0 || complex.AttributeWildcard is not null,
        };
        switch (complex.ContentKind)
        {
            case ComplexContentKind.Empty:
                info.Kind = XdmContentKind.Empty;
                break;
            case ComplexContentKind.Simple:
                info.Kind = XdmContentKind.SimpleContent;
                if (complex.SimpleContentType is { } simple)
                {
                    info.ZeroLength = ZeroLength(simple);
                    info.IsList = IsList(simple);
                    info.Type = TypeOf(simple);
                }

                break;
            case ComplexContentKind.ElementOnly:
                info.Kind = XdmContentKind.ElementOnly;
                Children(complex, info);
                break;
            default:
                info.Kind = XdmContentKind.Mixed;
                break;
        }

        return info;
    }

    private static bool IsBuiltIn(XsdBuiltInType type, string local) =>
        type.Name.NamespaceName == SchemaNamespace && type.Name.LocalName == local;

    private static bool IsList(IXsdComponent type) =>
        type switch
        {
            SimpleTypeDefinition simple => simple.Variety == DatatypeVariety.List,
            XsdBuiltInType builtIn => builtIn.Descriptor?.Variety == DatatypeVariety.List,
            _ => false,
        };

    // A length or maxLength facet of 0, an enumeration of zero-length values only, or a pattern of the empty string only.
    private static bool ZeroLength(IXsdComponent type)
    {
        if (type is not SimpleTypeDefinition { Variety: not DatatypeVariety.Union } simple)
        {
            return false;
        }

        var facets = simple.Facets;
        for (var i = 0; i < facets.Count; i++)
        {
            if (
                facets[i]
                is LengthFacet { Kind: FacetKind.Length or FacetKind.MaxLength, Value: 0 }
                    or BinaryLengthFacet { Kind: FacetKind.Length or FacetKind.MaxLength, Value: 0 }
                    or LexicalEnumerationFacet { AdmitsOnlyEmpty: true }
                    or ListLexicalEnumerationFacet { AdmitsOnlyEmpty: true }
            )
            {
                return true;
            }

            if (facets[i] is PatternFacet pattern && OnlyEmpty(pattern.Patterns))
            {
                return true;
            }
        }

        return false;
    }

    private static bool OnlyEmpty(IReadOnlyList<string> patterns)
    {
        for (var i = 0; i < patterns.Count; i++)
        {
            if (patterns[i].Length != 0)
            {
                return false;
            }
        }

        return patterns.Count > 0;
    }

    private static IXsdComponent? BaseOf(IXsdComponent type) =>
        type switch
        {
            SimpleTypeDefinition simple => simple.BaseType,
            XsdBuiltInType builtIn => builtIn.BaseType,
            _ => null,
        };

    // The first of boolean, integer, decimal, and float or double that the type is derived from, in this order.
    private static XdmContentType TypeOf(IXsdComponent type)
    {
        var integer = false;
        var number = false;
        var floating = false;
        for (var step = type; step is not null; step = BaseOf(step))
        {
            if (step.Name.NamespaceName != SchemaNamespace)
            {
                continue;
            }

            switch (step.Name.LocalName)
            {
                case "boolean":
                    return XdmContentType.Boolean;
                case "integer":
                    integer = true;
                    break;
                case "decimal":
                    number = true;
                    break;
                case "float":
                case "double":
                    floating = true;
                    break;
            }
        }

        return integer ? XdmContentType.Integer
            : number ? XdmContentType.Decimal
            : floating ? XdmContentType.Double
            : XdmContentType.String;
    }

    // The maximum number of occurrences of each element name in the particle, expanded recursively.
    private static void Children(ComplexTypeDefinition complex, XdmContentInfo info)
    {
        var names = new Dictionary<string, double>(StringComparer.Ordinal);
        var wildcard = complex.OpenContent is { Mode: not OpenContentMode.None };
        if (complex.ContentParticle is { } particle)
        {
            foreach (var entry in Occurrences(particle, ref wildcard))
            {
                names[entry.Key] = entry.Value;
            }
        }

        info.NoWildcards = !wildcard;
        info.ChildNames = names.Count;
        foreach (var entry in names)
        {
            info.ChildRepeats |= entry.Value > 1;
            info.OnlyChild = names.Count == 1 ? entry.Key : null;
        }
    }

    private static Dictionary<string, double> Occurrences(Particle particle, ref bool wildcard)
    {
        var names = new Dictionary<string, double>(StringComparer.Ordinal);
        if (particle.MaxOccurs == 0)
        {
            return names;
        }

        switch (particle.Term is ModelGroupDefinition definition ? definition.ModelGroup : particle.Term)
        {
            case ElementDeclaration element:
                var uri = element.Name.NamespaceName;
                names[uri.Length == 0 ? element.Name.LocalName : $"Q{{{uri}}}{element.Name.LocalName}"] = 1;
                break;
            case ModelGroup group:
                var choice = group.Compositor == ModelGroupCompositor.Choice;
                foreach (var member in group.Particles)
                {
                    foreach (var entry in Occurrences(member, ref wildcard))
                    {
                        _ = names.TryGetValue(entry.Key, out var seen);
                        names[entry.Key] = choice ? Math.Max(seen, entry.Value) : seen + entry.Value;
                    }
                }

                break;
            case IWildcard:
                wildcard = true;
                break;
        }

        var max = particle.MaxOccurs == Particle.Unbounded ? double.PositiveInfinity : particle.MaxOccurs;
        var scaled = new Dictionary<string, double>(names.Count, StringComparer.Ordinal);
        foreach (var entry in names)
        {
            scaled[entry.Key] = entry.Value * max;
        }

        return scaled;
    }
}
