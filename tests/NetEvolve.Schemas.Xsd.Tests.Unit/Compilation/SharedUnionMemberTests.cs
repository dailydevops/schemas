namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Complexity;

/// <summary>Unions whose members are shared are walked once per distinct type, not once per path (#1958).</summary>
public sealed class SharedUnionMemberTests
{
    private const int Levels = 30;

    private static string Schema()
    {
        var sb = new StringBuilder("<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">");
        _ = sb.Append("<xs:simpleType name=\"u0\"><xs:restriction base=\"xs:int\"/></xs:simpleType>");
        for (var i = 1; i <= Levels; i++)
        {
            _ = sb.Append("<xs:simpleType name=\"u")
                .Append(i)
                .Append("\"><xs:union memberTypes=\"u")
                .Append(i - 1)
                .Append(" u")
                .Append(i - 1)
                .Append("\"/></xs:simpleType>");
        }

        _ = sb.Append("<xs:simpleType name=\"l\"><xs:list itemType=\"u").Append(Levels).Append("\"/></xs:simpleType>");
        _ = sb.Append("<xs:simpleType name=\"en\"><xs:restriction base=\"u").Append(Levels).Append("\">");
        _ = sb.Append("<xs:enumeration value=\"1\"/></xs:restriction></xs:simpleType>");
        _ = sb.Append("<xs:element name=\"e\" type=\"u").Append(Levels).Append("\"/>");
        _ = sb.Append("<xs:element name=\"l\" type=\"l\"/><xs:element name=\"en\" type=\"en\"/></xs:schema>");
        return sb.ToString();
    }

    [Test]
    [Arguments("<e>x</e>", false)]
    [Arguments("<e>5</e>", true)]
    [Arguments("<l>1 2 x</l>", false)]
    [Arguments("<l>1 2 3</l>", true)]
    [Arguments("<en>1</en>", true)]
    [Arguments("<en>2</en>", false)]
    public async Task Validate_AUnionWithSharedMembers_FinishesInLinearTime(
        string instance,
        bool valid,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var watch = Stopwatch.StartNew();
        var validator = await SchemaValidator
            .ForXsd()
            .AddSchema(Schema().AsMemory(), "urn:test:union.xsd")
            .BuildAsync(cancellationToken);

        var result = validator.Validate(instance.AsSpan(), "urn:test:i.xml", cancellationToken);
        watch.Stop();

        await Assert.That(result.IsValid).IsEqualTo(valid);
        await Assert.That(watch.Elapsed).IsLessThan(ComplexityBound.Limit);
    }
}
