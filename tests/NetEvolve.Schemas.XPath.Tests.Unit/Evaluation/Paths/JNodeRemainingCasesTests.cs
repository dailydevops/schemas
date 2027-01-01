namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// The JNode cases that remain after the data model (XPath 4.0; qt4cg/qtspecs commit f0c99407): a record test is not a step,
/// the descendant step over maps with QName keys, and fn:update over a JNode that holds an XNode.
/// </summary>
public class JNodeRemainingCasesTests
{
    private static string Run(string query, XPathVersion version = XPathVersion.V40)
    {
        if (!XPathParser.TryParse(query.AsSpan(), version, out var syntax, out var diagnostic))
        {
            return "parse:" + diagnostic.QName.LocalName;
        }

        var builder = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("xml", "http://www.w3.org/XML/1998/namespace");
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                query,
                builder.Build(),
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out var compiled,
                out diagnostic
            )
        )
        {
            return "compile:" + diagnostic.QName.LocalName;
        }

        using var context = new XPathEvaluationContext();
        try
        {
            return Delta3Harness.Show(compiled!.Evaluate(context));
        }
        catch (XPathException exception)
        {
            return "error:" + exception.Diagnostic.QName.LocalName;
        }
    }

    [Test]
    // JAxes-902: a record test is a type, not a step.
    [Arguments("let $array := [1, 2, 3] return count($array/record(min, max))", "parse:XPST0003")]
    // JAxes-217: QName keys and the descendant step over maps.
    [Arguments(
        "let $map := {#xml:space: true(), #xml:id: true(), #xml:base: false()} return count($map//(#xml:base, #xml:space))",
        "2"
    )]
    // fn-update-mixed-009: the XNode is a leaf value of the tree, so the selector finds nothing and the tree is unchanged.
    [Arguments(
        "let $t := jtree(parse-xml('<a><b/></a>')) return update($t, fn { .//b }, { 'delete': () }) => jvalue() => serialize()",
        "<a><b/></a>"
    )]
    public async Task RemainingCase_Matches(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }
}
