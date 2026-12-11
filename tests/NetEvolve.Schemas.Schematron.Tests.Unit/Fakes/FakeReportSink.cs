namespace NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>Records every callback in order and copies the span members, as a sink must.</summary>
internal sealed class FakeReportSink : ISchematronReportSink
{
    internal List<string> Events { get; } = [];

    internal string? FindingMessage { get; private set; }

    internal string? FindingConstraint { get; private set; }

    internal ValidationIssue? FindingIssue { get; private set; }

    internal List<string> FindingLocations { get; } = [];

    internal int DiagnosticCount { get; private set; }

    internal List<string> DiagnosticTexts { get; } = [];

    internal List<string> PropertyTexts { get; } = [];

    public void Begin(in SchematronRunInfo info) =>
        Events.Add($"begin:{info.Phase.ToString()}:{info.InstanceSystemId.ToString()}");

    public void ActivePattern(in SchematronPatternEvent pattern) =>
        Events.Add($"pattern:{pattern.Id.ToString()}{(pattern.IsGroup ? ":group" : string.Empty)}");

    public void FiredRule(in SchematronRuleEvent rule) => Events.Add($"rule:{rule.Id.ToString()}");

    public void Finding(in SchematronFinding finding)
    {
        Events.Add((finding.IsReport ? "report:" : "assert:") + finding.Id.ToString());
        FindingMessage = finding.Message.ToString();
        FindingConstraint = finding.Constraint.ToString();
        FindingIssue = finding.Issue;
        FindingLocations.Add(finding.Location.ToString());
        DiagnosticCount = finding.Diagnostics.Count;
        for (var i = 0; i < finding.Diagnostics.Count; i++)
        {
            DiagnosticTexts.Add(
                $"{finding.Diagnostics.IdAt(i)}={finding.Diagnostics.TextAt(i)}|{finding.Diagnostics.Role(i)}|{finding.Diagnostics.LanguageAt(i)}"
            );
        }

        for (var i = 0; i < finding.Properties.Count; i++)
        {
            PropertyTexts.Add(
                $"{finding.Properties.IdAt(i)}={finding.Properties.TextAt(i)}|{finding.Properties.Role(i)}|{finding.Properties.SchemeAt(i)}"
            );
        }
    }

    public void ErrorOccurred(in SchematronErrorEvent errorEvent) =>
        Events.Add($"error:{errorEvent.Code.ToString()}:{errorEvent.Location.ToString()}");

    public void Finish(in SchematronRunSummary summary) => Events.Add($"end:{summary.IsTruncated}:{summary.StopCode}");
}
