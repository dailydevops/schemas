namespace NetEvolve.Schemas.Xsd.Tests.Unit.Derivation;

using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Complexity;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>The derivation checks stop at the position ceiling when group references expand exponentially (#1900).</summary>
public sealed class DerivationExpansionCeilingTests
{
    private const int Levels = 40;
    private const string Empty = "<xs:sequence/>";
    private const string Leaf = "<xs:sequence><xs:element name=\"a\"/></xs:sequence>";

    private static string Groups(string leaf)
    {
        var sb = new StringBuilder("<xs:group name=\"g0\">").Append(leaf).Append("</xs:group>");
        for (var i = 1; i <= Levels; i++)
        {
            _ = sb.Append("<xs:group name=\"g")
                .Append(i)
                .Append("\"><xs:sequence><xs:group ref=\"g")
                .Append(i - 1)
                .Append("\"/><xs:group ref=\"g")
                .Append(i - 1)
                .Append("\"/></xs:sequence></xs:group>");
        }

        return sb.ToString();
    }

    private static string Schema(string leaf, string body) =>
        "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">" + Groups(leaf) + body + "</xs:schema>";

    private static readonly string Wide = "<xs:group ref=\"g" + Levels + "\"/>";

    private static async Task AssertCeiling(string schema, XsdVersion version, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var watch = Stopwatch.StartNew();

        var thrown = await Assert.ThrowsAsync<SchemaCompilationException>(async () =>
            _ = await SchemaValidator
                .ForXsd()
                .WithVersion(version)
                .AddSchema(schema.AsMemory(), "urn:test:derivation.xsd")
                .BuildAsync(cancellationToken)
        );
        watch.Stop();

        await Assert.That(thrown!.Issues.Any(i => i.Code == XsdRuleCodes.ContentModelPositionCeilingExceeded)).IsTrue();
        await Assert.That(watch.Elapsed).IsLessThan(ComplexityBound.Limit);
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Build_AMixedDefaultOverAnExpandingEmptyGroup_IsAnEngineError(
        XsdVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await AssertCeiling(
            Schema(
                Empty,
                "<xs:element name=\"r\" default=\"x\"><xs:complexType mixed=\"true\">"
                    + Wide
                    + "</xs:complexType></xs:element>"
            ),
            version,
            cancellationToken
        );
    }

    [Test]
    [Arguments(Empty)]
    [Arguments(Leaf)]
    public async Task Build_ARestrictionOverAnExpandingGroup_IsAnEngineError(
        string leaf,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await AssertCeiling(
            Schema(
                leaf,
                "<xs:complexType name=\"b\">"
                    + Wide
                    + "</xs:complexType><xs:complexType name=\"d\"><xs:complexContent><xs:restriction base=\"b\">"
                    + Wide
                    + "</xs:restriction></xs:complexContent></xs:complexType>"
            ),
            XsdVersion.V10,
            cancellationToken
        );
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Build_AnEmptyRestrictionOfAnExpandingEmptyGroup_IsAnEngineError(
        XsdVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await AssertCeiling(
            Schema(
                Empty,
                "<xs:complexType name=\"b\">"
                    + Wide
                    + "</xs:complexType><xs:complexType name=\"d\"><xs:complexContent><xs:restriction base=\"b\"/></xs:complexContent></xs:complexType>"
            ),
            version,
            cancellationToken
        );
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Build_AnExtensionOverAnExpandingGroup_IsAnEngineError(
        XsdVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await AssertCeiling(
            Schema(
                Leaf,
                "<xs:complexType name=\"b\">"
                    + Wide
                    + "</xs:complexType><xs:complexType name=\"d\"><xs:complexContent><xs:extension base=\"b\"><xs:sequence>"
                    + Wide
                    + "<xs:element name=\"z\"/></xs:sequence></xs:extension></xs:complexContent></xs:complexType>"
            ),
            version,
            cancellationToken
        );
    }
}
