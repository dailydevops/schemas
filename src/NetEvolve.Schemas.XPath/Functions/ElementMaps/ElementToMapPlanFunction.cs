namespace NetEvolve.Schemas.XPath.Functions.ElementMaps;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:element-to-map-plan($input as (document-node() | element())*)</c> (Functions and Operators 4.0): the conversion plan for the
/// element and attribute names of the trees rooted at the input nodes.
/// </summary>
internal sealed class ElementToMapPlanFunction : Delta4Function
{
    private static readonly LabeledRecordType ElementRecord = BuiltInRecordTypes.Get("element-conversion-plan-record");
    private static readonly LabeledRecordType AttributeRecord = BuiltInRecordTypes.Get(
        "attribute-conversion-plan-record"
    );

    /// <summary>Initializes a new instance of the <see cref="ElementToMapPlanFunction"/> class.</summary>
    public ElementToMapPlanFunction()
        : base("element-to-map-plan", 1, 1, [new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrMore)]) { }

    /// <inheritdoc />
    /// <exception cref="XPathException">An input item is no document or element node (XPTY0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var elements = new Dictionary<string, ElementShape>(StringComparer.Ordinal);
        var attributes = new Dictionary<string, TypeInference>(StringComparer.Ordinal);
        var pending = new Stack<XPathNode>();
        var input = invocation.Arguments[0];
        for (var i = 0; i < input.Count; i++)
        {
            pending.Push(
                input[i].TryGetNode(out var node) && node.Kind is XdmNodeKind.Document or XdmNodeKind.Element
                    ? node
                    : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004)
            );
        }

        while (pending.Count > 0)
        {
            var node = pending.Pop();
            if (node.Kind == XdmNodeKind.Element)
            {
                Analyze(in node, elements, attributes);
            }

            for (var child = node.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
            {
                if (child.Kind == XdmNodeKind.Element)
                {
                    pending.Push(child);
                }
            }
        }

        var plan = XdmMap.Empty;
        foreach (var entry in elements)
        {
            var shape = entry.Value;
            var layout = shape.Layout;
            var record = XdmMap
                .Empty.Put(XdmItem.FromString("layout"), Text(LayoutName(layout)))
                .Put(
                    XdmItem.FromString("child"),
                    layout is ElementLayout.List or ElementLayout.ListPlus ? Text(shape.Child!) : XdmSequence.Empty
                )
                .Put(
                    XdmItem.FromString("type"),
                    layout is ElementLayout.Simple or ElementLayout.SimplePlus
                        ? Text(TypeName(shape.Type))
                        : XdmSequence.Empty
                )
                .WithLabel(ElementRecord);
            plan = plan.Put(XdmItem.FromString(entry.Key), record.ToSequence());
        }

        foreach (var attribute in attributes)
        {
            var record = XdmMap
                .Empty.Put(XdmItem.FromString("type"), Text(TypeName(attribute.Value.Result)))
                .WithLabel(AttributeRecord);
            plan = plan.Put(XdmItem.FromString("@" + attribute.Key), record.ToSequence());
        }

        invocation.Result = plan.ToSequence();
        return XPathEvaluationStatus.Ok;
    }

    private static void Analyze(
        in XPathNode element,
        Dictionary<string, ElementShape> elements,
        Dictionary<string, TypeInference> attributes
    )
    {
        var name = ElementNames.PlanName(in element);
        if (!elements.TryGetValue(name, out var shape))
        {
            elements.Add(name, shape = new ElementShape());
        }

        shape.Add(in element);
        for (var a = element.FirstAttribute(); !a.IsEmpty(); a = a.NextAttribute())
        {
            if (ElementNames.Namespace(in a) != ElementNames.XsiNamespace)
            {
                var key = ElementNames.PlanName(in a);
                _ = attributes.TryGetValue(key, out var type);
                type.Add(a.StringValue());
                attributes[key] = type;
            }
        }
    }

    private static XdmSequence Text(string value) => XdmSequence.Create(XdmItem.FromString(value));

    private static string TypeName(ScalarType type) =>
        type switch
        {
            ScalarType.Integer => "integer",
            ScalarType.Decimal => "decimal",
            ScalarType.Double => "double",
            ScalarType.Boolean => "boolean",
            _ => "string",
        };

    private static string LayoutName(ElementLayout layout) =>
        layout switch
        {
            ElementLayout.Empty => "empty",
            ElementLayout.EmptyPlus => "empty-plus",
            ElementLayout.Simple => "simple",
            ElementLayout.SimplePlus => "simple-plus",
            ElementLayout.List => "list",
            ElementLayout.ListPlus => "list-plus",
            ElementLayout.Record => "record",
            ElementLayout.Sequence => "sequence",
            _ => "mixed",
        };
}
