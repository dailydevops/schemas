namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.XQuery;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Bindings.XQuery;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;

/// <summary>
/// The <c>xquery3</c> binding (#3251): every expression is an XQuery 3.0 main module body without a prolog; the namespaces of the
/// schema and the <see langword="let"/> values are external variables of the static context.
/// </summary>
public class XQuery3QueryBindingTests
{
    private const string BaseUri = "file:///schema.sch";

    private static readonly SchematronNamespace Ns = new(new DocumentLocation(BaseUri, 1, 1), "p", "urn:p");

    private static readonly XPathNode Document = new(
        XmlDocumentLoader.Load("<r xmlns:p=\"urn:p\"><a>1</a><a>2</a><p:b>x</p:b></r>".AsSpan()).Document
    );

    private static QueryStaticScope Scope(string[]? names = null) =>
        new([Ns], names ?? [], BaseUri, SchematronEdition.Iso2016);

    private static XQueryQueryBinding Binding() => new("xquery3", XQueryVersion.V30);

    private static IQueryRun Begin() =>
        Binding().BeginRun(new QueryResources(DenyAllResourceResolver.Instance), CancellationToken.None);

    private static bool TryCompile(string text, out SchematronProblem problem) =>
        Binding().TryCompile(text, QueryExpressionKind.Boolean, Scope(), out _, out problem);

    private static bool Test(string text)
    {
        var ok = Binding().TryCompile(text, QueryExpressionKind.Boolean, Scope(), out var expression, out var problem);
        if (!ok)
        {
            throw new InvalidOperationException(problem.Message);
        }

        using var run = Begin();
        var status = run.TryEvaluateBoolean(expression, new QueryFocus(Document, 1, 1), out var value);

        return status == QueryStatus.Ok ? value : throw new InvalidOperationException(run.GetProblem().Message);
    }

    private static string Select(string text)
    {
        var ok = Binding().TryCompile(text, QueryExpressionKind.Value, Scope(), out var expression, out var problem);
        if (!ok)
        {
            throw new InvalidOperationException(problem.Message);
        }

        using var run = Begin();
        var sink = new TextSink();
        var status = run.TryEvaluate(expression, new QueryFocus(Document, 1, 1), sink);

        return status == QueryStatus.Ok ? sink.Text : throw new InvalidOperationException(run.GetProblem().Message);
    }

    [Test]
    public async Task Name_IsXquery3_AndXsltInstructionsAreNotAllowed()
    {
        await Assert.That(Binding().Name).IsEqualTo("xquery3");
        await Assert.That(Binding().AllowsXsltInstructions).IsFalse();
    }

    [Test]
    public async Task Registry_Default_ResolvesXquery3()
    {
        var ok = QueryBindingRegistry.Default.TryGet("XQuery3", out var binding);

        await Assert.That(ok).IsTrue();
        await Assert.That(binding).IsTypeOf<XQueryQueryBinding>();
        await Assert.That(binding.Name).IsEqualTo("xquery3");
    }

    [Test]
    public async Task Test_StringConcatenation_IsEvaluated()
    {
        await Assert.That(Test("'a' || 'b' = 'ab'")).IsTrue();
        await Assert.That(Test("'a' || 'b' = 'ba'")).IsFalse();
    }

    [Test]
    public async Task Select_SimpleMapOperator_IsEvaluated() =>
        await Assert.That(Select("string-join(r/a ! string(. * 2), ',')")).IsEqualTo("2,4");

    [Test]
    public async Task Test_LetExpressionOfXPath30_IsEvaluated() =>
        await Assert.That(Test("let $n := count(r/a) return $n = 2")).IsTrue();

    [Test]
    public async Task Test_InlineFunctionAndFlwor_AreEvaluated()
    {
        await Assert.That(Test("(function($x) { $x + 1 })(1) = 2")).IsTrue();
        await Assert.That(Test("some $a in r/a satisfies $a = 2")).IsTrue();
    }

    [Test]
    public async Task Namespaces_OfTheSchema_AreDeclaredInTheStaticContext() =>
        await Assert.That(Test("exists(r/p:b)")).IsTrue();

    [Test]
    public async Task Compile_MapConstructor_IsAStaticErrorBelowLevel31()
    {
        var ok = TryCompile("map { 'a': 1 }?a = 1", out var problem);

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
    }

    [Test]
    public async Task Compile_Prolog_IsAStaticError()
    {
        var ok = TryCompile("declare variable $v := 1; $v = 1", out var problem);

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
        await Assert.That(problem.Constraint).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task Compile_VersionDeclaration_IsAStaticError()
    {
        var ok = TryCompile("xquery version \"3.0\"; 1 = 1", out var problem);

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
    }

    [Test]
    public async Task Compile_UndeclaredVariable_IsVariableUndefined()
    {
        var ok = TryCompile("$nope = 1", out var problem);

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.VariableUndefined);
    }

    [Test]
    public async Task Let_Variable_IsAnExternalVariableOfTheExpression()
    {
        var names = new[] { "limit" };
        var ok = Binding()
            .TryCompile("$limit = 5", QueryExpressionKind.Boolean, Scope(names), out var expression, out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(expression).IsNotNull();
    }

    [Test]
    public async Task Evaluate_DynamicError_IsAProblemWithTheXQueryCode()
    {
        var ok = Binding().TryCompile("1 div 0 = 1", QueryExpressionKind.Boolean, Scope(), out var expression, out _);
        using var run = Begin();

        var status = run.TryEvaluateBoolean(expression, new QueryFocus(Document, 1, 1), out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(run.GetProblem().Constraint).IsEqualTo("FOAR0001");
    }

    [Test]
    public async Task Xquery_KeepsTheLevelOf10()
    {
        var binding = new XQueryQueryBinding();

        var ok = binding.TryCompile("'a' || 'b' = 'ab'", QueryExpressionKind.Boolean, Scope(), out _, out var problem);

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
    }

    private sealed class TextSink : ISequenceSink
    {
        private readonly StringBuilder _text = new();

        internal string Text => _text.ToString();

        public SequenceSinkKind Kind => SequenceSinkKind.Items;

        public IXmlSink Content => throw new NotSupportedException();

        void ISequenceSink.Item(in XdmItem item)
        {
            if (item.TryGetString(out var value))
            {
                _ = _text.Append(value);
            }
        }

        void ISequenceSink.Text(ReadOnlySpan<char> text) => _ = _text.Append(text);

        public IXmlSink BeginTree() => throw new NotSupportedException();

        public XdmItem EndTree(IXmlSink tree) => throw new NotSupportedException();
    }
}
