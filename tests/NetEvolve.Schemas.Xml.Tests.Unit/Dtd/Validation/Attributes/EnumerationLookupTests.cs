namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Attributes;

using System.Diagnostics;
using System.Linq;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Dtd.Validation.Attributes;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Attributes.AttributeStepHarness;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Attributes.AttributeStepModel;

/// <summary>#1876: the membership check of an enumeration does not depend on the number of declared tokens.</summary>
public class EnumerationLookupTests
{
    [Test]
    public async Task Enumeration_WithManyTokens_ChecksEachAttributeWithoutAScan()
    {
        var tokens = Enumerable.Range(1, 100_000).Select(i => "t" + i).ToArray();
        var declarations = new AttributeStepModel().Element("r").Attlist("r", Enumeration("e", tokens)).Build();
        var issues = new NetEvolve.Schemas.Formats.ValidationIssueCollector(NetEvolve.Schemas.ValidationLimits.Default);
        var step = new DtdAttributeStep();
        step.BeginDocument(Context(issues, declarations));
        var element = Element("r", "e", "t100000", DtdAttributeType.Enumeration);

        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 20_000; i++)
        {
            step.StartElement(in element);
        }

        watch.Stop();

        await Assert.That(issues.ToResult().Issues).IsEmpty();
        await Assert.That(watch.Elapsed.TotalSeconds).IsLessThan(1.0);
    }

    [Test]
    public async Task Enumeration_WithManyTokens_StillReportsAnUndeclaredValue()
    {
        var tokens = Enumerable.Range(1, 1_000).Select(i => "t" + i).ToArray();
        var declarations = new AttributeStepModel().Element("r").Attlist("r", Enumeration("e", tokens)).Build();

        var run = Run("<r e=\"t1000\"/><r e=\"t1\"/><r ~e=\"t1001\"/><r e=\"\"/>", declarations);

        await Assert.That(run.Issues.Count).IsEqualTo(2);
    }
}
