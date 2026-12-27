namespace NetEvolve.Schemas.XQuery.Tests.Unit;

using System.Threading.Tasks;
using NetEvolve.Schemas.XQuery.Compilation;

public sealed class UnknownNodeTypeNameTests
{
    [Test]
    [Arguments("1 instance of element(a, xs:bogus)")]
    [Arguments("1 instance of element(*, xs:bogus)?")]
    [Arguments("1 instance of attribute(a, xs:bogus)")]
    [Arguments("1 instance of document-node(element(a, xs:bogus))")]
    [Arguments("declare function local:f($p as element(a, xs:bogus)) { 1 }; 1")]
    public async Task ElementOrAttributeTest_UnknownTypeName_RaisesXpst0008(string query) =>
        await Assert.That(XQueryCompiler.TryCompile(query).Diagnostic.Code).IsEqualTo("XPST0008");

    [Test]
    public async Task UnknownAtomicTypeName_StaysXpst0051() =>
        await Assert.That(XQueryCompiler.TryCompile("1 instance of xs:bogus").Diagnostic.Code).IsEqualTo("XPST0051");
}
