namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Processor;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:message</c> and <c>fn:system-properties</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407).</summary>
public class ProcessorFunctionTests
{
    [Test]
    [Arguments("message('a')", "a", "")]
    [Arguments("message(('a', 'b'), 'L')", "a|b", "L")]
    [Arguments("message((), ())", "", "")]
    [Arguments("message(input := 'x', label := 'y')", "x", "y")]
    public async Task Message_ReportsToTheTraceSlotAndReturnsNothing(
        string query,
        string value,
        string label,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var reported = new List<(string Label, string Value)>();
        using var context = new XPathEvaluationContext();
        context.Host.Trace = (l, v) => reported.Add((l, Delta3Harness.Show(v)));

        var result = Compile(query, XPathVersion.V40).Evaluate(context);

        await Assert.That(result.Count).IsEqualTo(0);
        await Assert.That(reported.Count).IsEqualTo(1);
        await Assert.That(reported[0]).IsEqualTo((label, value));
    }

    [Test]
    [Arguments("message('x') instance of empty-sequence()", "true")]
    [Arguments("for-each(('a', 'b'), message#1)", "")]
    [Arguments("(1 to 3) ! (message(.), .)", "1|2|3")]
    // The XSD version and the features that the package does not have.
    [Arguments("string(system-properties()?#xpath-version)", "4")]
    [Arguments("system-properties()?#xpath-version instance of xs:decimal", "true")]
    [Arguments("string(system-properties()?#xsd-version)", "1")]
    [Arguments("system-properties()?#product-name", "NetEvolve.Schemas.XPath")]
    [Arguments("string-length(system-properties()?#product-version) > 0", "true")]
    [Arguments("system-properties()?#accepts-typed-data", "true")]
    [Arguments(
        "system-properties()?(#schema-aware, #supports-xinclude, #supports-dtd-validation)",
        "false|false|false"
    )]
    [Arguments(
        "system-properties()?(#supports-dtd-attribute-typing, #supports-invisible-xml, #supports-dynamic-xquery)",
        "false|false|false"
    )]
    [Arguments(
        "system-properties()?(#supports-dynamic-xslt, #supports-binary-library, #supports-file-library, #supports-arithmetic-mode-decimal)",
        "false|false|false|false"
    )]
    [Arguments("map:size(system-properties())", "15")]
    [Arguments("system-properties() instance of map(xs:QName, xs:anyAtomicType)", "true")]
    [Arguments("empty(system-properties()?#unknown-property)", "true")]
    [Arguments("deep-equal(system-properties(), system-properties#0())", "true")]
    public async Task Query_Evaluates(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var context = new XPathEvaluationContext();

        var result = Compile(query, XPathVersion.V40).Evaluate(context);

        await Assert.That(Delta3Harness.Show(result)).IsEqualTo(expected);
    }

    [Test]
    public async Task SystemProperties_WithATransformProvider_SupportsDynamicXslt(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var context = new XPathEvaluationContext();
        context.Host.Transform = new UnusedTransformProvider();

        var result = Compile("system-properties()?#supports-dynamic-xslt", XPathVersion.V40).Evaluate(context);

        await Assert.That(Delta3Harness.Show(result)).IsEqualTo("true");
    }

    [Test]
    [Arguments("message('x', 1)")]
    [Arguments("message('x', ('a', 'b'))")]
    public async Task Message_WithALabelThatIsNoString_IsATypeError(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var context = new XPathEvaluationContext();

        var failure = Assert.Throws<XPathException>(() => Compile(query, XPathVersion.V40).Evaluate(context));

        await Assert.That(failure.Diagnostic.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("message", 1)]
    [Arguments("message", 2)]
    [Arguments("system-properties", 0)]
    public async Task Registry_ResolvesInXPath40Only(string name, int arity, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.TryResolve(name, arity, out _, XPathVersion.V31)).IsFalse();
        await Assert.That(Delta3Harness.TryResolve(name, arity, out _, XPathVersion.V40)).IsTrue();
    }

    private static CompiledExpression Compile(string query, XPathVersion version)
    {
        _ = XPathParser.TryParse(query.AsSpan(), version, out var syntax, out var diagnostic);
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .Build();
        CompiledExpression? compiled = null;
        if (syntax is not null)
        {
            _ = ExpressionCompiler.TryCompile(
                syntax,
                query,
                statics,
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out compiled,
                out diagnostic
            );
        }

        return compiled ?? throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
    }

    private sealed class UnusedTransformProvider : IXPathTransformProvider
    {
        public XdmSequence Transform(in XdmSequence options, XPathEvaluationContext context) => options;
    }
}
