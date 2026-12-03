namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>Long extension, group, and attribute group chains end with an engine error and never overflow the stack (#1899).</summary>
public sealed class DeepChainCeilingTests
{
    private const int Length = 20_000;
    private const string Header = "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">";

    private static string ExtensionChain()
    {
        var sb = new StringBuilder(Header);
        _ = sb.Append(
            "<xs:complexType name=\"t0\"><xs:sequence><xs:element name=\"e\"/></xs:sequence></xs:complexType>"
        );
        for (var i = 1; i <= Length; i++)
        {
            _ = sb.Append("<xs:complexType name=\"t")
                .Append(i)
                .Append("\"><xs:complexContent><xs:extension base=\"t")
                .Append(i - 1)
                .Append(
                    "\"><xs:sequence><xs:element name=\"e\"/></xs:sequence></xs:extension></xs:complexContent></xs:complexType>"
                );
        }

        return sb.Append("<xs:element name=\"r\" type=\"t").Append(Length).Append("\"/></xs:schema>").ToString();
    }

    private static string GroupChain()
    {
        var sb = new StringBuilder(Header);
        _ = sb.Append("<xs:group name=\"g0\"><xs:sequence><xs:element name=\"e\"/></xs:sequence></xs:group>");
        for (var i = 1; i <= Length; i++)
        {
            _ = sb.Append("<xs:group name=\"g")
                .Append(i)
                .Append("\"><xs:sequence><xs:group ref=\"g")
                .Append(i - 1)
                .Append("\"/></xs:sequence></xs:group>");
        }

        return sb.Append("<xs:element name=\"r\"><xs:complexType><xs:group ref=\"g")
            .Append(Length)
            .Append("\"/></xs:complexType></xs:element></xs:schema>")
            .ToString();
    }

    // Declared from the longest link down: the compiler resolves the groups in document order, so the first one has to walk the chain.
    private static string AttributeGroupChain()
    {
        var sb = new StringBuilder(Header);
        for (var i = Length; i >= 1; i--)
        {
            _ = sb.Append("<xs:attributeGroup name=\"a")
                .Append(i)
                .Append("\"><xs:attributeGroup ref=\"a")
                .Append(i - 1)
                .Append("\"/></xs:attributeGroup>");
        }

        _ = sb.Append("<xs:attributeGroup name=\"a0\"><xs:attribute name=\"x\"/></xs:attributeGroup>");
        return sb.Append("<xs:element name=\"r\"><xs:complexType><xs:attributeGroup ref=\"a")
            .Append(Length)
            .Append("\"/></xs:complexType></xs:element></xs:schema>")
            .ToString();
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public Task Build_AnExtensionChainBeyondTheNestingCeiling_IsAnEngineError(
        XsdVersion version,
        CancellationToken cancellationToken
    ) => AssertEngineError(ExtensionChain(), version, cancellationToken);

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public Task Build_AGroupChainBeyondTheNestingCeiling_IsAnEngineError(
        XsdVersion version,
        CancellationToken cancellationToken
    ) => AssertEngineError(GroupChain(), version, cancellationToken);

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public Task Build_AnAttributeGroupChainBeyondTheNestingCeiling_IsAnEngineError(
        XsdVersion version,
        CancellationToken cancellationToken
    ) => AssertEngineError(AttributeGroupChain(), version, cancellationToken);

    private static async Task AssertEngineError(string schema, XsdVersion version, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var thrown = await Assert.ThrowsAsync<SchemaCompilationException>(async () =>
            _ = await SchemaValidator
                .ForXsd()
                .WithVersion(version)
                .AddSchema(schema.AsMemory(), "urn:test:chain.xsd")
                .BuildAsync(cancellationToken)
        );

        await Assert.That(thrown!.Issues.Any(i => i.Code == XsdRuleCodes.ContentModelPositionCeilingExceeded)).IsTrue();
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Build_ChainsWithinTheCeiling_Compile(XsdVersion version, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        const int Links = 100;
        var sb = new StringBuilder(Header);
        _ = sb.Append("<xs:group name=\"g0\"><xs:sequence><xs:element name=\"e\"/></xs:sequence></xs:group>");
        _ = sb.Append("<xs:attributeGroup name=\"a0\"><xs:attribute name=\"x\"/></xs:attributeGroup>");
        _ = sb.Append("<xs:complexType name=\"t0\"><xs:sequence><xs:group ref=\"g")
            .Append(Links)
            .Append("\"/></xs:sequence></xs:complexType>");
        for (var i = 1; i <= Links; i++)
        {
            _ = sb.Append("<xs:group name=\"g")
                .Append(i)
                .Append("\"><xs:sequence><xs:group ref=\"g")
                .Append(i - 1)
                .Append("\"/></xs:sequence></xs:group>");
            _ = sb.Append("<xs:attributeGroup name=\"a")
                .Append(i)
                .Append("\"><xs:attributeGroup ref=\"a")
                .Append(i - 1)
                .Append("\"/></xs:attributeGroup>");
            _ = sb.Append("<xs:complexType name=\"t")
                .Append(i)
                .Append("\"><xs:complexContent><xs:extension base=\"t")
                .Append(i - 1)
                .Append(
                    "\"><xs:sequence><xs:element name=\"f\"/></xs:sequence></xs:extension></xs:complexContent></xs:complexType>"
                );
        }

        _ = sb.Append("<xs:element name=\"r\" type=\"t").Append(Links).Append("\"/></xs:schema>");

        var validator = await SchemaValidator
            .ForXsd()
            .WithVersion(version)
            .AddSchema(sb.ToString().AsMemory(), "urn:test:chain.xsd")
            .BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }
}
