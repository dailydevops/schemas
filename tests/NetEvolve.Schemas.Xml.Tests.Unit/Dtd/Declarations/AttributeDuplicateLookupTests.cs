namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Declarations;

using System.Diagnostics;
using NetEvolve.Schemas.Testing.Complexity;
using NetEvolve.Schemas.Xml.Dtd.Model;

/// <summary>#1884: the duplicate check of attribute definitions does not scan the list per definition.</summary>
public class AttributeDuplicateLookupTests
{
    private static DtdAttributeDefinition Define(string name) =>
        new(name, DtdAttributeType.Cdata, null, DtdDefaultKind.Implied, null);

    [Test]
    public async Task AddAttribute_ManyDefinitions_RunsInLinearTime()
    {
        const int count = 200_000;
        var builder = new DtdDeclarationBuilder("a", null, null);
        var watch = Stopwatch.StartNew();

        for (var i = 0; i < count; i++)
        {
            builder.AddAttribute("a", Define("a" + i));
        }

        watch.Stop();

        await Assert.That(builder.Build().AttributeLists["a"].Count).IsEqualTo(count);
        await Assert.That(watch.Elapsed).IsLessThan(ComplexityBound.Limit);
    }

    [Test]
    public async Task AddAttribute_RepeatedName_KeepsTheFirstDefinitionAndRecordsTheRepeat()
    {
        var builder = new DtdDeclarationBuilder("a", null, null);
        var first = Define("x");
        builder.AddAttribute("a", first);
        builder.AddAttribute("a", Define("x"));
        builder.AddAttribute("b", Define("x"));

        var model = builder.Build();

        await Assert.That(model.AttributeLists["a"].Count).IsEqualTo(1);
        await Assert.That(model.AttributeLists["a"][0]).IsSameReferenceAs(first);
        await Assert.That(model.AttributeLists["b"].Count).IsEqualTo(1);
        await Assert.That(model.DuplicateAttributes!.Count).IsEqualTo(1);
    }
}
