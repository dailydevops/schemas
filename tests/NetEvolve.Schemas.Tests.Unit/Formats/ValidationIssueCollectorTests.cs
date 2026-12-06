namespace NetEvolve.Schemas.Tests.Unit.Formats;

using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Formats;

/// <summary>The snapshot produced by <see cref="ValidationIssueCollector.ToResult"/>.</summary>
public class ValidationIssueCollectorTests
{
    private static readonly DiagnosticCode Code = new(1);
    private static readonly string[] Expected = ["a", "b"];

    private static ValidationIssue Issue(IssueSeverity severity, string message = "m") =>
        new(Code, severity, message, new DocumentLocation("t", 1, 1));

    [Test]
    public async Task ToResult_NoIssues_ReturnsSharedValidResult()
    {
        var collector = new ValidationIssueCollector(ValidationLimits.Default);

        var result = collector.ToResult();

        await Assert.That(result).IsSameReferenceAs(ValidationResult.Valid);
        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(result.IsTruncated).IsFalse();
        await Assert.That(result.Issues.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ToResult_WarningOnly_KeepsIssueAndIsValid()
    {
        var collector = new ValidationIssueCollector(ValidationLimits.Default);
        collector.Add(Issue(IssueSeverity.Warning, "w"));

        var result = collector.ToResult();

        await Assert.That(result).IsNotSameReferenceAs(ValidationResult.Valid);
        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(result.Issues.Single().Message).IsEqualTo("w");
    }

    [Test]
    public async Task ToResult_ErrorsInOrder_PreservesOrderAndIsInvalid()
    {
        var collector = new ValidationIssueCollector(ValidationLimits.Default);
        collector.Add(Issue(IssueSeverity.Error, "a"));
        collector.Add(Issue(IssueSeverity.Warning, "b"));

        var result = collector.ToResult();

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Select(i => i.Message).ToArray()).IsEquivalentTo(Expected);
    }

    [Test]
    public async Task ToResult_DroppedError_IsTruncatedAndInvalid()
    {
        var collector = new ValidationIssueCollector(ValidationLimits.Default.WithMaxIssues(1));
        collector.Add(Issue(IssueSeverity.Warning, "kept"));
        collector.Add(Issue(IssueSeverity.Error, "dropped"));

        var result = collector.ToResult();

        await Assert.That(result.IsTruncated).IsTrue();
        await Assert.That(result.HasDroppedErrors).IsTrue();
        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Count).IsEqualTo(1);
    }

    [Test]
    public async Task ToResult_CalledTwice_SnapshotIsIndependentOfLaterAdds()
    {
        var collector = new ValidationIssueCollector(ValidationLimits.Default);
        collector.Add(Issue(IssueSeverity.Error, "a"));
        var first = collector.ToResult();

        collector.Add(Issue(IssueSeverity.Error, "b"));

        await Assert.That(first.Issues.Count).IsEqualTo(1);
        await Assert.That(collector.ToResult().Issues.Count).IsEqualTo(2);
    }
}
