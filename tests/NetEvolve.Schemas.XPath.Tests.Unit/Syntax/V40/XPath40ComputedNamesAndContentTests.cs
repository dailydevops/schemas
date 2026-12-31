namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>
/// The names and the content of the computed constructors of XPath 4.0 (section 4.12): a name given as <c>xs:anyURI</c> or as a string in the form
/// <c>Q{uri}local</c>, the prefix of an attribute in a namespace, a default namespace on an element in no namespace, and the arrays and JNodes of the
/// content sequence.
/// </summary>
public class XPath40ComputedNamesAndContentTests
{
    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .WithNamespace("p", "urn:p")
        .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
        .Build();

    // The local name, then the namespace, of the constructed element or attribute.
    private static string Describe(string constructor) =>
        $"let $n := ({constructor}) return string-join((local-name($n), string(namespace-uri($n))), '|')";

    [Test]
    [Arguments("element { 'Q{urn:x}e' } { }", "string:e|urn:x")]
    [Arguments("attribute { 'Q{urn:x}a' } { }", "string:a|urn:x")]
    [Arguments("element { 'Q{}e' } { }", "string:e|")]
    [Arguments("attribute { 'Q{}a' } { }", "string:a|")]
    [Arguments("element { ' Q{ }x ' } { }", "string:x|")]
    [Arguments("attribute { ' Q{ }x ' } { }", "string:x|")]
    [Arguments("element { ' Q{ _   _ }x ' } { }", "string:x|_ _")]
    [Arguments("attribute { ' Q{ _   _ }x ' } { }", "string:x|_ _")]
    [Arguments("element { 'Q{urn:x}' || 'e' } { }", "string:e|urn:x")]
    [Arguments("element { 'Q{urn:x}q:e' } { }", "string:e|urn:x")]
    [Arguments("element { xs:untypedAtomic('Q{urn:x}e') } { }", "string:e|urn:x")]
    public async Task Constructor_WithABracedName_AsAString_UsesTheNamespaceOfTheName(
        string constructor,
        string expected
    ) => await Assert.That(Run(Describe(constructor))).IsEqualTo(expected);

    [Test]
    public async Task Element_WithABracedPrefixedName_KeepsThePrefix() =>
        await Assert
            .That(Run("string(prefix-from-QName(node-name(element { 'Q{urn:x}q:e' } { })))"))
            .IsEqualTo("string:q");

    [Test]
    [Arguments("element { 'Q{urn:a}' } { }")]
    [Arguments("element { 'Q{urn:a}1x' } { }")]
    [Arguments("element { 'Q{urn:a' } { }")]
    [Arguments("element { 'Q{a{b}x' } { }")]
    [Arguments("element { 'Q{urn:a}x}' } { }")]
    [Arguments("element { 'q{urn:a}x' } { }")]
    [Arguments("attribute { 'Q{urn:a}' } { }")]
    [Arguments("attribute { 'Q{urn:a}x y' } { }")]
    public async Task Constructor_WithAMalformedBracedName_IsXQDY0074(string expression) =>
        await Assert.That(RunError(expression)).IsEqualTo("XQDY0074");

    [Test]
    [Arguments("name(element { xs:anyURI('abc') } { })", "string:abc")]
    [Arguments("name(attribute { xs:anyURI('def') } { })", "string:def")]
    [Arguments("name(processing-instruction { xs:anyURI('pi') } { })", "string:pi")]
    [Arguments(
        "name(processing-instruction { ('pi'[current-date() lt xs:date('1900-01-01')], xs:anyURI('pi')) } { 'text' })",
        "string:pi"
    )]
    [Arguments("string(element { xs:anyURI('abc') } { attribute { xs:anyURI('def') } { 12 } }/@def)", "string:12")]
    public async Task Constructor_WithANameOfTypeAnyUri_UsesTheValueAsTheName(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments(
        "string(prefix-from-QName(node-name(attribute { QName('http://www.w3.org/XML/1998/namespace', 'attr') } { })))",
        "string:xml"
    )]
    [Arguments(
        "string(namespace-uri(attribute { QName('http://www.w3.org/XML/1998/namespace', 'attr') } { }))",
        "string:http://www.w3.org/XML/1998/namespace"
    )]
    [Arguments(
        "string-length(prefix-from-QName(node-name(attribute { QName('http://example.com/', 'attr') } { () }))) > 0",
        "boolean:True"
    )]
    [Arguments(
        "string(namespace-uri(attribute { QName('http://example.com/', 'attr') } { () }))",
        "string:http://example.com/"
    )]
    [Arguments(
        "string-length(prefix-from-QName(node-name(attribute { 'Q{http://example.com/}attr' } { }))) > 0",
        "boolean:True"
    )]
    public async Task Attribute_InANamespace_WithoutAPrefix_ReceivesAPrefix(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("attribute { QName('http://www.w3.org/2000/xmlns/', 'x') } { }")]
    [Arguments("attribute { QName('urn:x', 'xml:a') } { }")]
    [Arguments("attribute { QName('http://www.w3.org/XML/1998/namespace', 'p:a') } { }")]
    public async Task Attribute_WithAReservedPrefixOrNamespace_IsXQDY0044(string expression) =>
        await Assert.That(RunError(expression)).IsEqualTo("XQDY0044");

