namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Math;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The node-set functions of the EXSLT Math module (<c>http://exslt.org/math</c>): <c>highest</c> and <c>lowest</c> return the nodes
/// whose string value, converted as by <c>number</c>, equals the maximum (minimum) of the set, in the order of the argument.
/// </summary>
/// <remarks>
/// Limitation: as the module says, a node whose value is not a number makes the result empty, because NaN is not equal to NaN.
/// </remarks>
internal sealed class ExsltMathNodeFunction : XPathFunction
{
    private readonly bool _highest;

    private ExsltMathNodeFunction(string name, bool highest)
        : base(ExsltMath.Name(name), 1, 1, [new XPathParameterType(XPathItemType.Node, Occurrence.ZeroOrMore)]) =>
        _highest = highest;

    internal static ExsltMathNodeFunction[] Create() => [new("highest", highest: true), new("lowest", highest: false)];

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var nodes = invocation.Arguments[0];
        var values = new double[nodes.Count];
        var extreme = _highest ? double.NegativeInfinity : double.PositiveInfinity;
        for (var i = 0; i < values.Length; i++)
        {
            _ = nodes[i].TryGetNode(out var node);
            var value = ExsltMathFunction.ParseNumber(node.Node.StringValue);
            if (double.IsNaN(value))
            {
                return XPathEvaluationStatus.Ok;
            }

            values[i] = value;
            extreme = _highest ? System.Math.Max(extreme, value) : System.Math.Min(extreme, value);
        }

        var result = new List<XdmItem>();
        for (var i = 0; i < values.Length; i++)
        {
            if (values[i] == extreme)
            {
                result.Add(nodes[i]);
            }
        }

        invocation.Result = XdmSequence.FromOwnedArray(result.ToArray());
        return XPathEvaluationStatus.Ok;
    }
}
