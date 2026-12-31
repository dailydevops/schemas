namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

/// <summary>
/// The coercion of a JNode (XPath 4.0, Coercion Rules; qt4cg/qtspecs commit f0c99407, 2026-12-15) in the function position of a dynamic call and in the
/// <c>xnode()</c> parameter of a built-in function, on synthetic maps, arrays, and XML.
/// </summary>
public class JNodeCallCoercionTests
{
    private const string Functions = "map { 'c': ceiling#1, 'a': abs#1 }";
    private const string Element = "[ parse-xml('<p:a xmlns:p=\"urn:x\"/>')/* ]/1";

    // The string values of the result, separated by a space.
    private static string Run(string expression)
    {
        var query = $"string-join(({expression}) ! string(.), ' ')";
        if (!XPathParser.TryParse(query.AsSpan(), XPathVersion.V40, out var syntax, out var diagnostic))
        {
            return diagnostic.QName.LocalName;
        }

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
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
            return diagnostic.QName.LocalName;
        }

        using var context = new XPathEvaluationContext();
        try
        {
            return Delta3Harness.Show(compiled!.Evaluate(context));
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    [Test]
    [Arguments("([ceiling#1, abs#1] / 2)(-1.3)", "1.3")]
    [Arguments("(" + Functions + " // 'c')(1.3)", "2")]
    [Arguments("(" + Functions + "[1] // 'a')(-2)", "2")]
    [Arguments(Functions + "//* ! .(-1.5)", "-1 1.5")]
    // A map and an array are functions, so a JNode that holds one is called too.
    [Arguments("({ 'm': { 'k': 7 } } / m)('k')", "7")]
    [Arguments("({ 'm': [ 8 ] } / m)(1)", "8")]
    // Partial application and keyword arguments read the function the same way.
    [Arguments("let $f := ([concat#2] / 1)('a', ?) return $f('b')", "ab")]
    [Arguments("([ function($x) { $x } ] / 1)(x := 3)", "3")]
    // A JNode whose value is no function item is still no function.
    [Arguments("({ 'm': 1 } / m)(1)", "XPTY0004")]
    public async Task DynamicCall_OnJNode_CallsTheFunctionOfItsValue(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo(expected);

    [Test]
    [Arguments("name(" + Element + ")", "p:a")]
    [Arguments("local-name(" + Element + ")", "a")]
    [Arguments("namespace-uri(" + Element + ")", "urn:x")]
    [Arguments("local-name-from-QName(node-name(" + Element + "))", "a")]
    [Arguments(Element + " ! name()", "p:a")]
    [Arguments(Element + " ! local-name()", "a")]
    [Arguments("name#1(" + Element + ")", "p:a")]
    [Arguments("name(?)(" + Element + ")", "p:a")]
    [Arguments("in-scope-prefixes(" + Element + ") = 'p'", "true")]
    [Arguments("name({ 'e': () } / e)", "")]
    [Arguments("name({ 'e': 1 } / e)", "XPTY0004")]
    [Arguments("name([ (parse-xml('<a/>')/a, parse-xml('<b/>')/b) ]/1)", "XPTY0004")]
    public async Task XNodeParameter_OnJNode_ReadsTheNodeOfItsValue(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo(expected);

    [Test]
    // fn:root and fn:path take node()?, so a context JNode stays a JNode, also when it holds an XNode.
    [Arguments("let $j := " + Element + " return $j ! (root() is root($j))", "true")]
    [Arguments(Element + " ! (path() eq path(" + Element + "))", "true")]
    [Arguments(Element + " ! (root() instance of jnode())", "true")]
    public async Task NodeFunction_OnContextJNode_ReadsTheJNode(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo(expected);

    [Test]
    // These parameters are node() (a JNode matches it), so the JNode is not replaced by the node it holds: the id is the one of a JNode, and the JNode has no child.
    [Arguments("generate-id(" + Element + ") => starts-with('j')", "true")]
    [Arguments("has-children(" + Element + ")", "false")]
    public async Task NodeParameter_OnJNode_IsNotReplacedByItsValue(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo(expected);

    [Test]
    // QT4 PathExpr-J-469: declared types on let bindings from JNodes.
    [Arguments("let $d as xs:double := { 'a': 1 }/a return $d instance of xs:double", "true")]
    [Arguments("let $p as xs:positiveInteger := { 'a': 1 }/a return $p instance of xs:positiveInteger", "true")]
    [Arguments("let $s as xs:string := { 'a': xs:untypedAtomic('x') }/a return $s instance of xs:string", "true")]
    public async Task LetType_OnJNode_CoercesTheValue(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo(expected);

    [Test]
    // Relabeling (XPath 4.0, Coercion Rules): a value within the value space of a derived type takes that type; nothing is cast, truncated, or trimmed.
    [Arguments("function($x as xs:positiveInteger) { $x instance of xs:positiveInteger }(3)", "true")]
    [Arguments("function($x as xs:positiveInteger*) { $x[2] instance of xs:positiveInteger }((1, 2))", "true")]
    [Arguments("function($x as xs:unsignedByte) { $x instance of xs:unsignedByte }(3.0)", "true")]
    [Arguments("function($x as xs:NCName) { $x instance of xs:NCName }('a')", "true")]
    [Arguments("function($x as xs:positiveInteger) { $x }(-3)", "XPTY0004")]
    [Arguments("function($x as xs:integer) { $x }(10.5)", "XPTY0004")]
    [Arguments("function($x as xs:positiveInteger) { $x }('3')", "XPTY0004")]
    [Arguments("function($x as xs:NCName) { $x }(' a ')", "XPTY0004")]
    public async Task DerivedType_RelabelsOnlyAValueOfItsValueSpace(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo(expected);
}
