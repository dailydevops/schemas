namespace NetEvolve.Schemas.Schematron.Pipeline;

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Schematron.Bindings.Stx;
using NetEvolve.Schemas.Schematron.Bindings.Stx.Interop;
using NetEvolve.Schemas.Schematron.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Results.Mapping;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// One validation call of a schema with the <c>stx</c> binding (#69), the sibling of <see cref="ValidationRun"/> that never builds a tree:
/// each active pattern streams the instance through an <c>XmlReader</c> (<see cref="StxInstanceStream"/>), and the hits become the
/// same findings, issues, and events as in the document path. A pattern takes the first matching rule of a node, a group every matching rule.
/// </summary>
/// <remarks>
/// <para>
/// Everything that needs the document model is rejected at build, so the run only reads static values. The instance is read once per active
/// pattern, which keeps the events in pattern order and the memory bounded by the nesting depth.
/// </para>
/// <para>
/// Limitations: the location path of a finding is built from the reader events in the form of the document path, and only when a sink
/// asks for it; the diagnostics and properties of a finding carry their static text. The depth, the attributes of
/// an element, the size of the input, and the entity expansion are limited; the first two report the core limit codes, and a document type
/// declaration is an error.
/// </para>
/// </remarks>
internal static class StxRun
{
    /// <summary>Validates an instance.</summary>
    /// <param name="program">The compiled schema, compiled with the <c>stx</c> binding.</param>
    /// <param name="sink">The caller sink, or <see langword="null"/> for none.</param>
    /// <param name="source">The instance.</param>
    /// <param name="limits">The limits of the validator.</param>
    /// <param name="severityFilter">The allow-list of severities, or <see langword="null"/> for none.</param>
    /// <param name="cancellationToken">The token of the call.</param>
    /// <returns>The result.</returns>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    internal static ValidationResult Execute(
        CompiledProgram program,
        ISchematronReportSink? sink,
        in DocumentSource source,
        ValidationLimits limits,
        SeverityFilter? severityFilter,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(limits);

        var collector = new ValidationIssueCollector(limits);
        var events = new IssueMapper(collector, sink);
        var systemId = source.SystemId;
        ValidationRun.Begin(program, events, systemId);
        if (program.Sets.Count == 0)
        {
            var none = ValidationRun.NoActivePattern(events, systemId);
            events.Finish(in none);
            return collector.ToResult();
        }

        var content = Read(in source);
        var summary = default(SchematronRunSummary);
        var failure = new StxInstanceFailure();
        foreach (var set in program.Sets)
        {
            if (Pass(set, content, systemId, limits, severityFilter, events, failure, cancellationToken))
            {
                summary = new SchematronRunSummary(true, SchematronDiagnosticCodes.IssueLimitStop);
                break;
            }

            if (failure.Message is not null)
            {
                break;
            }
        }

        if (failure.Message is not null)
        {
            ValidationRun.Fail(
                collector,
                events,
                new ValidationIssue(
                    failure.Code ?? SchematronDiagnosticCodes.ModuleInvalid,
                    IssueSeverity.Error,
                    failure.Message,
                    new DocumentLocation(systemId, failure.Line, failure.Column)
                ),
                systemId
            );
            return collector.ToResult();
        }

