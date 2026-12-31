namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.ElementMaps;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;

/// <summary><c>fn:element-to-map</c> and <c>fn:element-to-map-plan</c> (Functions and Operators 4.0).</summary>
public class Xpath40ElementMapFunctionTests
{
    [Test]
    [Arguments("deep-equal(element-to-map(parse-xml('<a/>')/*), map{\"a\":\"\"})")]
    [Arguments("deep-equal(element-to-map(parse-xml('<a> </a>')/*), map{\"a\":\" \"})")]
    [Arguments("deep-equal(element-to-map(parse-xml('<hr id=\"x\"/>')/*), map{\"hr\":map{\"@id\":\"x\"}})")]
    [Arguments("deep-equal(element-to-map(parse-xml('<a>12.5</a>')/*), map{\"a\":12.5})")]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a id=\"zz\">babel</a>')/*), map{\"a\":map{\"@id\":\"zz\",\"#content\":\"babel\"}})"
    )]
    [Arguments("deep-equal(element-to-map(parse-xml('<a><b>x</b><b>y</b></a>')/*), map{\"a\":[\"x\",\"y\"]})")]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a id=\"zz\"><b/><b/></a>')/*), map{\"a\":map{\"@id\":\"zz\",\"b\":[\"\",\"\"]}})"
    )]
    [Arguments("deep-equal(element-to-map(parse-xml('<a><p/><q/></a>')/*), map{\"a\":map{\"p\":\"\",\"q\":\"\"}})")]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a><h/><p/><p/></a>')/*), map{\"a\":[map{\"h\":\"\"},map{\"p\":\"\"},map{\"p\":\"\"}]})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a x=\"1\">t<!--c--><?p d?></a>')/*), map{\"a\":map{\"@x\":1,\"#content\":\"t\"}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a>t<!--c--><?p d?><b/></a>')/*), map{\"a\":[\"t\",map{\"#comment\":\"c\"},map{\"#processing-instruction\":map{\"#target\":\"p\",\"#data\":\"d\"}},map{\"b\":\"\"}]})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a xmlns=\"urn:a\"><b xmlns=\"\"/></a>')/*), map{\"Q{urn:a}a\":map{\"Q{}b\":\"\"}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a xml:id=\"i\" xmlns:z=\"urn:z\" z:c=\"C\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:type=\"t\"/>')/*), map{\"a\":map{\"@xml:id\":\"i\",\"@Q{urn:z}c\":\"C\"}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<p:a xmlns:p=\"urn:p\"/>')/*, map{'name-format':'lexical'}), map{\"p:a\":\"\"})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<p:a xmlns:p=\"urn:p\"/>')/*, map{'name-format':'local'}), map{\"a\":\"\"})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a xmlns=\"urn:a\"><b/></a>')/*, map{'name-format':'eqname'}), map{\"Q{urn:a}a\":map{\"Q{urn:a}b\":\"\"}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a id=\"1\">x</a>')/*, map{'attribute-marker':'','content-key':'id'}), map{\"a\":map{\"id\":1,\"#id\":\"x\"}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a b=\"1\"><b/></a>')/*, map{'attribute-marker':''}), map{\"a\":map{\"@b\":1,\"b\":\"\"}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<first_x0020_name/>')/*, map{'escape-names':true()}), map{\"first name\":\"\"})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<_x0041_/>')/*, map{'escape-names':true()}), map{\"_x0041_\":\"\"})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a>x</a>')/*, map{'plan':map{'a':map{'layout':'simple','type':'boolean'}},'liberal':true()}), map{\"a\":\"x\"})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a><b/></a>')/*, map{'plan':map{'a':map{'layout':'xml'}}}), map{\"a\":\"<a><b/></a>\"})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a><b/><c/></a>')/*, map{'plan':map{'b':map{'layout':'deep-skip'}}}), map{\"a\":map{\"c\":\"\"}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a>t<i>s</i></a>')/*, map{'plan':map{'a':map{'layout':'simple'},'*':map{'layout':'mixed'}}}), map{\"a\":[\"t\",map{\"i\":[\"s\"]}]})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a id=\"zz\"/>')/*, map{'plan':map{'a':map{'layout':'list-plus','child':'b'}}}), map{\"a\":map{\"@id\":\"zz\",\"b\":[]}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a id=\"zz\"/>')/*, map{'plan':map{'a':map{'layout':'list','child':'b'}}}), map{\"a\":[]})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a b=\"1\"/>')/*, map{'plan':map{'@b':map{'type':'skip'},'$$':1}}), map{\"a\":map{}})"
    )]
    [Arguments("empty(element-to-map(()))")]
    [Arguments("deep-equal(element-to-map(parse-xml('<a/>')), map{'a':''})")]
    [Arguments("element-to-map(parse-xml('<a>t<b/></a>')/*)?a?1 instance of xs:untypedAtomic")]
    [Arguments("element-to-map(parse-xml('<a>023</a>')/*)?a instance of xs:untypedAtomic")]
    [Arguments("element-to-map(parse-xml('<a>1e0</a>')/*)?a instance of xs:double")]
    [Arguments("element-to-map(parse-xml('<a>INF</a>')/*)?a instance of xs:untypedAtomic")]
    [Arguments("element-to-map#1(parse-xml('<a/>'))?a eq ''")]
    [Arguments("deep-equal(element-to-map-plan(()), map{})")]
    [Arguments(
        "deep-equal(element-to-map-plan(parse-xml('<a id=\"x\"><b>12</b><b>13</b></a>')), map{'a':map{'layout':'list-plus','child':'b','type':()},'b':map{'layout':'simple','child':(),'type':'integer'},'@id':map{'type':'string'}})"
    )]
    [Arguments(
        "deep-equal(element-to-map-plan((parse-xml('<a><b/><b/></a>'), parse-xml('<a><b/><c/></a>'))), map{'a':map{'layout':'sequence','child':(),'type':()},'b':map{'layout':'empty','child':(),'type':()},'c':map{'layout':'empty','child':(),'type':()}})"
    )]
    [Arguments(
        "deep-equal(element-to-map-plan(parse-xml('<a xmlns=\"urn:a\">H<b>2</b></a>')), map{'Q{urn:a}a':map{'layout':'mixed','child':(),'type':()},'Q{urn:a}b':map{'layout':'simple','child':(),'type':'integer'}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a><b/><b id=\"x\"/></a>')/*, map{'plan':element-to-map-plan(parse-xml('<a><b/><b id=\"x\"/></a>'))}), map{'a':[map{}, map{'@id':'x'}]})"
    )]
    [Arguments("deep-equal(element-to-map(parse-xml('<a/>')/*, map{'name-format':'default'}), map{'a':''})")]
    [Arguments("deep-equal(element-to-map(parse-xml('<a/>')/*, map{xs:QName('p:x'):1}), map{'a':''})")]
    [Arguments("deep-equal(element-to-map(parse-xml('<a/>')/*, map{'name-format':'lexical'}), map{'a':''})")]
    [Arguments("deep-equal(element-to-map(parse-xml('<a/>')/*, map{'plan':map{'Q{}a':1}}), map{'a':''})")]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a id=\"1\">x</a>')/*, map{'plan':map{'a':map{'layout':'simple-plus'}}}), map{'a':map{'@id':1,'#content':'x'}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a><b/></a>')/*, map{'plan':map{'a':map{'layout':'sequence'}}}), map{'a':[map{'b':''}]})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a> <b/> </a>')/*, map{'plan':map{'a':map{'layout':'sequence'}}}), map{'a':[map{'b':''}]})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a><b/></a>')/*, map{'plan':map{'a':map{'layout':'record'}}}), map{'a':map{'b':''}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a><b/><b/></a>')/*, map{'plan':map{'a':map{'layout':'record'}}}), map{'a':map{'b':['','']}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a><!--c--></a>')/*, map{'plan':map{'a':map{'layout':'empty'}}}), map{'a':''})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a x=\"1\">t<b/></a>')/*, map{}), map{'a':[map{'@x':1},'t',map{'b':''}]})"
    )]
    [Arguments(
        "empty(element-to-map(parse-xml('<a xmlns=\"urn:a\"/>')/*, map{'plan':map{'Q{urn:a}a':map{'layout':'deep-skip'}}}))"
    )]
    [Arguments(
        "element-to-map(parse-xml('<a>2</a>')/*, map{'plan':map{'a':map{'layout':'simple','type':'decimal'}}})?a instance of xs:decimal"
    )]
    [Arguments(
        "element-to-map(parse-xml('<a>2</a>')/*, map{'plan':map{'a':map{'layout':'simple','type':'double'}}})?a instance of xs:double"
    )]
    [Arguments(
        "element-to-map(parse-xml('<a x=\"2\"/>')/*, map{'plan':map{'@x':map{'type':'decimal'}}})?a?('@x') instance of xs:decimal"
    )]
    [Arguments(
        "element-to-map(parse-xml('<a x=\"2\"/>')/*, map{'plan':map{'@x':map{'type':'double'}}})?a?('@x') instance of xs:double"
    )]
    [Arguments(
        "element-to-map(parse-xml('<a x=\"2\"/>')/*, map{'plan':map{'@x':map{'type':()}}})?a?('@x') instance of xs:integer"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a id=\"z\"/>')/*, map{'plan':map{'a':map{'layout':'list-plus','child':'Q{urn:c}b'}}}), map{'a':map{'@id':'z','Q{urn:c}b':[]}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a id=\"z\"/>')/*, map{'plan':map{'a':map{'layout':'list-plus','child':'Q{urn:c}b'}},'name-format':'eqname'}), map{'a':map{'@id':'z','Q{urn:c}b':[]}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a id=\"z\"/>')/*, map{'plan':map{'a':map{'layout':'list-plus','child':'Q{urn:c}b'}},'name-format':'local'}), map{'a':map{'@id':'z','b':[]}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a id=\"z\"/>')/*, map{'plan':map{'a':map{'layout':'list-plus','child':'first_x0020_name'}},'escape-names':true()}), map{'a':map{'@id':'z','first name':[]}})"
    )]
    [Arguments("map:keys(element-to-map(parse-xml('<_x_/>')/*, map{'escape-names':true()})) eq ''")]
    [Arguments("map:keys(element-to-map(parse-xml('<a_xb/>')/*, map{'escape-names':true()})) eq 'a_xb'")]
    [Arguments("map:keys(element-to-map(parse-xml('<_x005F_x/>')/*, map{'escape-names':true()})) eq '_x'")]
    [Arguments("map:keys(element-to-map(parse-xml('<_x010437_/>')/*, map{'escape-names':true()})) eq '_x010437_'")]
    [Arguments(
        "string-to-codepoints(map:keys(element-to-map(parse-xml('<_x100000_/>')/*, map{'escape-names':true()}))) eq 1048576"
    )]
    [Arguments("deep-equal(element-to-map(parse-xml('<!--c--><a/>')), map{'a':''})")]
    [Arguments(
        "deep-equal(element-to-map-plan(parse-xml('<a xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:nil=\"true\"/>')), map{'a':map{'layout':'mixed','child':(),'type':()}})"
    )]
    [Arguments(
        "deep-equal(element-to-map-plan(parse-xml('<a p=\"1.5\" q=\"1e0\" r=\"true\"/>')), map{'a':map{'layout':'empty-plus','child':(),'type':()},'@p':map{'type':'decimal'},'@q':map{'type':'double'},'@r':map{'type':'boolean'}})"
    )]
    [Arguments(
        "deep-equal(element-to-map-plan(parse-xml('<a><b x=\"1\">y</b><c/></a>')), map{'a':map{'layout':'record','child':(),'type':()},'b':map{'layout':'simple-plus','child':(),'type':'string'},'c':map{'layout':'empty','child':(),'type':()},'@x':map{'type':'integer'}})"
    )]
    public async Task TheFunctions_GiveTheValuesOfTheDraft(string expression) =>
        await Assert.That(Run(expression)).IsEqualTo(Run("true()"));

    [Test]
    [Arguments("element-to-map((parse-xml('<a/>')/a, parse-xml('<a/>')/a))", "XPTY0004")]
    [Arguments("element-to-map(parse-xml-fragment('<a/><b/>'))", "XPTY0004")]
    [Arguments("element-to-map(parse-xml('<a b=\"\"/>')/*/@b)", "XPTY0004")]
    [Arguments("element-to-map-plan(1)", "XPTY0004")]
    [Arguments("element-to-map(parse-xml('<a>x<b/></a>')/*, map{'name-format':'bad'})", "XPTY0004")]
    [Arguments("element-to-map(parse-xml('<a>x<b/></a>')/*, map{'attribute-marker':1})", "XPTY0004")]
    [Arguments("element-to-map(parse-xml('<a>x<b/></a>')/*, map{'liberal':'yes'})", "XPTY0004")]
    [Arguments("element-to-map(parse-xml('<a>x<b/></a>')/*, map{'nonsense':1})", "XPTY0004")]
    [Arguments(
        "element-to-map(parse-xml('<a>x<b/></a>')/*, map{'plan':map{'a':map{'layout':'dramatic'}}})",
        "XPTY0004"
    )]
    [Arguments("element-to-map(parse-xml('<a>x<b/></a>')/*, map{'plan':map{'a':map{'layout':'list'}}})", "XPTY0004")]
    [Arguments(
        "element-to-map(parse-xml('<a>x<b/></a>')/*, map{'plan':map{'a':map{'layout':'record','type':'string'}}})",
        "XPTY0004"
    )]
    [Arguments(
        "element-to-map(parse-xml('<a>x<b/></a>')/*, map{'plan':map{'z':map{'layout':'xml','colour':'green'}}})",
        "XPTY0004"
    )]
    [Arguments("element-to-map(parse-xml('<a>x<b/></a>')/*, map{'plan':map{'@z':map{'layout':'xml'}}})", "XPTY0004")]
    [Arguments("element-to-map(parse-xml('<a>x<b/></a>')/*, map{'plan':map{'a':map{'layout':'empty'}}})", "FOJS0008")]
    [Arguments("element-to-map(parse-xml('<a>x<b/></a>')/*, map{'plan':map{'a':map{'layout':'record'}}})", "FOJS0008")]
    [Arguments("element-to-map(parse-xml('<a>x<b/></a>')/*, map{'plan':map{'b':map{'layout':'error'}}})", "FOJS0008")]
    [Arguments(
        "element-to-map(parse-xml('<a>x</a>'), map{'plan':map{'a':map{'layout':'simple','type':'integer'}}})",
        "FOJS0010"
    )]
    [Arguments("element-to-map(parse-xml('<a/>')/*, map{xs:QName('x'):1})", "XPTY0004")]
    [Arguments("element-to-map(parse-xml('<a/>')/*, map{'plan':1})", "XPTY0004")]
    [Arguments("element-to-map(parse-xml('<a/>')/*, map{'plan':map{'@x':map{'type':'float'}}})", "XPTY0004")]
    [Arguments("element-to-map-plan(parse-xml('<a b=\"\"/>')/*/@b)", "XPTY0004")]
    [Arguments("element-to-map(parse-xml-fragment('t<a/>'))", "XPTY0004")]
    [Arguments("element-to-map(parse-xml-fragment('<!--c-->'))", "XPTY0004")]
    public async Task AnInvalidArgument_RaisesTheErrorOfTheDraft(string expression, string code) =>
        await Assert.That(Code(expression)).IsEqualTo(code);

    [Test]
    [Arguments("element-to-map(())")]
    [Arguments("element-to-map-plan(())")]
    public async Task TheFunctions_AreUnknownBeforeXPath40(string expression)
    {
        await Assert.That(Code(expression, XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(Code(expression, XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    private static string Run(string expression)
    {
        var compiled = Compile(expression, XPathVersion.V40, out var diagnostic)
            ?? throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(compiled.Evaluate(context));
    }

    private static string Code(string expression, XPathVersion version = XPathVersion.V40)
    {
        var compiled = Compile(expression, version, out var diagnostic);
        if (compiled is null)
        {
            return diagnostic.QName.LocalName;
        }

        using var context = new XPathEvaluationContext();
        try
        {
            _ = compiled.Evaluate(context);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    private static CompiledExpression? Compile(string expression, XPathVersion version, out XPathDiagnostic diagnostic)
    {
        if (!XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out diagnostic))
        {
            throw new InvalidOperationException($"The test expression does not parse: {diagnostic.Code}");
        }

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
            .WithNamespace("p", "urn:p")
            .Build();
        _ = ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out diagnostic
        );
        return compiled;
    }
}
