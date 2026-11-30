namespace NetEvolve.Schemas.XPath.Tests.Unit.Api;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>A call with any number of arguments gives the same results and errors, whichever buffer holds the evaluated arguments.</summary>
public class CallNodeArgumentBufferTests
{
    private const string Xml = "<r><x>a</x><x>b</x><x>c</x></r>";

    private static string Run(XPathEvaluationContext context, string expression)
    {
        var result = XPathEngine.TryCompile(
            expression,
            expression,
            null,
            XPathEngine.AllSlots,
            XPathOptimizations.None
        );
        try
        {
            return SequencesHarness.Show(result.Expression!.Compiled.Evaluate(context));
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code;
        }
    }

    private static XPathEvaluationContext CreateContext()
    {
        var tree = XmlDocumentLoader.Load(Xml.AsSpan());
        var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(new XPathNode(new XmlNode(tree, 0))));
        return context;
    }

    [Test]
    [Arguments("true()", "boolean:true")]
    [Arguments("string-length('abc')", "integer:3")]
    [Arguments("substring('abcdef', 2, 3)", "string:bcd")]
    [Arguments("translate('abc', 'abc', 'xyz')", "string:xyz")]
    [Arguments("concat('a', 'b', 'c', 'd')", "string:abcd")]
    [Arguments("concat('a', 'b', 'c', 'd', 'e')", "string:abcde")]
    [Arguments("concat('a', 'b', 'c', 'd', 'e', 'f')", "string:abcdef")]
    [Arguments("concat('a', concat('b', concat('c', 'd')), 'e')", "string:abcde")]
    [Arguments("concat(concat('1', '2', '3', '4'), concat('5', '6', '7', '8', '9'))", "string:123456789")]
    [Arguments("string-join(('a', 'b'), concat('-', ''))", "string:a-b")]
    [Arguments("substring(concat('ab', 'cd'), string-length('x'), string-length('abc'))", "string:abc")]
    public async Task Call_WithZeroToSixArguments_GivesTheResult(string expression, string expected)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(expected);

        using var context = CreateContext();

        await Assert.That(Run(context, expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("concat('a', 'b', error(), 'c')")]
    [Arguments("concat('a', 'b', ('c', 'd'), 'e')")]
    [Arguments("concat('a', 1 div 0 idiv 0, 'b', 'c')")]
    public async Task Call_WithAFailingArgument_LeavesNoStateBehind(string failing)
    {
        ArgumentNullException.ThrowIfNull(failing);

        using var context = CreateContext();
        var first = Run(context, "concat('a', 'b', 'c', 'd')");
        _ = Run(context, failing);

        await Assert.That(Run(context, "concat('a', 'b', 'c', 'd')")).IsEqualTo(first);
        await Assert.That(Run(context, "concat('x', 'y')")).IsEqualTo("string:xy");
    }

    [Test]
    public async Task Call_AfterAnError_GivesTheSameErrorAgain()
    {
        using var context = CreateContext();
        var first = Run(context, "concat('a', 'b', 'c', error())");
        var second = Run(context, "concat('a', 'b', 'c', error())");

        await Assert.That(second).IsEqualTo(first);
    }
}