    [Test]
    [Arguments("element { 'e' } { namespace { '' } { 'urn:u' } }")]
    [Arguments("element Q{}e { namespace { '' } { 'urn:u' } }")]
    [Arguments("element { 'Q{}e' } { namespace { '' } { 'urn:u' } }")]
    [Arguments("element Q{urn:other}e { namespace { '' } { 'urn:u' } }")]
    public async Task Element_WithADefaultNamespaceThatDiffersFromItsOwn_IsXQDY0102(string expression) =>
        await Assert.That(RunError(expression)).IsEqualTo("XQDY0102");

    [Test]
    [Arguments("count(namespace { '' } { 'urn:u' })", "integer:1")]
    [Arguments("string(element Q{urn:u}e { namespace { '' } { 'urn:u' } }/namespace::*[name() = ''])", "string:urn:u")]
    [Arguments("count(element p:e { namespace { 'p' } { 'urn:p' } })", "integer:1")]
    public async Task Namespace_WithAnEmptyPrefix_IsAllowedWhereItDoesNotConflict(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("string(element e { ['a', 'b', 'c'] })", "string:a b c")]
    [Arguments("string(element e { 'x', ['y', 'z'], 'w' })", "string:x y z w")]
    [Arguments("string(element e { [['a', 'b'], 'c'] })", "string:a b c")]
    [Arguments("count(element e { [] }/node())", "integer:0")]
    [Arguments("count(element e { [[], []] }/node())", "integer:0")]
    [Arguments("count(element e { [element a { }, element b { }] }/*)", "integer:2")]
    [Arguments("string(element e { [element a { 1 }, 'xyz', [text { 'A' }, text { 'B' }]] })", "string:1xyzAB")]
    [Arguments("string(element e { [(1, 2), 3] })", "string:1 2 3")]
    [Arguments("string(document { ['a', 'b'] })", "string:a b")]
    [Arguments("let $x := [['a', 'b', 'c']]/* return string(element e { $x })", "string:a b c")]
    public async Task Element_WithAnArrayInTheContent_FlattensTheArray(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("element e { map { } }")]
    [Arguments("element e { ['a', map { 'k': 1 }] }")]
    [Arguments("element e { true#0 }")]
    [Arguments("document { ['a', true#0] }")]
    public async Task Element_WithAFunctionItemInTheContent_IsXQTY0105(string expression) =>
        await Assert.That(RunError(expression)).IsEqualTo("XQTY0105");

    [Test]
    [Arguments("string(document { [ parse-xml('<b/>')/b ]/1 }/b/name())", "string:b")]
    [Arguments("count(document { [ parse-xml('<b/>')/b ]/1 }/b)", "integer:1")]
    [Arguments("string(element a { { 'x': 'y' }/x })", "string:y")]
    [Arguments("count(element a { [ parse-xml('<b/>')/b ]/1 }/b)", "integer:1")]
    [Arguments("string(element a { [ [ 1, 2 ] ]/1, 3 })", "string:1 2 3")]
    [Arguments("string(element a { { 'x': (1, 2) }/x })", "string:1 2")]
    public async Task Constructor_WithAJNodeInTheContent_UsesItsValue(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("element a { { 'x': { 'y': 1 } }/x }")]
    public async Task Element_WithAJNodeOfAMap_IsXQTY0105(string expression) =>
        await Assert.That(RunError(expression)).IsEqualTo("XQTY0105");

    // The references of a braced URI literal are a feature of XQuery: XPath keeps the text of the braces as it is.
    [Test]
    [Arguments("Q{a&#x20;b}x", "NamespaceUri=a&#x20;b>", XPathVersion.V31)]
    [Arguments("Q{a&#x20;b}x", "NamespaceUri=a&#x20;b>", XPathVersion.V40)]
    [Arguments("/Q{a&amp;b}x", "NamespaceUri=a&amp;b>", XPathVersion.V31)]
    public async Task Parse_BracedUriWithAReference_InXPath_KeepsTheText(
        string text,
        string expected,
        XPathVersion version
    ) => await Assert.That(Tree(text, version)).Contains(expected);

    private static string Run(string expression)
    {
        var compiled = Compile(expression);
        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(compiled.Evaluate(context));
    }

    private static string RunError(string expression)
    {
        try
        {
            var compiled = Compile(expression);
            using var context = new XPathEvaluationContext();
            _ = compiled.Evaluate(context);
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.QName.LocalName;
        }

        return "none";
    }

    private static CompiledExpression Compile(string expression)
    {
        _ = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out _);
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                Statics,
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out var compiled,
                out var diagnostic
            )
        )
        {
            throw new XPathException(diagnostic);
        }

        return compiled!;
    }
}
