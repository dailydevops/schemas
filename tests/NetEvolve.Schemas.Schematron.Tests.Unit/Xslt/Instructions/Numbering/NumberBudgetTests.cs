namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Numbering;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Numbering;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>xsl:number</c> charges the evaluation budget of the run for every node that it visits while it counts.</summary>
public class NumberBudgetTests
{
    private static XsltNumberExecutable Create(NumberLevel level)
    {
        _ = NumberFormat.TryParse("1", null, 0, false, out var format, out _);
        return new XsltNumberExecutable(null, null, level, null, null, null, format!, default);
    }

    private static XPathNode Last(PatternElement root)
    {
        var node = PatternTree.Build(root).Node.FirstChild.FirstChild;
        while (!node.NextSibling.IsEmpty)
        {
            node = node.NextSibling;
        }

        return new XPathNode(node);
    }

    private static (QueryStatus Status, XsltFrame Frame, MiniRun Run) Execute(NumberLevel level, long budget, int items)
    {
        var run = new MiniRun { Budget = budget };
        var frame = new XsltFrame(run);
        var item = XdmItem.FromNode(Last(PatternTree.Wide(items)));
        frame.Focus = QueryFocus.ForItem(in item, 1, 1);
        var status = Create(level).TryExecute(frame, new FakeSequenceSink());
        return (status, frame, run);
    }

    [Test]
    [Arguments((int)NumberLevel.Any)]
    [Arguments((int)NumberLevel.Single)]
    [Arguments((int)NumberLevel.Multiple)]
    public async Task Count_OverMoreNodesThanTheBudget_StopsWithTheEvaluationLimit(int level)
    {
        var (status, frame, _) = Execute((NumberLevel)level, 10, 100);

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(frame.TakeProblem().Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
    }

    [Test]
    [Arguments((int)NumberLevel.Any)]
    [Arguments((int)NumberLevel.Single)]
    public async Task Count_WithinTheBudget_Completes(int level)
    {
        var (status, _, run) = Execute((NumberLevel)level, 1_000, 100);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(run.Budget!.Value).IsLessThan(1_000);
    }
}
