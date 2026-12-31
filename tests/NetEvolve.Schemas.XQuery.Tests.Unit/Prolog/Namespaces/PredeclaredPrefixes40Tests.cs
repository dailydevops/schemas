namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Namespaces;

using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>XQuery 4.0 predeclares the prefixes <c>xq</c> and <c>output</c> in the static context; the lower versions do not.</summary>
public class PredeclaredPrefixes40Tests
{
    private const string OutputNamespace = "http://www.w3.org/2010/xslt-xquery-serialization";
    private const string XQueryNamespace = "http://www.w3.org/2012/xquery";

    [Test]
    [Arguments("string(namespace-uri-from-QName(xs:QName('output:indent')))", OutputNamespace)]
    [Arguments("string(namespace-uri-from-QName(xs:QName('xq:public')))", XQueryNamespace)]
    [Arguments(
        "string-join((<output:x/>, <err:y/>) ! namespace-uri(), ' ')",
        $"{OutputNamespace} http://www.w3.org/2005/xqt-errors"
    )]
    [Arguments("string(<xq:x/> ! namespace-uri())", XQueryNamespace)]
    [Arguments("declare option output:method 'text'; string(<x>X</x>)", "X")]
    [Arguments("declare %xq:public function local:f() { 1 }; string(local:f())", "1")]
    public async Task PredeclaredPrefix_UnderVersion40_IsBound(string query, string value) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("string(namespace-uri-from-QName(xs:QName('output:indent')))", XQueryVersion.V31, "FONS0004")]
    [Arguments("string(namespace-uri-from-QName(xs:QName('xq:public')))", XQueryVersion.V31, "FONS0004")]
    [Arguments("string(<output:x/> ! namespace-uri())", XQueryVersion.V31, "XPST0081")]
    [Arguments("string(<xq:x/> ! namespace-uri())", XQueryVersion.V30, "XPST0081")]
    [Arguments("declare option output:method 'text'; 1", XQueryVersion.V31, "XPST0081")]
    [Arguments("declare option output:method 'text'; 1", XQueryVersion.V10, "XPST0081")]
    public async Task PredeclaredPrefix_UnderLowerVersions_IsNotBound(
        string query,
        XQueryVersion version,
        string code
    ) => await Assert.That(RunAt(query, version).Code).IsEqualTo(code);

    [Test]
    [Arguments(
        "declare namespace output = 'urn:mine'; string(namespace-uri-from-QName(xs:QName('output:a')))",
        "urn:mine"
    )]
    [Arguments("declare namespace xq = 'urn:mine'; string(namespace-uri-from-QName(xs:QName('xq:a')))", "urn:mine")]
    public async Task PrologDeclaration_ReplacesPredeclaredPrefix_UnderVersion40(string query, string value) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));
}
