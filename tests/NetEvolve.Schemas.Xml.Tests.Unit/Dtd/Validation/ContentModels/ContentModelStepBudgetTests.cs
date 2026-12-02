namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.ContentModels;

using System.Linq;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Validation.ContentModels.ContentModelHarness;

/// <summary>#1874: the matching work of a document is bounded by a budget derived from MaxContentModelStates.</summary>
public class ContentModelStepBudgetTests
{
    private const string Model = "(a*,a*,a*,a*,a*,a*,a*,a*)";

    // The model is not deterministic on purpose: the set simulation then holds every position.
    private static readonly DtdValidationOptions Accepting =
        DtdValidationOptions.Default.WithNonDeterministicContentModels(DtdNonDeterminism.Accept);

    private static string Children(int count) => "<r>" + string.Concat(Enumerable.Repeat("<a/>", count)) + "</r>";

    [Test]
    public async Task Matching_BeyondTheStepBudget_StopsWithXml1118()
    {
        var options = Accepting.WithDtdLimits(DtdValidationLimits.Default.WithMaxContentModelStates(8));

        var run = Run(Children(20_000), options, WithLeaves(ContentModelHarness.Children("r", Model)));

        await Assert.That(run.Collector.IsStopped).IsTrue();
        await Assert.That(run.Issues.Count).IsEqualTo(1);
        await Assert.That(run.Issues[0].Code).IsEqualTo(DtdLimitCodes.XML1118.Code);
    }

    [Test]
    public async Task Matching_WithinTheStepBudget_ReportsNothing()
    {
        var run = Run(Children(20_000), Accepting, WithLeaves(ContentModelHarness.Children("r", Model)));

        await Assert.That(run.Collector.IsStopped).IsFalse();
        await Assert.That(run.Issues).IsEmpty();
    }

    [Test]
    public async Task Matching_AfterTheBudgetStop_IgnoresTheRestOfTheDocument()
    {
        var options = Accepting.WithDtdLimits(DtdValidationLimits.Default.WithMaxContentModelStates(8));

        var run = Run(Children(20_000) + Children(3), options, WithLeaves(ContentModelHarness.Children("r", Model)));

        await Assert.That(run.Issues.Count).IsEqualTo(1);
    }
}
