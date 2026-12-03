namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Common;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// One function of the EXSLT Common module (<c>http://exslt.org/common</c>): <c>node-set</c> and <c>object-type</c>.
/// </summary>
/// <remarks>
/// Limitations: the XPath 2.0 engine has no result tree fragments, so <c>exsl:node-set</c> returns its argument unchanged (a node
/// sequence stays the node sequence, an atomic value stays the atomic value). <c>exsl:object-type</c> answers <c>node-set</c> for the
/// empty sequence and for nodes only, 'string' (strings, untyped values, URIs), 'number', and 'boolean' for one such
/// item, and <c>external</c> for every other value. <c>exsl:document</c> is an instruction, not a function, and is not implemented.
/// </remarks>
internal sealed class ExsltCommonFunction : XPathFunction
{
    private static readonly XPathParameterType Any = new(XPathItemType.Item, Occurrence.ZeroOrMore);

    private readonly bool _objectType;

    private ExsltCommonFunction(string name, bool objectType)
        : base(ExsltCommon.Name(name), 1, 1, [Any]) => _objectType = objectType;

    internal static ExsltCommonFunction[] Create() =>
        [new("node-set", objectType: false), new("object-type", objectType: true)];

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        invocation.Result = _objectType ? XdmSequence.Create(XdmItem.FromString(ObjectType(argument))) : argument;
        return XPathEvaluationStatus.Ok;
    }

    private static string ObjectType(XdmSequence sequence)
    {
        var kind = sequence.IsEmpty ? XdmItemKind.Node : sequence[0].Kind;
        for (var i = 1; i < sequence.Count; i++)
        {
            if (sequence[i].Kind != XdmItemKind.Node || kind != XdmItemKind.Node)
            {
                return "external";
            }
        }

        return kind switch
        {
            XdmItemKind.Node => "node-set",
            XdmItemKind.Boolean => "boolean",
            XdmItemKind.XsInteger or XdmItemKind.XsDecimal or XdmItemKind.XsDouble or XdmItemKind.XsFloat => "number",
            XdmItemKind.XsString or XdmItemKind.UntypedAtomic or XdmItemKind.AnyUri => "string",
            _ => "external",
        };
    }
}
