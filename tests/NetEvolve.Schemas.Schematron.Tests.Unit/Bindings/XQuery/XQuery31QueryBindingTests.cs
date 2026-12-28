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
/// The <c>xquery31</c> binding (#3252): every expression is an XQuery 3.1 main module body without a prolog; the namespaces of the
/// schema and the <see langword="let"/> values are external variables of the static context.
/// </summary>
public class XQuery31QueryBindingTests
{
    private const string BaseUri = "file:///schema.sch";

    private static readonly SchematronNamespace Ns = new(new DocumentLocation(BaseUri, 1, 1), "p", "urn:p");

    private static readonly XPathNode Document = new(
        XmlDocumentLoader.Load("<r xmlns:p=\"urn:p\"><a>1</a><a>2</a><p:b>x</p:b></r>".AsSpan()).Document
    );

    private static QueryStaticScope Scope(string[]? names = null) =>
        new([Ns], names ?? [], BaseUri, SchematronEdition.Iso2016);

    private static XQueryQueryBinding Binding() => new("xquery31", XQueryVersion.V31);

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
    public async Task Name_IsXquery31_AndXsltInstructionsAreNotAllowed()
    {
        await Assert.That(Binding().Name).IsEqualTo("xquery31");
        await Assert.That(Binding().AllowsXsltInstructions).IsFalse();
    }

    [Test]
    public async Task Registry_Default_ResolvesXquery31()
    {
        var ok = QueryBindingRegistry.Default.TryGet("XQuery31", out var binding);

        await Assert.That(ok).IsTrue();
        await Assert.That(binding).IsTypeOf<XQueryQueryBinding>();
        await Assert.That(binding.Name).IsEqualTo("xquery31");
    }

    [Test]
    public async Task Test_StringConcatenationOfXPath30_IsEvaluated() =>
        await Assert.That(Test("'a' || 'b' = 'ab'")).IsTrue();

    [Test]
    public async Task Test_MapConstructorAndLookup_AreEvaluated()
    {
        await Assert.That(Test("map { 'a': 1, 'b': 2 }?b = 2")).IsTrue();
        await Assert.That(Test("map:size(map { 'a': 1, 'b': 2 }) = 2")).IsTrue();
    }

    [Test]
    public async Task Test_ArrayConstructorsAndLookup_AreEvaluated()
    {
        await Assert.That(Test("[10, 20, 30]?2 = 20")).IsTrue();
        await Assert.That(Test("array { 1 to 3 }?* = (1, 2, 3)")).IsTrue();
        await Assert.That(Test("array:size([1, 2]) = 2")).IsTrue();
    }

    [Test]
    public async Task Select_ArrowOperator_IsEvaluated() =>
        await Assert.That(Select("'abc' => upper-case() => string-length() => string()")).IsEqualTo("3");

    [Test]
    public async Task Select_SimpleMapOperator_IsEvaluated() =>
        await Assert.That(Select("string-join(r/a ! string(. * 2), ',')")).IsEqualTo("2,4");

    [Test]
    public async Task Select_JsonFunction_IsEvaluated() =>
        await Assert.That(Select("string(parse-json('{\"k\": [1, 2]}')?k?2)")).IsEqualTo("2");

    [Test]
    public async Task Compile_DeclaredPrefixOfASchema_WinsOverThePredeclaredOne()
    {
        var scope = new QueryStaticScope(
            [new SchematronNamespace(new DocumentLocation(BaseUri, 1, 1), "map", "urn:p")],
            [],
            BaseUri,
            SchematronEdition.Iso2016
        );

        var ok = Binding()
            .TryCompile("exists(map:size(1))", QueryExpressionKind.Boolean, scope, out _, out var problem);

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
    }

    [Test]
    public async Task Namespaces_OfTheSchema_AreDeclaredInTheStaticContext() =>
        await Assert.That(Test("exists(r/p:b)")).IsTrue();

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
        var ok = TryCompile("xquery version \"3.1\"; 1 = 1", out var problem);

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
    public async Task Xquery_KeepsTheLevelOf10_AndRejectsMaps()
    {
        var binding = new XQueryQueryBinding();

        var ok = binding.TryCompile(
            "map { 'a': 1 }?a = 1",
            QueryExpressionKind.Boolean,
            Scope(),
            out _,
            out var problem
        );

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
