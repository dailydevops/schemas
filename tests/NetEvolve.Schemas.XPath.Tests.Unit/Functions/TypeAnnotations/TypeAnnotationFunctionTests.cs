namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.TypeAnnotations;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;
using NetEvolve.Schemas.XPath.Tests.Unit.Schema;

/// <summary>
/// <c>fn:type-of</c>, <c>fn:atomic-type-annotation</c>, <c>fn:node-type-annotation</c>, and <c>fn:schema-type</c> (Functions and Operators
/// 4.0, qt4cg/qtspecs commit f0c99407). They are visible in XPath 4.0 only.
/// </summary>
public class TypeAnnotationFunctionTests
{
    private static string Eval(string query, IXPathSchemaProviderHolder? schema = null)
    {
        if (!XPathParser.TryParse(query.AsSpan(), XPathVersion.V40, out var syntax, out var diagnostic))
        {
            throw new InvalidOperationException($"'{query}' does not parse: {diagnostic.Code}");
        }

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("xs", FakeSchemaProvider.Xs)
            .WithNamespace("t", FakeSchemaProvider.Ns)
            .WithSchemaProvider(schema?.Provider)
            .Build();
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                query,
                statics,
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out var compiled,
                out diagnostic
            )
        )
        {
            throw new InvalidOperationException($"'{query}' does not compile: {diagnostic.Code}");
        }

        using var context = new XPathEvaluationContext();
        return Delta3Harness.Show(compiled!.Evaluate(context));
    }

    private sealed record IXPathSchemaProviderHolder(FakeSchemaProvider Provider);

    [Test]
    [Arguments("type-of", 1)]
    [Arguments("atomic-type-annotation", 1)]
    [Arguments("node-type-annotation", 1)]
    [Arguments("schema-type", 1)]
    public async Task Registry_ResolvesInXPath40Only(string name, int arity, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var version in new[] { XPathVersion.V20, XPathVersion.V30, XPathVersion.V31, XPathVersion.V40 })
        {
            var resolved = Delta3Harness.TryResolve(name, arity, out _, version);
            await Assert.That(resolved).IsEqualTo(version == XPathVersion.V40);
        }
    }

    [Test]
    [Arguments("type-of(())", "empty-sequence()")]
    [Arguments("type-of(1)", "xs:integer")]
    [Arguments("type-of(1 to 5)", "xs:integer+")]
    [Arguments("type-of((1, 1.2, 2))", "(xs:integer|xs:decimal)+")]
    [Arguments("type-of(xs:long(1))", "xs:long")]
    [Arguments("type-of([1])", "array(*)")]
    [Arguments("type-of(({}, {}))", "map(*)+")]
    [Arguments("type-of(type-of#1)", "fn(*)")]
    [Arguments("type-of(jtree([]))", "jnode()")]
    [Arguments("type-of(parse-xml('<a/>'))", "document-node()")]
    [Arguments("type-of(parse-xml('<a b=\"1\"/>')/*/@b)", "attribute()")]
    [Arguments("type-of(parse-xml('<a xmlns:b=\"urn:b\"/>')/*/namespace::b)", "namespace-node()")]
    [Arguments("type-of(parse-xml('<a><b>x</b></a>')//node())", "(element()|text())+")]
    [Arguments("type-of(atomic-type-annotation(1))", "Q{http://www.w3.org/2005/xpath-functions}schema-type-record")]
    public async Task TypeOf_ReturnsTheSequenceType(string query, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Eval(query)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("atomic-type-annotation(23)?name eq xs:QName('xs:integer')")]
    [Arguments("atomic-type-annotation(23)?base-type()?name eq xs:QName('xs:decimal')")]
    [Arguments("atomic-type-annotation(23)?variety eq 'atomic'")]
    [Arguments("not(atomic-type-annotation(23)?matches(93.7))")]
    [Arguments("atomic-type-annotation(23)?constructor('-1') eq -1")]
    [Arguments("schema-type(xs:QName('xs:yearMonthDuration'))?primitive-type()?name eq xs:QName('xs:duration')")]
    [Arguments("empty(schema-type(xs:QName('xs:QName'))?constructor)")]
    [Arguments("schema-type(xs:QName('xs:numeric'))?variety eq 'union'")]
    [Arguments("count(schema-type(xs:QName('xs:numeric'))?members()) eq 3")]
    [Arguments("schema-type(xs:QName('xs:numeric'))?matches(1.5)")]
    [Arguments("schema-type(xs:QName('xs:numeric'))?constructor('1') instance of xs:double")]
    [Arguments("schema-type(xs:QName('xs:ENTITIES'))?members()?name eq xs:QName('xs:ENTITY')")]
    [Arguments("count(schema-type(xs:QName('xs:ENTITIES'))?constructor('a b')) eq 2")]
    [Arguments("empty(schema-type(xs:QName('xs:anySimpleType'))?variety)")]
    [Arguments("schema-type(xs:QName('xs:anyType'))?variety eq 'mixed'")]
    [Arguments("empty(schema-type(xs:QName('xs:anyType'))?base-type())")]
    [Arguments("empty(schema-type(xs:QName('xs:nothing')))")]
    [Arguments("node-type-annotation(parse-xml('<a/>')/*)?name eq xs:QName('xs:untyped')")]
    [Arguments("node-type-annotation(parse-xml('<a b=\"1\"/>')/*/@b)?name eq xs:QName('xs:untypedAtomic')")]
    [Arguments("deep-equal(atomic-type-annotation(1), atomic-type-annotation(2))")]
    [Arguments("atomic-type-annotation(value := ?) instance of function(xs:anyAtomicType) as fn:schema-type-record")]
    [Arguments(
        "node-type-annotation(node := ?) instance of function((element() | attribute())) as fn:schema-type-record"
    )]
    [Arguments("schema-type(name := ?) instance of function(xs:QName) as fn:schema-type-record?")]
    [Arguments("type-of(value := ?) instance of function(item()*) as xs:string")]
    public async Task Annotation_IsTrue(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Eval(query)).IsEqualTo("true");
    }

    [Test]
    [Arguments("type-of(t:SmallPercent('1'))", "Q{urn:example:types}SmallPercent")]
    [Arguments("atomic-type-annotation(t:SmallPercent('1'))?base-type()?name eq xs:QName('t:Percent')", "true")]
    [Arguments("schema-type(xs:QName('t:SmallPercent'))?primitive-type()?name eq xs:QName('xs:decimal')", "true")]
    [Arguments("schema-type(xs:QName('t:Percent'))?matches(1)", "false")]
    [Arguments("schema-type(xs:QName('t:Percent'))?constructor('5') instance of t:Percent", "true")]
    [Arguments("schema-type(xs:QName('t:Codes'))?variety eq 'list'", "true")]
    [Arguments("schema-type(xs:QName('t:Codes'))?members()?name eq xs:QName('t:Code')", "true")]
    [Arguments("count(schema-type(xs:QName('t:Either'))?members())", "2")]
    [Arguments("schema-type(xs:QName('t:IntFirst'))?matches('a')", "true")]
    public async Task SchemaProvider_SuppliesUserTypes(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Eval(query, new(new FakeSchemaProvider()))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("node-type-annotation(parse-xml('<a/>'))")]
    [Arguments("atomic-type-annotation(())")]
    public async Task WrongArgument_RaisesXpty0004(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(MapFixture.Code(query, XPathVersion.V40)).IsEqualTo("XPTY0004");
    }
}
