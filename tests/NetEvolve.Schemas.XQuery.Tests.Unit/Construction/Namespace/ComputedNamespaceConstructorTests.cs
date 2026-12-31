#pragma warning disable CA1716 // Folder-mandated namespace (NE0002) collides with the VB keyword
namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Namespace;

using static NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Namespace.NamespaceTestSupport;

/// <summary>The computed namespace constructor (XQuery 3.0, section 3.9.3.7): <c>namespace prefix { uri }</c> and <c>namespace { prefix } { uri }</c>.</summary>
public class ComputedNamespaceConstructorTests
{
    [Test]
    [Arguments("namespace p {\"urn:x\"}", "ns:p=urn:x")]
    [Arguments("namespace {\"p\"} {\"urn:x\"}", "ns:p=urn:x")]
    [Arguments("namespace {concat(\"a\", \"b\")} {concat(\"urn:\", \"x\")}", "ns:ab=urn:x")]
    [Arguments("namespace {\"\"} {\"urn:x\"}", "ns:=urn:x")]
    [Arguments(
        "namespace {\"xml\"} {\"http://www.w3.org/XML/1998/namespace\"}",
        "ns:xml=http://www.w3.org/XML/1998/namespace"
    )]
    [Arguments("namespace {xs:untypedAtomic(\"p\")} {xs:untypedAtomic(\"urn:x\")}", "ns:p=urn:x")]
    [Arguments("namespace namespace {\"urn:x\"}", "ns:namespace=urn:x")]
    public async Task Constructor_AsStandaloneNode_YieldsANamespaceNode(string query, string expected) =>
        await Assert.That(Eval(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("name(namespace p {\"urn:x\"})", "p")]
    [Arguments("string(namespace p {\"urn:x\"})", "urn:x")]
    [Arguments("count(namespace p {\"urn:x\"})", "1")]
    [Arguments("namespace p {\"urn:x\"} is namespace p {\"urn:x\"}", "false")]
    [Arguments("empty(namespace p {\"urn:x\"}/parent::node())", "true")]
    public async Task Constructor_AsStandaloneNode_HasThePropertiesOfANamespaceNode(string query, string expected) =>
        await Assert.That(Eval(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("string(namespace-uri-for-prefix(\"p\", element a { namespace p {\"urn:x\"} }))", "urn:x")]
    [Arguments("string(namespace-uri-for-prefix(\"p\", element a { namespace {\"p\"} {\"urn:x\"} }))", "urn:x")]
    [Arguments(
        "string(namespace-uri-for-prefix(\"q\", element a { namespace p {\"urn:x\"}, namespace q {\"urn:y\"} }))",
        "urn:y"
    )]
    [Arguments(
        "count(in-scope-prefixes(element a { namespace p {\"urn:x\"}, namespace q {\"urn:y\"} })[. = (\"p\", \"q\")])",
        "2"
    )]
    [Arguments(
        "string(namespace-uri-for-prefix(\"p\", element a { namespace p {\"urn:x\"}, attribute b {\"1\"} }))",
        "urn:x"
    )]
    [Arguments(
        "string(namespace-uri-for-prefix(\"p\", element a { namespace p {\"urn:x\"}, namespace p {\"urn:x\"} }))",
        "urn:x"
    )]
    [Arguments(
        "string(namespace-uri-for-prefix(\"p\", element a { element b { namespace p {\"urn:x\"} } }/b))",
        "urn:x"
    )]
    [Arguments("string(namespace-uri-for-prefix(\"p\", element a { namespace p {\"urn:x\"} }/element b {}))", "")]
    public async Task Constructor_InElementContent_BindsThePrefixOnTheElement(string query, string expected) =>
        await Assert.That(Eval(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("string(namespace-uri(element { QName(\"urn:x\", \"p:a\") } { namespace p {\"urn:x\"} }))", "urn:x")]
    [Arguments("string(namespace-uri(element { QName(\"urn:x\", \"p:a\") } { namespace q {\"urn:x\"} }))", "urn:x")]
    [Arguments("prefix-from-QName(node-name(element { QName(\"urn:x\", \"p:a\") } { namespace q {\"urn:x\"} }))", "p")]
    [Arguments(
        "string(namespace-uri-for-prefix(\"q\", element { QName(\"urn:x\", \"p:a\") } { namespace q {\"urn:x\"} }))",
        "urn:x"
    )]
    [Arguments(
        "string(namespace-uri-for-prefix(\"p\", element { QName(\"urn:x\", \"p:a\") } { attribute b {\"1\"} }))",
        "urn:x"
    )]
    public async Task Constructor_InElementContent_KeepsTheNamespaceFixUp(string query, string expected) =>
        await Assert.That(Eval(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("element a { namespace xml {\"http://www.w3.org/XML/1998/namespace\"} }", "<a/>")]
    [Arguments(
        "element a { attribute xml:space {\"preserve\"}, namespace xml {\"http://www.w3.org/XML/1998/namespace\"}, element b {} }",
        "<a xml:space=\"preserve\"><b/></a>"
    )]
    [Arguments(
        "<a xml:space=\"preserve\">{ namespace xml {\"http://www.w3.org/XML/1998/namespace\"} }</a>",
        "<a xml:space=\"preserve\"/>"
    )]
    public async Task Constructor_ForThePrefixXml_AddsNoDeclaration(string query, string expected) =>
        await Assert.That(Eval("serialize(" + query + ")")).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Constructor_ForThePrefixXml_KeepsOneInScopePrefix() =>
        await Assert
            .That(
                Eval("count(in-scope-prefixes(element a { namespace xml {\"http://www.w3.org/XML/1998/namespace\"} }))")
            )
            .IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments("namespace xmlns {\"urn:x\"}", "XQDY0101")]
    [Arguments("namespace {\"xmlns\"} {\"urn:x\"}", "XQDY0101")]
    [Arguments("namespace xml {\"urn:x\"}", "XQDY0101")]
    [Arguments("namespace p {\"http://www.w3.org/XML/1998/namespace\"}", "XQDY0101")]
    [Arguments("namespace p {\"http://www.w3.org/2000/xmlns/\"}", "XQDY0101")]
    [Arguments("namespace p {\"\"}", "XQDY0101")]
    [Arguments("namespace p {()}", "XQDY0101")]
    [Arguments("namespace {\"\"} {\"http://www.w3.org/2000/xmlns/\"}", "XQDY0101")]
    public async Task Constructor_WithAReservedBinding_RaisesXQDY0101(string query, string code) =>
        await Assert.That(Eval(query)).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("element a { namespace p {\"urn:x\"}, namespace p {\"urn:y\"} }")]
    [Arguments("element a { namespace {\"\"} {\"urn:d\"} }")]
    [Arguments("<a>{ namespace {\"\"} {\"urn:d\"} }</a>")]
    [Arguments("<a xmlns:p=\"urn:x\">{ namespace p {\"urn:y\"} }</a>")]
    [Arguments("<a xmlns=\"urn:x\">{ namespace {\"\"} {\"urn:y\"} }</a>")]
    public async Task Constructor_WithConflictingBindings_RaisesXQDY0102(string query) =>
        await Assert.That(Eval(query)).IsEqualTo((string.Empty, "XQDY0102"));

    [Test]
    [Arguments(
        "for $e in element { QName(\"urn:a\", \"p:e\") } { namespace p {\"urn:b\"} } return (prefix-from-QName(node-name($e)) ne \"p\", string(namespace-uri($e)), string(namespace-uri-for-prefix(\"p\", $e)))",
        "true urn:a urn:b"
    )]
    public async Task Constructor_ConflictingWithTheElementPrefix_RenamesTheElementPrefix(
        string query,
        string expected
    ) => await Assert.That(Eval(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("element a { \"t\", namespace p {\"urn:x\"} }", "XQTY0024")]
    [Arguments("element a { element b {}, namespace p {\"urn:x\"} }", "XQTY0024")]
    [Arguments("element a { comment {\"c\"}, namespace p {\"urn:x\"} }", "XQTY0024")]
    public async Task Constructor_AfterOtherContent_RaisesXQTY0024(string query, string code) =>
        await Assert.That(Eval(query)).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("namespace {\"1a\"} {\"urn:x\"}", "XQDY0074")]
    [Arguments("namespace {\"p:q\"} {\"urn:x\"}", "XQDY0074")]
    [Arguments("namespace {(\"a\", \"b\")} {\"urn:x\"}", "XPTY0004")]
    [Arguments("namespace p {(\"urn:\", \"x\")}", "XPTY0004")]
    [Arguments("namespace {1} {\"urn:x\"}", "XPTY0004")]
    [Arguments("namespace {QName(\"urn:x\", \"p\")} {\"urn:x\"}", "XPTY0004")]
    public async Task Constructor_WithAnInvalidPrefix_RaisesTheNameError(string query, string code) =>
        await Assert.That(Eval(query)).IsEqualTo((string.Empty, code));

    [Test]
    public async Task Constructor_WithAnEmptyPrefixSequence_BindsTheDefaultNamespace() =>
        await Assert
            .That(Eval("for $n in namespace {()} {\"urn:x\"} return (name($n) eq \"\", string($n))"))
            .IsEqualTo(("true urn:x", string.Empty));

    [Test]
    [Arguments("namespace {\"p\"}")]
    [Arguments("namespace p")]
    [Arguments("namespace p:q {\"urn:x\"}")]
    [Arguments("namespace {\"p\"} {}")]
    public async Task Constructor_WithoutAUriExpression_IsASyntaxError(string query) =>
        await Assert.That(Eval(query)).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    [Arguments("namespace p {\"urn:x\"}")]
    [Arguments("element a { namespace p {\"urn:x\"} }")]
    public async Task Constructor_UnderVersion10_IsNotAvailable(string query)
    {
        var compiled = NetEvolve.Schemas.XQuery.Compilation.XQueryCompiler.TryCompile(query);

        await Assert.That(compiled.Success).IsFalse();
    }
}
