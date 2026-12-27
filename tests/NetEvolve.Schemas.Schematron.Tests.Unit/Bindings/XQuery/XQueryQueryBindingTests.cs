namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.XQuery;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Bindings.XQuery;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The <c>xquery</c> binding (#2805, decision D9 of #2292): every expression is an XQuery 1.0 main module body without a prolog; the
/// namespaces of the schema and the <see langword="let"/> values are external variables of the static context.
/// </summary>
public class XQueryQueryBindingTests
{
    private const string BaseUri = "file:///schema.sch";

    private static readonly SchematronNamespace Ns = new(new DocumentLocation(BaseUri, 1, 1), "p", "urn:p");

    private static readonly int[] BothSlots = [0, 1];

    private static readonly XPathNode Document = Load("<r xmlns:p=\"urn:p\"><a>1</a><a>2</a><p:b>x</p:b></r>");

    private static XPathNode Load(string xml) => new(XmlDocumentLoader.Load(xml.AsSpan()).Document);

    private static QueryStaticScope Scope(string[]? names = null) =>
        new([Ns], names ?? [], BaseUri, SchematronEdition.Iso2016);

    private static XQueryQueryBinding Binding() => new();

    private static IQueryRun Begin() =>
        Binding().BeginRun(new QueryResources(DenyAllResourceResolver.Instance), CancellationToken.None);

    private static QueryExpression Compile(
        string text,
        QueryExpressionKind kind = QueryExpressionKind.Boolean,
        string[]? names = null
    )
    {
        var ok = Binding().TryCompile(text, kind, Scope(names), out var expression, out var problem);

        return ok ? expression : throw new InvalidOperationException(problem.Message);
    }

    private static bool Test(IQueryRun run, string text, int position = 1, int size = 1, string[]? names = null)
    {
        var status = run.TryEvaluateBoolean(
            Compile(text, names: names),
            new QueryFocus(Document, position, size),
            out var value
        );

        return status == QueryStatus.Ok ? value : throw new InvalidOperationException(run.GetProblem().Message);
    }

    private static string Select(IQueryRun run, string text, QueryExpressionKind kind = QueryExpressionKind.Value)
    {
        var sink = new TextSink();
        var status = run.TryEvaluate(Compile(text, kind), new QueryFocus(Document, 1, 1), sink);

        return status == QueryStatus.Ok ? sink.Text : throw new InvalidOperationException(run.GetProblem().Message);
    }

    [Test]
    public async Task Name_IsXquery_AndXsltInstructionsAreNotAllowed()
    {
        await Assert.That(Binding().Name).IsEqualTo("xquery");
        await Assert.That(Binding().AllowsXsltInstructions).IsFalse();
    }

    [Test]
    public async Task Test_BooleanExpression_IsEvaluatedAsXQuery()
    {
        using var run = Begin();

        await Assert.That(Test(run, "count(r/a) = 2")).IsTrue();
        await Assert.That(Test(run, "count(r/a) = 3")).IsFalse();
        await Assert.That(Test(run, "some $a in r/a satisfies $a = 2")).IsTrue();
    }

    [Test]
    public async Task Test_FlworExpression_IsAXQueryConstruct()
    {
        using var run = Begin();

        await Assert.That(Test(run, "(for $a in r/a return xs:integer($a)) = 2")).IsTrue();
    }

    [Test]
    public async Task Select_ValueExpression_YieldsTheItems()
    {
        using var run = Begin();

        await Assert.That(Select(run, "for $a in r/a return string($a)")).IsEqualTo("12");
    }

    [Test]
    public async Task Select_ConstructedNode_IsAString()
    {
        using var run = Begin();

        await Assert.That(Select(run, "string(<x>{ count(r/a) }</x>)")).IsEqualTo("2");
    }

    [Test]
    public async Task PathAndSubject_NodesExpression_YieldsNodes()
    {
        using var run = Begin();
        var sink = new CountSink();

        var status = run.TryEvaluate(Compile("r/a", QueryExpressionKind.Nodes), new QueryFocus(Document, 1, 1), sink);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(sink.Items).IsEqualTo(2);
    }

    [Test]
    public async Task Context_ItemPositionAndSize_AreTheFocus()
    {
        using var run = Begin();

        await Assert.That(Test(run, "position() = 3 and last() = 5", position: 3, size: 5)).IsTrue();
        await Assert.That(Test(run, "name(r) = 'r'")).IsTrue();
        await Assert.That(Test(run, ". is /")).IsTrue();
    }

    [Test]
    public async Task Namespaces_OfTheSchema_AreDeclaredInTheStaticContext()
    {
        using var run = Begin();

        await Assert.That(Test(run, "r/p:b = 'x'")).IsTrue();
        await Assert.That(Test(run, "namespace-uri-from-QName(xs:QName('p:b')) = 'urn:p'")).IsTrue();
    }

    [Test]
    public async Task Let_VariableBoundByExpression_IsVisibleInLaterExpressions()
    {
        var binding = Binding();
        using var run = Begin();
        var value = Compile("count(r/a)", QueryExpressionKind.Value);

        var status = run.TryBindVariable(0, value, new QueryFocus(Document, 1, 1));

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(Test(run, "$n = 2", names: ["n"])).IsTrue();
        await Assert.That(Test(run, "(for $i in 1 to $n return $i) = 2", names: ["n"])).IsTrue();
        _ = binding;
    }

    [Test]
    public async Task Let_VariableBoundByLiteral_IsAString()
    {
        using var run = Begin();

        run.BindVariable(0, "DE");

        await Assert.That(Test(run, "$country = 'DE'", names: ["country"])).IsTrue();
    }

    [Test]
    public async Task Let_VariableReadByExpression_IsASlotReference()
    {
        var expression = Compile("$a = $b", names: ["a", "b"]);

        await Assert.That(expression.ReferencedSlots.ToArray()).IsEquivalentTo(BothSlots);
    }

    [Test]
    public async Task Compile_UndeclaredVariable_IsVariableUndefined()
    {
        var ok = Binding().TryCompile("$nope", QueryExpressionKind.Value, Scope(), out _, out var problem);

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.VariableUndefined);
    }

    [Test]
    public async Task Compile_StaticError_IsExpressionInvalidAndNamesTheSchemaLocation()
    {
        var ok = Binding().TryCompile("1 +", QueryExpressionKind.Boolean, Scope(), out _, out var problem);

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
        await Assert.That(problem.Constraint).IsEqualTo("XPST0003");
        await Assert.That(problem.Location.Source).IsEqualTo(BaseUri);
        await Assert.That(problem.Location.Line).IsEqualTo(1);
    }

    [Test]
    [Arguments("declare variable $v := 1; $v")]
    [Arguments("declare function local:f() { 1 }; local:f()")]
    [Arguments("xquery version \"1.0\"; 1")]
    [Arguments("import module namespace m = \"urn:m\" at \"m.xq\"; 1")]
    public async Task Compile_Prolog_IsRejected(string text)
    {
        var ok = Binding().TryCompile(text, QueryExpressionKind.Value, Scope(), out _, out var problem);

        await Assert.That(ok).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
    }

    [Test]
    public async Task Evaluate_DynamicError_IsAProblemWithTheXQueryCode()
    {
        using var run = Begin();
        var expression = Compile("xs:integer('x') = 1");

        var status = run.TryEvaluateBoolean(expression, new QueryFocus(Document, 1, 1), out _);

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(run.GetProblem().Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationFailed);
        await Assert.That(run.GetProblem().Constraint).IsEqualTo("FORG0001");
    }

    [Test]
    public async Task Evaluate_NoEffectiveBooleanValue_IsAProblem()
    {
        using var run = Begin();
        var expression = Compile("(1, 2)");

        var status = run.TryEvaluateBoolean(expression, new QueryFocus(Document, 1, 1), out _);

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(run.GetProblem().Constraint).IsEqualTo("FORG0006");
    }

    [Test]
    public async Task Registry_Default_ResolvesXqueryAndListsIt()
    {
        var ok = QueryBindingRegistry.Default.TryGet("XQuery", out var binding);

        await Assert.That(ok).IsTrue();
        await Assert.That(binding).IsTypeOf<XQueryQueryBinding>();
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
            else if (item.TryGetInteger(out var number))
            {
                _ = _text.Append(number);
            }
        }

        void ISequenceSink.Text(ReadOnlySpan<char> text) => _ = _text.Append(text);

        public IXmlSink BeginTree() => throw new NotSupportedException();

        public XdmItem EndTree(IXmlSink tree) => throw new NotSupportedException();
    }

    private sealed class CountSink : ISequenceSink
    {
        internal int Items { get; private set; }

        public SequenceSinkKind Kind => SequenceSinkKind.Items;

        public IXmlSink Content => throw new NotSupportedException();

        void ISequenceSink.Item(in XdmItem item) => Items++;

        void ISequenceSink.Text(ReadOnlySpan<char> text) { }

        public IXmlSink BeginTree() => throw new NotSupportedException();

        public XdmItem EndTree(IXmlSink tree) => throw new NotSupportedException();
    }
}
