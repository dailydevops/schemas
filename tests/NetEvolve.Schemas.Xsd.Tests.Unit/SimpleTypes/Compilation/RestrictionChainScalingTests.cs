namespace NetEvolve.Schemas.Xsd.Tests.Unit.SimpleTypes.Compilation;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// <summary>A long chain of restrictions costs memory and time in proportion to its length, not its square (#1959).</summary>
public sealed class RestrictionChainScalingTests
{
    private static string Chain(int length)
    {
        var sb = new StringBuilder("<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">");
        _ = sb.Append("<xs:simpleType name=\"t0\"><xs:restriction base=\"xs:int\"><xs:maxInclusive value=\"")
            .Append(length)
            .Append("\"/></xs:restriction></xs:simpleType>");
        for (var i = 1; i <= length; i++)
        {
            _ = sb.Append("<xs:simpleType name=\"t")
                .Append(i)
                .Append("\"><xs:restriction base=\"t")
                .Append(i - 1)
                .Append("\"><xs:maxInclusive value=\"")
                .Append(length - i)
                .Append("\"/></xs:restriction></xs:simpleType>");
        }

        return sb.Append("<xs:element name=\"r\" type=\"t").Append(length).Append("\"/></xs:schema>").ToString();
    }

    private static long Allocated(string schema)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var validator = SchemaValidator.ForXsd().AddSchema(schema.AsMemory(), "urn:test:chain.xsd").Build();
        var after = GC.GetAllocatedBytesForCurrentThread();
        GC.KeepAlive(validator);
        return after - before;
    }

    [Test]
    public async Task Build_AMaxInclusiveChain_AllocatesInProportionToItsLength()
    {
        // Warm up, so that the one-time initialization of the engine is not measured.
        _ = Allocated(Chain(50));
        var half = Allocated(Chain(1_000));
        var full = Allocated(Chain(2_000));

        // Linear growth doubles; the copies of the inherited facets quadruple.
        await Assert.That((double)full / half).IsLessThan(2.6);
    }

    private static string PatternChain(int length)
    {
        var sb = new StringBuilder("<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">");
        _ = sb.Append(
            "<xs:simpleType name=\"t0\"><xs:restriction base=\"xs:string\"><xs:pattern value=\"[0-9]*\"/></xs:restriction></xs:simpleType>"
        );
        for (var i = 1; i <= length; i++)
        {
            _ = sb.Append("<xs:simpleType name=\"t")
                .Append(i)
                .Append("\"><xs:restriction base=\"t")
                .Append(i - 1)
                .Append("\"><xs:maxLength value=\"")
                .Append(length - i + 10)
                .Append("\"/><xs:pattern value=\"[0-9]{0,5}[0-9]*\"/></xs:restriction></xs:simpleType>");
        }

        return sb.Append("<xs:element name=\"r\" type=\"t").Append(length).Append("\"/></xs:schema>").ToString();
    }

    [Test]
    public async Task Build_APatternAndLengthChain_AllocatesInProportionToItsLength()
    {
        _ = Allocated(PatternChain(50));
        var half = Allocated(PatternChain(1_000));
        var full = Allocated(PatternChain(2_000));

        await Assert.That((double)full / half).IsLessThan(2.6);
    }

    [Test]
    public async Task BuildAsync_AChainOfTwentyThousandRestrictions_Compiles(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = await SchemaValidator
            .ForXsd()
            .AddSchema(Chain(20_000).AsMemory(), "urn:test:chain.xsd")
            .BuildAsync(cancellationToken);

        await Assert.That(validator).IsNotNull();
    }
}