        events.Finish(in summary);
        return collector.ToResult();
    }

    // Copies the instance once, as bytes or as text, so that every pattern can read it again.
    private static (byte[]? Bytes, string? Text) Read(in DocumentSource source) =>
        source.Kind == DocumentSourceKind.Bytes
            ? (source.IsSingleSegment ? source.Bytes.ToArray() : source.ByteSequence.ToArray(), null)
            : (null, source.IsSingleSegment ? source.Chars.ToString() : new string(source.CharSequence.ToArray()));

    // Returns true when the issue limit ended the pass.
    private static bool Pass(
        CompiledRuleSet set,
        (byte[]? Bytes, string? Text) content,
        string? systemId,
        ValidationLimits limits,
        SeverityFilter? severityFilter,
        IssueMapper events,
        StxInstanceFailure failure,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var rules = new List<StxRule>();
        var owners = new List<(CompiledRule Rule, CompiledAssertion? Assertion)>();
        foreach (var rule in set.Rules)
        {
            // The rule itself comes first, so that its hit decides which rules fire on a node before its assertions are seen.
            var context = ((StxCompiledPattern)rule.Context).Pattern;
            rules.Add(new StxRule(context));
            owners.Add((rule, null));
            foreach (var assertion in rule.Assertions)
            {
                rules.Add(new StxRule(context, ((StxQueryExpression)assertion.TestExpression).Expression));
                owners.Add((rule, assertion));
            }
        }

        var pattern = new SchematronPatternEvent(
            set.Id.AsSpan(),
            set.Documents.AsSpan(),
            set.Name.AsSpan(),
            (set.Annotations.Role?.Text ?? string.Empty).AsSpan(),
            set.IsGroup
        );
        events.ActivePattern(in pattern);

        CompiledRule? active = null;
        var activeNode = 0;
        foreach (
            var hit in StxInstanceStream.Evaluate(
                content.Bytes,
                content.Text,
                systemId,
                limits,
                rules,
                failure,
                events.WantsLocationPath
            )
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (rule, assertion) = owners[hit.RuleIndex];
            if (assertion is null)
            {
                // A pattern fires the first matching rule of a node; a group every matching rule.
                if (!set.IsGroup && hit.Node == activeNode)
                {
                    continue;
                }

                (active, activeNode) = (rule, hit.Node);
                Fire(rule, set, events);
            }
            else if (
                ReferenceEquals(active, rule)
                && hit.Node == activeNode
                && hit.TestResult == assertion.IsReport
                && Deliver(assertion, rule, set, hit, systemId, severityFilter, events)
            )
            {
                return true;
            }
        }

        return false;
    }

    private static void Fire(CompiledRule rule, CompiledRuleSet set, IssueMapper events)
    {
        var role = rule.Annotations.Role?.Text ?? set.Annotations.Role?.Text ?? string.Empty;
        var flags = rule.Annotations.Flags?.Text ?? string.Empty;
        var fired = new SchematronRuleEvent(
            rule.Id.AsSpan(),
            rule.ContextText.AsSpan(),
            role.AsSpan(),
            flags.AsSpan(),
            default
        );
        events.FiredRule(in fired);
    }

    // Returns true when the issue limit dropped an error, which ends the run.
    private static bool Deliver(
        CompiledAssertion assertion,
        CompiledRule rule,
        CompiledRuleSet set,
        StxRuleHit hit,
        string? systemId,
        SeverityFilter? severityFilter,
        IssueMapper events
    )
    {
        var severity = assertion.Annotations.Severity?.Text ?? string.Empty;
        if (severityFilter is not null && !severityFilter.Allows(severity.AsSpan()))
        {
            return false;
        }

        var message = new StringBuilder();
        Append(message, assertion.Message.Parts, hit.Name);
        var text = message.ToString();
        var issue = events.Map(
            assertion.IsReport,
            assertion.Constraint,
            text,
            new DocumentLocation(systemId, hit.Line, hit.Column)
        );
        var role = assertion.Annotations.Role?.Text
            ?? rule.Annotations.Role?.Text
            ?? set.Annotations.Role?.Text
            ?? string.Empty;
        var flags = assertion.Annotations.Flags?.Text ?? rule.Annotations.Flags?.Text ?? string.Empty;
        var finding = new SchematronFinding(
            assertion.IsReport,
            assertion.Id.AsSpan(),
            assertion.RuleId.AsSpan(),
            assertion.Constraint.AsSpan(),
            assertion.Test.AsSpan(),
            hit.Path.AsSpan(),
            role.AsSpan(),
            flags.AsSpan(),
            severity.AsSpan(),
            text.AsSpan(),
            References(assertion.Diagnostics, false),
            References(assertion.Properties, true),
            issue,
            assertion.Message.Language.AsSpan()
        );
        events.Finding(in finding);
        return events.HasDroppedError;
    }

    // The referenced diagnostics or properties; their text is static under this binding, so each renders without a node.
    private static SchematronReferenceList References(CompiledMessage[] references, bool withScheme)
    {
        var ids = new string[references.Length];
        var texts = new string[references.Length];
        var languages = new string[references.Length];
        var roles = new string[references.Length];
        var schemes = new string[references.Length];
        for (var i = 0; i < references.Length; i++)
        {
            var text = new StringBuilder();
            Append(text, references[i].Parts, string.Empty);
            (ids[i], texts[i], languages[i]) = (references[i].Id, text.ToString(), references[i].Language);
            roles[i] = references[i].RoleAnnotation?.Text ?? string.Empty;
            schemes[i] = withScheme ? references[i].Scheme : string.Empty;
        }

        return new SchematronReferenceList(
            ids,
            texts,
            languages: languages,
            roles: roles,
            schemes: schemes,
            sources: references
        );
    }

    // The parts that a test-only binding can compile: text, the name of the node, and inline markup around them.
    private static void Append(StringBuilder text, MessagePart[] parts, string name)
    {
        foreach (var part in parts)
        {
            switch (part.Kind)
            {
                case MessagePartKind.Text:
                    _ = text.Append(part.Text);
                    break;
                case MessagePartKind.Name:
                    _ = text.Append(name);
                    break;
                default:
                    Append(text, part.Children, name);
                    break;
            }
        }
    }
}
