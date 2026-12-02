namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Notations;

using System.Diagnostics;
using System.Linq;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Dtd.Validation.Notations;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Notations.NotationHarness;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.Notations.NotationModel;

/// <summary>#1876: the membership check of a notation attribute does not depend on the number of listed notations.</summary>
public class NotationLookupTests
{
    [Test]
    public async Task NotationAttribute_WithManyNotations_ChecksEachAttributeWithoutAScan()
    {
        var names = Enumerable.Range(1, 100_000).Select(i => "n" + i).ToArray();
        var model = new NotationModel().Element("r");
        var declarations = model.Attlist("r", NotationAttribute("fmt", names)).Build();
        var issues = new NetEvolve.Schemas.Formats.ValidationIssueCollector(NetEvolve.Schemas.ValidationLimits.Default);
        var step = new DtdNotationStep();
        step.BeginDocument(Context(issues, declarations));
        var before = issues.ToResult().Issues.Count;
        var element = Element("r", "fmt", "n100000", DtdAttributeType.Notation);

        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 20_000; i++)
        {
            step.StartElement(in element);
        }

        watch.Stop();

        await Assert.That(issues.ToResult().Issues.Count).IsEqualTo(before);
        await Assert.That(watch.Elapsed.TotalSeconds).IsLessThan(1.0);
    }
}
