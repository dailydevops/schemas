namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.Conformance.Results;

/// <summary>Formats the failure message of a test set: the first twenty ids plus the total.</summary>
internal static class Xslt30FailureMessage
{
    private const int MaxListed = 20;

    /// <summary>Shortens a failure reason to a group key: the first line without digits and quoted text, at most 110 characters.</summary>
    public static string Summarize(string? reason)
    {
        var text = System.Text.RegularExpressions.Regex.Replace(
            reason ?? "(no reason)",
            "'[^']*'|[0-9]+",
            "#",
            System.Text.RegularExpressions.RegexOptions.None,
            TimeSpan.FromSeconds(1)
        );
        var line = text.Split('\n')[0];
        return line.Length <= 110 ? line : line[..110];
    }

    public static string Format(TestSetReport report)
    {
        var builder = new StringBuilder();
        Append(builder, report.TestSet, "regression(s) (fail, not in the baseline)", report.Regressions);
        Append(builder, report.TestSet, "unexpected pass(es) (pass, in the baseline)", report.UnexpectedPasses);
        return builder.ToString();
    }

    private static void Append(StringBuilder builder, string testSet, string label, IReadOnlyList<string> ids)
    {
        if (ids.Count == 0)
        {
            return;
        }

        _ = builder.Append(testSet).Append(": ").Append(ids.Count).Append(' ').Append(label).Append(": ");
        for (var i = 0; i < Math.Min(ids.Count, MaxListed); i++)
        {
            _ = builder.Append(i == 0 ? string.Empty : ", ").Append(ids[i]);
        }

        if (ids.Count > MaxListed)
        {
            _ = builder.Append(", ... and ").Append(ids.Count - MaxListed).Append(" more");
        }

        _ = builder.Append('\n');
    }
}
