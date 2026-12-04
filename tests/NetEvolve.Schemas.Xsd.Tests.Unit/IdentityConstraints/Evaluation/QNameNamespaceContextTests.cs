namespace NetEvolve.Schemas.Xsd.Tests.Unit.IdentityConstraints.Evaluation;

using NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Core;

/// <summary>QName values in a key-sequence compare by expanded name, with the namespace declarations of the element that holds the value (Structures 3.11.4).</summary>
public class QNameNamespaceContextTests
{
    private static int Run(string constraints, string xml)
    {
        var set = new ConstraintSet().On("r", constraints);
        var schema = IdcFixture.Schema(SchemaFixture.Simple("QName"));
        return IdcFixture.Run(schema, xml, set.Listener()).Count;
    }

    [Test]
    [Arguments("<r xmlns:p=\"urn:x\" xmlns:q=\"urn:x\"><e><k>p:a</k></e><e><k> q:a </k></e></r>", 1)]
    [Arguments("<r xmlns:p=\"urn:x\" xmlns:q=\"urn:y\"><e><k>p:a</k></e><e><k>q:a</k></e></r>", 0)]
    [Arguments("<r xmlns:p=\"urn:x\"><e><k>p:a</k></e><e xmlns:p=\"urn:y\"><k>p:a</k></e></r>", 0)]
    [Arguments("<r xmlns:p=\"urn:x\"><e><k>p:a</k></e><e xmlns:p=\"urn:y\" xmlns:q=\"urn:x\"><k>q:a</k></e></r>", 1)]
    [Arguments("<r xmlns=\"urn:x\" xmlns:p=\"urn:x\"><e><k>a</k></e><e><k>p:a</k></e></r>", 1)]
    [Arguments("<r xmlns:p=\"urn:x\"><e><k>a</k></e><e><k>p:a</k></e></r>", 0)]
    public async Task Unique_QNameValues_CompareByExpandedName(string xml, int expected) =>
        await Assert.That(Run(IdcFixture.Unique("u", "e", "k"), xml)).IsEqualTo(expected);

    [Test]
    [Arguments("<r xmlns:p=\"urn:x\" xmlns:q=\"urn:x\"><e a=\"p:a\"/><e a=\"q:a\"/></r>", 1)]
    [Arguments("<r xmlns:p=\"urn:x\" xmlns:q=\"urn:y\"><e a=\"p:a\"/><e a=\"q:a\"/></r>", 0)]
    public async Task Unique_QNameAttributes_CompareByExpandedName(string xml, int expected) =>
        await Assert.That(Run(IdcFixture.Unique("u", "e", "@a"), xml)).IsEqualTo(expected);

    [Test]
    [Arguments("<r xmlns:p=\"urn:x\" xmlns:q=\"urn:x\"><e a=\"p:a\"/><e b=\"q:a\"/></r>", 0)]
    [Arguments("<r xmlns:p=\"urn:x\" xmlns:q=\"urn:y\"><e a=\"p:a\"/><e b=\"q:a\"/></r>", 1)]
    public async Task Keyref_QNameValues_ResolveByExpandedName(string xml, int expected)
    {
        var set = new ConstraintSet().On(
            "r",
            IdcFixture.Unique("k", "e", "@a"),
            IdcFixture.Keyref("kr", "t:k", "e", "@b")
        );
        var schema = IdcFixture.Schema(SchemaFixture.Simple("QName"));

        await Assert.That(IdcFixture.Run(schema, xml, set.Listener()).Count).IsEqualTo(expected);
    }
}
