namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The parsing function of a compiled grammar.</summary>
internal sealed class IxmlParserFunction(IxmlProgram program, bool failOnError) : IxmlParsing(failOnError)
{
    /// <inheritdoc />
    protected override string Parse(string text, XPathEvaluationContext context)
    {
        var input = CodePoints.Decode(text);
        foreach (var point in input)
        {
            if (point is >= 0xD800 and <= 0xDFFF)
            {
                throw new IxmlOutputException("The input holds an unpaired surrogate");
            }
        }

        var chart = new IxmlEarley(program, input, context);
        var root = chart.Recognize();
        if (root < 0)
        {
            throw new IxmlParseFailure(
                chart.FailurePosition,
                chart.FailurePosition < input.Length
                    ? "The input does not conform to the grammar at position "
                        + chart.FailurePosition.ToString(CultureInfo.InvariantCulture)
                    : "The input ends before the grammar is complete"
            );
        }

        return IxmlResultBuilder.Build(program, chart, input, root, context);
    }
}
