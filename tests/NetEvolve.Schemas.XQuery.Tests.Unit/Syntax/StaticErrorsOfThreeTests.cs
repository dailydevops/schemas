namespace NetEvolve.Schemas.XQuery.Tests.Unit.Syntax;

using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;

/// <summary>
/// The static errors that XQuery 3.0 and 3.1 add or change: reserved function names in a declaration, the end tag of a direct element
/// constructor, names in no namespace for pragmas and options, and annotations in the namespaces of maps and arrays.
/// </summary>
public class StaticErrorsOfThreeTests
{
    private const string LocalFunctions =
        "declare default function namespace \"http://www.w3.org/2005/xquery-local-functions\"; ";

    private static string CodeOf(string query, XQueryVersion version)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: version);
        return compiled.Success ? string.Empty : compiled.Diagnostic.Code;
    }

    [Test]
    [Arguments("attribute")]
    [Arguments("comment")]
    [Arguments("document-node")]
    [Arguments("element")]
    [Arguments("empty-sequence")]
    [Arguments("function")]
    [Arguments("if")]
    [Arguments("item")]
    [Arguments("namespace-node")]
    [Arguments("node")]
    [Arguments("processing-instruction")]
    [Arguments("schema-attribute")]
    [Arguments("schema-element")]
    [Arguments("switch")]
    [Arguments("text")]
    [Arguments("typeswitch")]
    public async Task FunctionDeclaration_UnprefixedReservedName_IsXPST0003InThreeAndLater(string name)
    {
        var query = $"{LocalFunctions}declare function {name}() {{ fn:true() }}; local:{name}()";

        await Assert.That(CodeOf(query, XQueryVersion.V30)).IsEqualTo("XPST0003");
        await Assert.That(CodeOf(query, XQueryVersion.V31)).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("map")]
    [Arguments("array")]
    public async Task FunctionDeclaration_UnprefixedMapAndArray_AreReservedInThreeOne(string name)
    {
        var query = $"{LocalFunctions}declare function {name}() {{ fn:true() }}; 1";

        await Assert.That(CodeOf(query, XQueryVersion.V31)).IsEqualTo("XPST0003");
        await Assert.That(CodeOf(query, XQueryVersion.V30)).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("attribute")]
    [Arguments("typeswitch")]
    [Arguments("if")]
    public async Task FunctionDeclaration_UnprefixedReservedName_IsAcceptedInOnePointZero(string name)
    {
        var query = $"{LocalFunctions}declare function {name}() {{ fn:true() }}; local:{name}()";

        await Assert.That(CodeOf(query, XQueryVersion.V10)).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("declare function local:attribute() { 1 }; local:attribute()")]
    [Arguments("declare function local:if() { 1 }; local:if()")]
    [Arguments("declare function Q{http://www.w3.org/2005/xquery-local-functions}node() { 1 }; 1")]
    [Arguments("declare function local:map() { 1 }; local:map()")]
    public async Task FunctionDeclaration_ReservedLocalNameWithAPrefix_IsAccepted(string query) =>
        await Assert.That(CodeOf(query, XQueryVersion.V31)).IsEqualTo(string.Empty);

    [Test]
    [Arguments("<elem></elemother>")]
    [Arguments("<foo:elem xmlns:foo=\"urn:a\" xmlns:bar=\"urn:a\"></bar:elem>")]
    [Arguments("<f><c></f></c>")]
    [Arguments("<a b=\"1\"><c/></d>")]
    public async Task DirectElement_MismatchedEndTag_IsXQST0118InThreeAndLater(string query)
    {
        await Assert.That(CodeOf(query, XQueryVersion.V30)).IsEqualTo("XQST0118");
        await Assert.That(CodeOf(query, XQueryVersion.V31)).IsEqualTo("XQST0118");
    }

    [Test]
    public async Task DirectElement_MismatchedEndTag_KeepsXPST0003InOnePointZero() =>
        await Assert.That(CodeOf("<elem></elemother>", XQueryVersion.V10)).IsEqualTo("XPST0003");

    [Test]
    [Arguments("<elem></elem")]
    [Arguments("<elem>")]
    [Arguments("<elem></ elem>")]
    public async Task DirectElement_MalformedEndTag_StaysXPST0003(string query) =>
        await Assert.That(CodeOf(query, XQueryVersion.V31)).IsEqualTo("XPST0003");

    [Test]
    [Arguments("(#Q{}unprefixed-pragma #) { false() }")]
    [Arguments("(#Q{}unprefixed-pragma #) (#Q{}another-unprefixed-pragma #) { false() }")]
    [Arguments("(#Q{}unprefixed-pragma #) (#Q{http://www.example.org/}prefixed-pragma #) { false() }")]
    [Arguments("(#name content #) {1}")]
    [Arguments("(# name #) { 1 }")]
    public async Task Pragma_WithAnUnprefixedOrEmptyUriName_IsIgnoredInThreeOne(string query) =>
        await Assert.That(CodeOf(query, XQueryVersion.V31)).IsEqualTo(string.Empty);

    [Test]
    [Arguments("(#Q{}unprefixed-pragma #) { false() }", XQueryVersion.V30)]
    [Arguments("(#name content #) {1}", XQueryVersion.V30)]
    [Arguments("(#name content #) {1}", XQueryVersion.V10)]
    public async Task Pragma_WithAnUnprefixedName_IsXPST0081BeforeThreeOne(string query, XQueryVersion version) =>
        await Assert.That(CodeOf(query, version)).IsEqualTo("XPST0081");

    [Test]
    [Arguments("(# nope:x #) { 1 }")]
    [Arguments("declare namespace empty = \"\"; (# empty:x #) { 1 }")]
    public async Task Pragma_WithAnUnboundPrefix_StaysXPST0081InThreeOne(string query) =>
        await Assert.That(CodeOf(query, XQueryVersion.V31)).IsEqualTo("XPST0081");

    [Test]
    [Arguments("declare option myopt \"option value\"; true()")]
    [Arguments("declare option Q{}myopt \"option value\"; true()")]
    public async Task OptionDeclaration_WithAnUnprefixedName_IsAcceptedInThreeAndLater(string query)
    {
        await Assert.That(CodeOf(query, XQueryVersion.V30)).IsEqualTo(string.Empty);
        await Assert.That(CodeOf(query, XQueryVersion.V31)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task OptionDeclaration_WithAnUnprefixedName_IsXPST0081InOnePointZero() =>
        await Assert.That(CodeOf("declare option myopt \"v\"; true()", XQueryVersion.V10)).IsEqualTo("XPST0081");

    [Test]
    [Arguments("declare option nope:opt \"v\"; true()")]
    public async Task OptionDeclaration_WithAnUnboundPrefix_StaysXPST0081(string query) =>
        await Assert.That(CodeOf(query, XQueryVersion.V31)).IsEqualTo("XPST0081");

    [Test]
    [Arguments("array", "http://www.w3.org/2005/xpath-functions/array")]
    [Arguments("map", "http://www.w3.org/2005/xpath-functions/map")]
    public async Task Annotation_InTheNamespaceOfMapsOrArrays_IsXQST0045InThreeOne(string prefix, string namespaceName)
    {
        var query =
            $"declare namespace {prefix} = \"{namespaceName}\"; declare %{prefix}:x function local:foo() {{ \"bar\" }}; local:foo()";

        await Assert.That(CodeOf(query, XQueryVersion.V31)).IsEqualTo("XQST0045");
    }

    [Test]
    public async Task Annotation_InTheNamespaceOfArrays_IsNotReservedInThreeZero()
    {
        const string Query =
            "declare namespace array = \"http://www.w3.org/2005/xpath-functions/array\"; declare %array:x function local:foo() { \"bar\" }; local:foo()";

        await Assert.That(CodeOf(Query, XQueryVersion.V30)).IsEqualTo(string.Empty);
    }
}
