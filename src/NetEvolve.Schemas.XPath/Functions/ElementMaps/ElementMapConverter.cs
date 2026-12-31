namespace NetEvolve.Schemas.XPath.Functions.ElementMaps;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Functions.QNames;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Converts an element tree to the maps and arrays of <c>fn:element-to-map</c>.</summary>
/// <remarks>
/// <para>
/// Schema-validated input (Functions and Operators 4.0, "Schema-based conversion"): an element that the plan does not name gets the
/// layout that its type determines, the values of annotated nodes are their typed values (a list type gives an array), and a nilled
/// element gets the mapping of its layout for nilled elements. The facts of the types come from a typed document that implements the
/// internal <see cref="IXdmNodeContentSource"/>; the typed document of the <c>NetEvolve.Schemas.Xsd</c> package does.
/// </para>
/// <para>
/// Limitations: a typed document that supplies annotations but no content source gives typed values and the nilled mapping, and the
/// layout of its elements follows the rules for untyped input. A type is zero-length when a <c>length</c> or <c>maxLength</c> facet
/// of 0 says so; the cases of an enumeration or a pattern that admit only the empty string are not recognized. A name that two
/// element declarations of a content model share is counted once and its occurrences are added for a sequence and an all group, and
/// the largest is taken for a choice. Substitution groups are not expanded.
/// </para>
/// </remarks>
internal sealed class ElementMapConverter(
    ElementMapOptions options,
    XPathLimits limits,
    IXdmTypeAnnotationSource annotations,
    IXdmNodeContentSource? content
)
{
    private static readonly XdmTypeId AnyType = XdmTypes.Get("anyType");

    /// <summary>Converts an element to its key and value; <see langword="false"/> when the plan skips it.</summary>
    /// <param name="element">The element.</param>
    /// <param name="parentUri">The namespace of the parent; <see langword="null"/> for the element passed to the function.</param>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    internal bool TryConvert(in XPathNode element, string? parentUri, out string key, out XdmSequence value)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();

        key = ElementNames.Key(in element, parentUri, options);
        value = default;
        var plan = Select(in element);
        if (plan.Layout == ElementLayout.DeepSkip)
        {
            return false;
        }

        value = annotations.IsNilled(in element) ? Nilled(in element, plan) : Content(in element, plan);
        return true;
    }

    private ElementPlan Select(in XPathNode element)
    {
        var fallback = options.Fallback;
        if (options.TryGetElement(ElementNames.PlanName(in element), out var plan))
        {
            if (plan.Layout is ElementLayout.DeepSkip || Fits(in element, plan))
            {
                return plan;
            }

            // The layout "error" fails on request; a fallback does not rescue it.
            if (plan.Layout == ElementLayout.Error)
            {
                throw Failure();
            }
        }
        else if (SchemaPlan(in element) is { } schema)
        {
            if (Fits(in element, schema))
            {
                return schema;
            }
        }
        else if (fallback is null)
        {
            var shape = new ElementShape();
            shape.Add(in element);
            return new ElementPlan(shape.Layout, shape.Child, null);
        }

        return fallback is not null && (fallback.Layout == ElementLayout.DeepSkip || Fits(in element, fallback))
            ? fallback
            : throw Failure();
    }

    // The layout that the type of an element determines.
    private ElementPlan? SchemaPlan(in XPathNode element)
    {
        if (content is null || !content.TryGetContent(in element, out var info) || info is null)
        {
            return null;
        }

        var type = Scalar(info.Type);
        switch (info.Kind)
        {
            case XdmContentKind.SimpleType:
                return info.ZeroLength ? new(ElementLayout.Empty, null, null) : new(ElementLayout.Simple, null, type);
            case XdmContentKind.Empty:
                return new(info.HasAttributes ? ElementLayout.EmptyPlus : ElementLayout.Empty, null, null);
            case XdmContentKind.SimpleContent:
                return info.ZeroLength
                    ? new(info.HasAttributes ? ElementLayout.EmptyPlus : ElementLayout.Empty, null, null)
                    : new(info.HasAttributes ? ElementLayout.SimplePlus : ElementLayout.Simple, null, type);
            case XdmContentKind.ElementOnly:
                if (info.NoWildcards && info.ChildNames == 1 && info.ChildRepeats && info.OnlyChild is not null)
                {
                    return new(info.HasAttributes ? ElementLayout.ListPlus : ElementLayout.List, info.OnlyChild, null);
                }

                return new(
                    info.NoWildcards && !info.ChildRepeats ? ElementLayout.Record : ElementLayout.Sequence,
                    null,
                    null
                );
            default:
                return new(ElementLayout.Mixed, null, null);
        }
    }

    private static ScalarType Scalar(XdmContentType type) =>
        type switch
        {
            XdmContentType.Boolean => ScalarType.Boolean,
            XdmContentType.Integer => ScalarType.Integer,
            XdmContentType.Decimal => ScalarType.Decimal,
            XdmContentType.Double => ScalarType.Double,
            _ => ScalarType.String,
        };

    private static bool Fits(in XPathNode element, ElementPlan plan)
    {
        if (plan.Layout is ElementLayout.Mixed or ElementLayout.Xml)
        {
            return true;
        }

        if (plan.Layout == ElementLayout.Error)
        {
            return false;
        }

        for (var child = element.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
        {
            var fits = child.Kind switch
            {
                XdmNodeKind.Element => plan.Layout switch
                {
                    ElementLayout.List or ElementLayout.ListPlus => ElementNames.PlanName(in child) == plan.Child,
                    ElementLayout.Record or ElementLayout.Sequence => true,
                    _ => false,
                },
                XdmNodeKind.Text => plan.Layout is ElementLayout.Simple or ElementLayout.SimplePlus
                    || ElementNames.IsWhitespace(child.StringValue()),
                _ => true,
            };
            if (!fits)
            {
                return false;
            }
        }

        return true;
    }

    private XdmSequence Content(in XPathNode element, ElementPlan plan)
    {
        switch (plan.Layout)
        {
            case ElementLayout.Empty:
                return One(XdmItem.FromString(string.Empty));
            case ElementLayout.EmptyPlus:
                return Build(Attributes(in element), []);
            case ElementLayout.Simple:
                return ElementAtom(in element, plan.Type);
            case ElementLayout.SimplePlus:
                return Build(Attributes(in element), [], ElementAtom(in element, plan.Type));
            case ElementLayout.List:
                return Array(Items(in element).Values);
            case ElementLayout.ListPlus:
                var (name, values) = Items(in element);
                name ??= ChildKey(plan.Child!, ElementNames.Namespace(in element));
                return Build(Attributes(in element), [(name, Array(values))]);
            case ElementLayout.Record:
                return Build(Attributes(in element), Children(in element));
            case ElementLayout.Sequence:
                return Nodes(in element, keepWhitespace: false);
            case ElementLayout.Mixed:
                return Nodes(in element, keepWhitespace: true);
            default:
                return One(
                    XdmItem.FromString(
                        SerializeFunction.SerializeItems(
                            One(XdmItem.FromNode(in element)),
                            SerializationParameters.Default,
                            limits
                        )
                    )
                );
        }
    }

    // The mapping of a nilled element (the mapping for nilled elements of each layout).
    private XdmSequence Nilled(in XPathNode element, ElementPlan plan)
    {
        var nil = One(XdmItem.FromQName(new XdmQName(new XsdQName(FunctionNamespace, "null"), null)));
        switch (plan.Layout)
        {
            case ElementLayout.Empty:
            case ElementLayout.Simple:
            case ElementLayout.List:
                return nil;
            case ElementLayout.EmptyPlus:
            case ElementLayout.SimplePlus:
            case ElementLayout.ListPlus:
            case ElementLayout.Record:
                return Build(Attributes(in element), [], nil);
            case ElementLayout.Sequence:
            case ElementLayout.Mixed:
                var members = new List<XdmSequence>();
                foreach (var (key, value) in Attributes(in element))
                {
                    members.Add(Entry(options.AttributeMarker + key, value));
                }

                members.Add(Entry(options.ContentKey, nil));
                return Array(members);
            default:
                return Content(in element, plan);
        }
    }

    // The key of the children of a list without children, from the name in the plan.
    private string ChildKey(string planName, string parentUri)
    {
        var close = planName.StartsWith("Q{", StringComparison.Ordinal) ? planName.AsSpan().IndexOf('}') : -1;
        var uri = close < 0 ? string.Empty : planName.Substring(2, close - 2);
        var local = planName.Substring(close + 1);
        if (options.EscapeNames)
        {
            local = ElementNames.Decode(local);
        }

        return options.NameFormat switch
        {
            NameFormat.EQName => ElementNames.Expanded(uri, local),
            NameFormat.Default when uri != parentUri => $"Q{{{uri}}}{local}",
            _ => local,
        };
    }

    private List<(string Key, XdmSequence Value)> Children(in XPathNode element)
    {
        var uri = ElementNames.Namespace(in element);
        var children = new List<(string, XdmSequence)>();
        for (var child = element.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
        {
            if (child.Kind == XdmNodeKind.Element && TryConvert(in child, uri, out var key, out var value))
            {
                children.Add((key, value));
            }
        }

        return children;
    }

    private (string? Name, List<XdmSequence> Values) Items(in XPathNode element)
    {
        var children = Children(in element);
        var values = new List<XdmSequence>(children.Count);
        foreach (var (_, value) in children)
        {
            values.Add(value);
        }

        return (children.Count == 0 ? null : children[0].Key, values);
    }

    // The attributes without those of the xsi namespace and those that the plan skips.
    private List<(string Key, XdmSequence Value)> Attributes(in XPathNode element)
    {
        var attributes = new List<(string, XdmSequence)>();
        for (var a = element.FirstAttribute(); !a.IsEmpty(); a = a.NextAttribute())
        {
            if (ElementNames.Namespace(in a) == ElementNames.XsiNamespace)
            {
                continue;
            }

            var planName = ElementNames.PlanName(in a);
            var type = options.AttributeType(planName);
            if (type != ScalarType.Skip)
            {
                attributes.Add((ElementNames.Key(in a, null, options), AttributeAtom(in a, planName, type)));
            }
        }

        return attributes;
    }

    // The map of a layout: the attributes, then the children, then the content; equal keys are combined into an array.
    private XdmSequence Build(
        List<(string Key, XdmSequence Value)> attributes,
        List<(string Key, XdmSequence Value)> children,
        XdmSequence? content = null
    )
    {
        var marker = options.AttributeMarker;
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (key, _) in children)
        {
            _ = names.Add(key);
        }

        foreach (var (key, _) in attributes)
        {
            if (names.Contains(marker + key))
            {
                marker = "@";
                break;
            }
        }

        var keys = new List<string>();
        var values = new Dictionary<string, List<XdmSequence>>(StringComparer.Ordinal);
        foreach (var (key, value) in attributes)
        {
            Add(marker + key, value);
        }

        foreach (var (key, value) in children)
        {
            Add(key, value);
        }

        var map = XdmMap.Empty;
        foreach (var key in keys)
        {
            var group = values[key];
            map = map.Put(XdmItem.FromString(key), group.Count == 1 ? group[0] : Array(group));
        }

        if (content is { } text)
        {
            var contentKey = options.ContentKey;
            while (values.ContainsKey(contentKey))
            {
                contentKey = "#" + contentKey;
            }

            map = map.Put(XdmItem.FromString(contentKey), text);
        }

        return map.ToSequence();

        void Add(string key, in XdmSequence value)
        {
            if (!values.TryGetValue(key, out var group))
            {
                values.Add(key, group = []);
                keys.Add(key);
            }

            group.Add(value);
        }
    }

    private XdmSequence Nodes(in XPathNode element, bool keepWhitespace)
    {
        var uri = ElementNames.Namespace(in element);
        var members = new List<XdmSequence>();
        foreach (var (key, value) in Attributes(in element))
        {
            members.Add(Entry(options.AttributeMarker + key, value));
        }

        for (var child = element.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
        {
            switch (child.Kind)
            {
                case XdmNodeKind.Element:
                    if (TryConvert(in child, uri, out var key, out var value))
                    {
                        members.Add(Entry(key, value));
                    }

                    break;
                case XdmNodeKind.Text:
                    var text = child.StringValue();
                    if (keepWhitespace || !ElementNames.IsWhitespace(text))
                    {
                        members.Add(One(XdmItem.FromUntypedAtomic(text)));
                    }

                    break;
                case XdmNodeKind.Comment:
                    members.Add(Entry("#comment", One(XdmItem.FromString(child.StringValue()))));
                    break;
                case XdmNodeKind.ProcessingInstruction:
                    var instruction = XdmMap
                        .Empty.Put(
                            XdmItem.FromString("#target"),
                            One(PrefixFromQNameFunction.NCNameItem(ElementNames.Local(in child)))
                        )
                        .Put(XdmItem.FromString("#data"), One(XdmItem.FromString(child.StringValue())));
                    members.Add(Entry("#processing-instruction", instruction.ToSequence()));
                    break;
            }
        }

        return Array(members);
    }

    private XdmSequence ElementAtom(in XPathNode element, ScalarType? planned) =>
        IsAnnotated(in element) ? Typed(in element, planned) : Atom(element.StringValue(), planned);

    // An attribute without an entry in the plan gets the type that the schema selects for it.
    private XdmSequence AttributeAtom(in XPathNode attribute, string planName, ScalarType? planned)
    {
        if (!IsAnnotated(in attribute))
        {
            return Atom(attribute.StringValue(), planned);
        }

        if (
            !options.HasAttribute(planName)
            && content is not null
            && content.TryGetContent(in attribute, out var info)
            && info is not null
        )
        {
            planned = Scalar(info.Type);
        }

        return Typed(in attribute, planned);
    }

    private bool IsAnnotated(in XPathNode node)
    {
        if (content is not null && content.TryGetContent(in node, out _))
        {
            return true;
        }

        var type = annotations.GetTypeAnnotation(in node);
        return type != XdmTypeId.Untyped && type != XdmTypeId.UntypedAtomic && type != AnyType;
    }

    // The typed value of an annotated node, as the draft prescribes for schema-validated input.
    private XdmSequence Typed(in XPathNode node, ScalarType? planned)
    {
        var text = node.StringValue();
        XdmSequence values;
        if (!annotations.HasTypedValue(in node))
        {
            // An element with element-only content has no typed value: its string value stands in for it.
            values = One(XdmItem.FromUntypedAtomic(text));
        }
        else if (!annotations.TryGetTypedValues(in node, out values))
        {
            return Atom(text, planned);
        }

        var list = values.Count > 1;
        if (!list && content is not null && content.TryGetContent(in node, out var info) && info is not null)
        {
            list = info.IsList;
        }

        if (list)
        {
            var members = new List<XdmSequence>(values.Count);
            for (var i = 0; i < values.Count; i++)
            {
                members.Add(One(values[i]));
            }

            return Array(members);
        }

        var value = values.Count == 0 ? XdmItem.FromUntypedAtomic(text) : values[0];
        if (planned is null or ScalarType.String || ElementNames.IsWhitespace(text))
        {
            return One(value);
        }

        XdmItem result;
        var status = planned switch
        {
            ScalarType.Boolean => PrimitiveConversions.ToBoolean(value, out result),
            ScalarType.Integer => PrimitiveConversions.ToInteger(value, out result),
            ScalarType.Decimal => PrimitiveConversions.ToDecimal(value, out result),
            _ => PrimitiveConversions.ToDouble(value, out result),
        };

        return status == CastStatus.Ok ? One(result)
            : options.Liberal ? One(value)
            : throw XPathErrors.Exception(XPathErrorCodes.FOJS0010);
    }

    // The value of an element or attribute in the type of the plan, or in the type that its string value suggests.
    private XdmSequence Atom(string text, ScalarType? planned)
    {
        var type = planned;
        if (type is null)
        {
            var inference = new TypeInference();
            inference.Add(text);
            type = inference.Result;
        }

        var source = XdmItem.FromUntypedAtomic(text);
        if (type == ScalarType.String || ElementNames.IsWhitespace(text))
        {
            return One(source);
        }

        XdmItem result;
        var status = type switch
        {
            ScalarType.Boolean => PrimitiveConversions.ToBoolean(source, out result),
            ScalarType.Integer => PrimitiveConversions.ToInteger(source, out result),
            ScalarType.Decimal => PrimitiveConversions.ToDecimal(source, out result),
            _ => PrimitiveConversions.ToDouble(source, out result),
        };

        // An inferred type that cannot hold the value (an integer beyond 64 bits) keeps the text.
        return status == CastStatus.Ok ? One(result)
            : planned is null || options.Liberal ? One(source)
            : throw XPathErrors.Exception(XPathErrorCodes.FOJS0010);
    }

    private static XdmSequence One(XdmItem item) => XdmSequence.Create(item);

    private static XdmSequence Entry(string key, in XdmSequence value) =>
        XdmMap.Empty.Put(XdmItem.FromString(key), value).ToSequence();

    private static XdmSequence Array(List<XdmSequence> members) =>
        One(XdmItem.FromFunction(XdmArray.Create([.. members])));

    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    private static XPathException Failure() => XPathErrors.Exception(XPathErrorCodes.FOJS0008);
}
