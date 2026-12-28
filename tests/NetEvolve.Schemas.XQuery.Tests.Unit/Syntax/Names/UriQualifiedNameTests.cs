namespace NetEvolve.Schemas.XQuery.Tests.Unit.Syntax.Names;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>A <c>Q{uri}local</c> name is read wherever the XQuery package reads a name itself (XQuery 3.0, grammar production <c>EQName</c>).</summary>
public class UriQualifiedNameTests
{
    private static (string Value, string Code) Run30(string query)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V30);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    [Test]
    [Arguments("declare function Q{urn:f}twice($x) { $x * 2 }; Q{urn:f}twice(4)", "8")]
    [Arguments("declare function Q{ urn:f }twice($x) { $x * 2 }; Q{urn:f}twice(4)", "8")]
    [Arguments("declare namespace f = \"urn:f\"; declare function Q{urn:f}twice($x) { $x * 2 }; f:twice(4)", "8")]
    [Arguments("declare namespace f = \"urn:f\"; declare function f:twice($x) { $x * 2 }; Q{urn:f}twice(4)", "8")]
    [Arguments("declare function Q{urn:f}for($x) { $x }; Q{urn:f}for(3)", "3")]
    [Arguments("declare function Q{urn:f}add($x, $Q{urn:p}y) { $x + $Q{urn:p}y }; Q{urn:f}add(1, 2)", "3")]
    public async Task DeclaredFunctionName_UriQualified_IsReadUnderThree(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare function Q{http://www.w3.org/2001/XMLSchema}f() { 1 }; 1", "XQST0045")]
    [Arguments("declare function Q{http://www.w3.org/XML/1998/namespace}f() { 1 }; 1", "XQST0045")]
    [Arguments("declare function Q{http://www.w3.org/2005/xpath-functions}f() { 1 }; 1", "XQST0045")]
    [Arguments("declare function Q{}f() { 1 }; 1", "XQST0060")]
    [Arguments("declare function Q{urn:f}f() { 1 }; declare function Q{urn:f}f() { 2 }; 1", "XQST0034")]
    [Arguments("declare function Q{urn:f}f { 1 }; 1", "XPST0003")]
    [Arguments("declare function Q{urn:f}() { 1 }; 1", "XPST0003")]
    [Arguments("declare function Q{urn:f}a:b() { 1 }; 1", "XPST0003")]
    [Arguments("declare function Q{urn:f}f( { 1 }; 1", "XPST0003")]
    [Arguments("declare function Q{urn:f f() { 1 }; 1", "XPST0003")]
    public async Task DeclaredFunctionName_UriQualified_RaisesTheStaticError(string query, string code) =>
        await Assert.That(Run30(query).Code).IsEqualTo(code);

    [Test]
    [Arguments("declare variable $Q{urn:v}x := 5; $Q{urn:v}x", "5")]
    [Arguments("declare namespace v = \"urn:v\"; declare variable $Q{urn:v}x := 5; $v:x", "5")]
    [Arguments("declare variable $Q{urn:v}x external; 1", "1")]
    public async Task DeclaredVariableName_UriQualified_IsReadUnderThree(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare option Q{urn:o}name \"v\"; 1", "1")]
    [Arguments("declare default element namespace \"urn:e\"; declare option Q{urn:o}name \"v\"; 2", "2")]
    [Arguments(
        "declare option Q{http://www.w3.org/2010/xslt-xquery-serialization}indent \"yes\"; declare option Q{ urn:o }m \"v\"; 3",
        "3"
    )]
    public async Task DeclaredOptionName_UriQualified_IsReadUnderThree(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare option Q{}name \"v\"; 1", "XPST0081")]
    [Arguments("declare option Q{urn:o}a:b \"v\"; 1", "XPST0003")]
    [Arguments("declare option Q{urn:o} name \"v\"; 1", "XPST0003")]
    [Arguments("declare option Q{urn:o}name; 1", "XPST0003")]
    [Arguments("declare option Q{urn:o}name \"v\" 1", "XPST0003")]
    public async Task DeclaredOptionName_UriQualified_RaisesTheStaticError(string query, string code) =>
        await Assert.That(Run30(query).Code).IsEqualTo(code);

    [Test]
    [Arguments("(# Q{urn:p}name #) { 1 + 2 }", "3")]
    [Arguments("(#Q{urn:p}name content with } inside#){ 4 }", "4")]
    [Arguments("(# Q{ urn:p }name content #) (# a:b #) { 5 }", "XPST0081")]
    [Arguments("(# Q{urn:p}name #) { (# Q{urn:q}other x #) { 6 } }", "6")]
    public async Task PragmaName_UriQualified_IsReadUnderThree(string query, string expected)
    {
        var (value, code) = Run30(query);
        await Assert.That(code.Length == 0 ? value : code).IsEqualTo(expected);
    }

    [Test]
    [Arguments("(# Q{}name #) { 1 }", "XPST0081")]
    [Arguments("(# Q{urn:p} #) { 1 }", "XPST0003")]
    [Arguments("(# Q{urn:p}a:b #) { 1 }", "XPST0003")]
    [Arguments("(# Q{urn:p}name{ 1 }", "XPST0003")]
    [Arguments("(# Q{urn:p name #) { 1 }", "XPST0003")]
    [Arguments("(# Q{urn:p}name #) { }", "XQST0079")]
    public async Task PragmaName_UriQualified_RaisesTheStaticError(string query, string code) =>
        await Assert.That(Run30(query).Code).IsEqualTo(code);

    [Test]
    [Arguments("string(namespace-uri(element Q{urn:e}a { 1 }))", "urn:e")]
    [Arguments("local-name(element Q{urn:e}a { 1 })", "a")]
    [Arguments("string(namespace-uri(attribute Q{urn:e}a { 1 }))", "urn:e")]
    [Arguments("local-name(attribute Q{ urn:e }a { 1 })", "a")]
    [Arguments("string(namespace-uri(element Q{}a { 1 }))", "")]
    [Arguments("declare default element namespace \"urn:d\"; string(namespace-uri(element Q{}a { 1 }))", "")]
    [Arguments("declare default element namespace \"urn:d\"; string(namespace-uri(element a { 1 }))", "urn:d")]
    [Arguments("declare namespace p = \"urn:e\"; name(element Q{urn:e}a { 1 })", "a")]
    [Arguments("string(element Q{urn:e}for { 1 })", "1")]
    [Arguments("count(element Q{urn:e}a {})", "1")]
    public async Task ComputedConstructorName_UriQualified_IsReadUnderThree(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("processing-instruction Q{urn:e}target { 1 }", "XPST0003")]
    [Arguments("element Q{urn:e}a:b { 1 }", "XPST0003")]
    [Arguments("element Q{urn:e a { 1 }", "XPST0003")]
    [Arguments("element Q{urn:e}a", "XPST0003")]
    [Arguments("attribute Q{urn:e} a { 1 }", "XPST0003")]
    public async Task ComputedConstructorName_UriQualified_RaisesTheStaticError(string query, string code) =>
        await Assert.That(Run30(query).Code).IsEqualTo(code);

    [Test]
    [Arguments("declare function Q{urn:f}twice($x) { $x * 2 }; 1")]
    [Arguments("declare option Q{urn:o}name \"v\"; 1")]
    [Arguments("(# Q{urn:p}name #) { 1 }")]
    [Arguments("element Q{urn:e}a { 1 }")]
    [Arguments("attribute Q{urn:e}a { 1 }")]
    [Arguments("declare variable $Q{urn:v}x := 5; 1")]
    public async Task UriQualifiedName_UnderOnePointZero_IsXPST0003(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");
}
