namespace NetEvolve.Schemas.Xsd.Tests.Unit.SimpleTypes.Compilation;

using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// <summary>The facets of a restriction chain that the compiler keeps once per kind still decide validation (#1959).</summary>
public sealed class RestrictionChainValidationTests
{
    private static string Schema(string leaf)
    {
        var sb = new StringBuilder("<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">");
        _ = sb.Append(
            "<xs:simpleType name=\"t0\"><xs:restriction base=\"xs:int\"><xs:maxInclusive value=\"100\"/><xs:minInclusive value=\"-100\"/></xs:restriction></xs:simpleType>"
        );
        _ = sb.Append(
            "<xs:simpleType name=\"t1\"><xs:restriction base=\"t0\"><xs:maxInclusive value=\"50\"/><xs:pattern value=\"[0-9]+\"/></xs:restriction></xs:simpleType>"
        );
        _ = sb.Append("<xs:simpleType name=\"t2\"><xs:restriction base=\"t1\"/></xs:simpleType>");
        _ = sb.Append(
            "<xs:simpleType name=\"t3\"><xs:restriction base=\"t2\"><xs:maxInclusive value=\"20\"/><xs:pattern value=\".{1,2}\"/></xs:restriction></xs:simpleType>"
        );
        return sb.Append("<xs:element name=\"r\" type=\"t3\"/>").Append(leaf).Append("</xs:schema>").ToString();
    }

    [Test]
    [Arguments("<r>5</r>", true)]
    [Arguments("<r>20</r>", true)]
    [Arguments("<r>21</r>", false)]
    [Arguments("<r>50</r>", false)]
    [Arguments("<r>123</r>", false)]
    [Arguments("<r>-5</r>", false)]
    public async Task Validate_AgainstTheEffectiveFacetsOfTheChain_FollowsTheNearestValuesAndAllPatterns(
        string instance,
        bool valid,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator
            .ForXsd()
            .AddSchema(Schema(string.Empty).AsMemory(), "urn:test:chain.xsd")
            .BuildAsync(cancellationToken);

        var result = await validator.ValidateAsync(instance.AsMemory(), "file:///i.xml", cancellationToken);

        await Assert.That(result.IsValid).IsEqualTo(valid);
    }
}
