namespace NetEvolve.Schemas.XPath.Functions.TypeAnnotations;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:type-of($value as item()*) as xs:string</c> (Functions and Operators 4.0): a sequence type that matches the value.</summary>
internal sealed class TypeOfFunction : XPathFunction
{
    public TypeOfFunction()
        : base(new XPathQName("http://www.w3.org/2005/xpath-functions", "type-of"), 1, 1, []) =>
        DeclareResult(1, 1, DeclaredResultTypes.Bind("xs:string"));

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var value = invocation.Arguments[0];
        var types = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < value.Count; i++)
        {
            var type = ItemType(value[i]);
            if (seen.Add(type))
            {
                types.Add(type);
            }
        }

        var result = types.Count switch
        {
            0 => "empty-sequence()",
            1 => types[0],
            _ => $"({string.Join("|", types)})",
        };
        invocation.Result = XdmSequence.Create(XdmItem.FromString(value.Count > 1 ? result + "+" : result));
        return XPathEvaluationStatus.Ok;
    }

    private static string ItemType(in XdmItem item)
    {
        if (item.TryGetNode(out var node))
        {
            return node.Kind switch
            {
                XdmNodeKind.Document => "document-node()",
                XdmNodeKind.Element => "element()",
                XdmNodeKind.Attribute => "attribute()",
                XdmNodeKind.Text => "text()",
                XdmNodeKind.Comment => "comment()",
                XdmNodeKind.ProcessingInstruction => "processing-instruction()",
                _ => "namespace-node()",
            };
        }

        if (item.IsJNode)
        {
            return "jnode()";
        }

        if (item.TryGetFunction(out var function))
        {
            return function switch
            {
                XdmArray => "array(*)",
                XdmMap { Label: { } label } => Uri(label.Name),
                XdmMap => "map(*)",
                _ => "fn(*)",
            };
        }

        // An anonymous type has no name to write, so the nearest named ancestor stands for it; it matches the value too.
        var typeId = XdmUserTypes.NearestNamed(item.TypeId);
        if (XdmUserTypes.TryGetName(typeId, out var name))
        {
            return Uri(name);
        }

        return $"xs:{XdmTypes.NameOf(typeId)}";
    }

    private static string Uri(XPathQName name) =>
        name.NamespaceName == XdmTypes.SchemaNamespace
            ? $"xs:{name.LocalName}"
            : $"Q{{{name.NamespaceName}}}{name.LocalName}";
}
