namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Complexity;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>Group references that expand exponentially end with the engine error of the position ceiling (#1900).</summary>
public sealed class GroupExpansionCeilingTests
{
    private const int Levels = 40;

    private static string Schema(string leaf, string compositor)
    {
        var sb = new StringBuilder("<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">");
        _ = sb.Append("<xs:group name=\"g0\">").Append(leaf).Append("</xs:group>");
        for (var i = 1; i <= Levels; i++)
        {
            _ = sb.Append("<xs:group name=\"g")
                .Append(i)
                .Append("\"><xs:")
                .Append(compositor)
                .Append("><xs:group ref=\"g")
                .Append(i - 1)
                .Append("\"/><xs:group ref=\"g")
                .Append(i - 1)
                .Append("\"/></xs:")
                .Append(compositor)
                .Append("></xs:group>");
        }

        return sb.Append("<xs:element name=\"r\"><xs:complexType><xs:group ref=\"g")
            .Append(Levels)
            .Append("\"/></xs:complexType></xs:element></xs:schema>")
            .ToString();
    }

    [Test]
    [Arguments("<xs:all><xs:element name=\"a\"/></xs:all>", "all", XsdVersion.V11)]
    [Arguments("<xs:sequence><xs:element name=\"a\"/></xs:sequence>", "sequence", XsdVersion.V10)]
    [Arguments("<xs:sequence/>", "sequence", XsdVersion.V10)]
    [Arguments("<xs:sequence><xs:element name=\"a\"/></xs:sequence>", "sequence", XsdVersion.V11)]
    [Arguments("<xs:sequence/>", "sequence", XsdVersion.V11)]
    [Arguments("<xs:choice><xs:element name=\"a\"/></xs:choice>", "choice", XsdVersion.V11)]
    public async Task Build_AGroupThatExpandsToMoreThanTheCeiling_IsAnEngineError(
        string leaf,
        string compositor,
        XsdVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var watch = Stopwatch.StartNew();

        var thrown = await Assert.ThrowsAsync<SchemaCompilationException>(async () =>
            _ = await SchemaValidator
                .ForXsd()
                .WithVersion(version)
                .AddSchema(Schema(leaf, compositor).AsMemory(), "urn:test:groups.xsd")
                .BuildAsync(cancellationToken)
        );
        watch.Stop();

        await Assert.That(thrown!.Issues.Any(i => i.Code == XsdRuleCodes.ContentModelPositionCeilingExceeded)).IsTrue();
        await Assert.That(watch.Elapsed).IsLessThan(ComplexityBound.Limit);
    }
}
