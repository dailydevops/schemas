namespace NetEvolve.Schemas.Schematron.Evaluation.Assertions;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Evaluation.Annotations;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// Compiles an <c>assert</c> or <c>report</c> with its message, diagnostics, and properties in the scope of its rule, so they can
/// read the variables of the rule (design #150 EP-5). The <see cref="CompiledAssertion"/> it returns is immutable and shared by
/// every run.
/// </summary>
/// <remarks>
/// An id in <c>diagnostics</c> or <c>properties</c> that no declaration has is <see cref="SchematronDiagnosticCodes.IdrefUnresolved"/>
/// (design #137 AP-9). The <c>role</c>, <c>flag</c>, and <c>severity</c> attributes are compiled by <see cref="AnnotationCompiler"/>, in the same scope.
/// </remarks>
internal static class AssertionCompiler
{
    /// <summary>Compiles an assertion; every problem is reported and compiling continues, so one call finds them all.</summary>
    /// <param name="assertion">The <c>assert</c> or <c>report</c>.</param>
    /// <param name="rule">The rule that holds it, with its scope.</param>
    /// <param name="schema">The effective schema, which declares the diagnostics and properties.</param>
    /// <param name="binding">The binding that compiles the expressions.</param>
    /// <param name="position">The ordinals of the assertion in the effective model.</param>
    /// <param name="problems">Receives every problem.</param>
    /// <param name="compiled">The compiled assertion; valid only when the method returns <see langword="true"/>.</param>
    /// <param name="contents">Compiles the XSLT content of a property, or <see langword="null"/> when the run takes none.</param>
    /// <returns><see langword="true"/> when no problem was reported.</returns>
    internal static bool TryCompile(
        SchematronAssertion assertion,
        RuleScope rule,
        SchematronSchema schema,
        IQueryBinding binding,
        in AssertionPosition position,
        IProblemSink problems,
        out CompiledAssertion compiled,
        IPropertyContentCompiler? contents = null
    )
    {
        ArgumentNullException.ThrowIfNull(assertion);
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(problems);

        var scope = rule.Scope.WithBase(assertion.BaseUri).WithNamespaces(assertion.ScopeNamespaces);
        var ok = Compile(
            binding,
            assertion.Test,
            assertion.Location,
            QueryExpressionKind.Boolean,
            scope,
            problems,
            out var test
        );
        ok &= TryCompileSubject(binding, assertion, rule, scope, problems, out var subject);
        ok &= TryCompileMessage(binding, string.Empty, assertion.Message, scope, problems, out var message);
        ok &= TryCompileReferences(binding, assertion, schema, false, scope, problems, out var diagnostics);
        ok &= TryCompileReferences(binding, assertion, schema, true, scope, problems, out var properties, contents);
        ok &= AnnotationCompiler.TryCompile(
            assertion.Role,
            assertion.Flags,
            assertion.Severity,
            assertion.Location,
            scope,
            binding,
            problems,
            out var annotations
        );

        compiled = ok
            ? Create(assertion, rule, in position, test!, subject, message!, diagnostics!, properties!, annotations)
            : null!;
        return ok;
    }

    private static CompiledAssertion Create(
        SchematronAssertion assertion,
        RuleScope rule,
        in AssertionPosition position,
        QueryExpression test,
        QueryExpression? subject,
        CompiledMessage message,
        CompiledMessage[] diagnostics,
        CompiledMessage[] properties,
        CompiledAnnotations annotations
    )
    {
        var constraint = AssertionIdentifier.Create(
            assertion.Id,
            rule.Rule.Id,
            position.Pattern,
            position.Rule,
            position.Assertion,
            position.Expansion
        );
        return new CompiledAssertion(
            assertion is SchematronReport,
            assertion.Id is { Length: > 0 } ? constraint : string.Empty,
            rule.Rule.Id ?? string.Empty,
            constraint,
            assertion.Test,
            assertion.Location,
            test,
            subject,
            message,
            diagnostics,
            properties,
            annotations
        );
    }

    // The subject of the assertion wins over the subject of the rule; neither is the context node.
    private static bool TryCompileSubject(
        IQueryBinding binding,
        SchematronAssertion assertion,
        RuleScope rule,
        QueryStaticScope scope,
        IProblemSink problems,
        out QueryExpression? subject
    )
    {
        var text = assertion.Subject is { Length: > 0 } own ? own : rule.Rule.Subject;
        subject = null;
        return text is not { Length: > 0 }
            || Compile(
                binding,
                text,
                assertion.Subject is { Length: > 0 } ? assertion.Location : rule.Rule.Location,
                QueryExpressionKind.Nodes,
                scope,
                problems,
                out subject
            );
    }

    private static MessagePart? TryCompileXsltContent(
        SchematronXsltContent part,
        QueryStaticScope scope,
        IProblemSink problems,
        IPropertyContentCompiler? contents
    )
    {
        if (contents is null)
        {
            var missing = new SchematronProblem(
                SchematronDiagnosticCodes.XsltUnsupported,
                "The property holds an XSLT instruction, and the build has no component that compiles it.",
                part.Location
            );
            problems.Add(in missing);
            return null;
        }

        return contents.TryCompile(part.Element, scope, problems, out var content)
            ? new MessagePart(MessagePartKind.XsltContent, part.Location, content: content)
            : null;
    }

    private static bool Compile(
        IQueryBinding binding,
        string text,
        DocumentLocation location,
        QueryExpressionKind kind,
        QueryStaticScope scope,
        IProblemSink problems,
        out QueryExpression? expression
    )
    {
        if (binding.TryCompile(text.AsSpan(), kind, scope, out var compiled, out var problem))
        {
            expression = compiled.At(location);
            return true;
        }

        problem = problem.At(location);
        problems.Add(in problem);
        expression = null;
        return false;
    }

    private static bool TryCompileMessage(
        IQueryBinding binding,
        string id,
        SchematronMessage message,
        QueryStaticScope scope,
        IProblemSink problems,
        out CompiledMessage? compiled,
        string? role = null,
        string? scheme = null,
        string? fpi = null,
        string? icon = null,
        string? see = null,
        IPropertyContentCompiler? contents = null
    )
    {
        var ok = TryCompileParts(binding, message.Parts, scope, problems, out var parts, contents);
        CompiledAnnotations? roles = null;
        ok &=
            role is null
            || AnnotationCompiler.TryCompile(role, null, null, message.Location, scope, binding, problems, out roles);
        compiled = ok
            ? new CompiledMessage(id, message.Location, parts!, message.Language, roles?.Role, scheme, fpi, icon, see)
            : null;
        return ok;
    }

    private static bool TryCompileParts(
        IQueryBinding binding,
        IReadOnlyList<SchematronMessagePart> source,
        QueryStaticScope scope,
        IProblemSink problems,
        out MessagePart[]? parts,
        IPropertyContentCompiler? contents = null
    )
    {
        var ok = true;
        var compiled = new MessagePart[source.Count];
        for (var i = 0; i < source.Count; i++)
        {
            if (TryCompilePart(binding, source[i], scope, problems, contents) is { } part)
            {
                compiled[i] = part;
            }
            else
            {
                ok = false;
            }
        }

        parts = ok ? compiled : null;
        return ok;
    }

    // The problem of a part is reported by the binding; null means the part did not compile.
    private static MessagePart? TryCompilePart(
        IQueryBinding binding,
        SchematronMessagePart part,
        QueryStaticScope scope,
        IProblemSink problems,
        IPropertyContentCompiler? contents = null
    )
    {
        switch (part)
        {
            case SchematronXsltContent xslt:
                return TryCompileXsltContent(xslt, scope, problems, contents);
            case SchematronText text:
                return new MessagePart(MessagePartKind.Text, text.Location, text: text.Text);
            case SchematronValueOf valueOf:
                return Compile(
                    binding,
                    valueOf.Select,
                    valueOf.Location,
                    QueryExpressionKind.Value,
                    scope,
                    problems,
                    out var select
                )
                    ? new MessagePart(MessagePartKind.ValueOf, valueOf.Location, expression: select)
                    : null;
            case SchematronCopyOf copyOf:
                return Compile(
                    binding,
                    copyOf.Select,
                    copyOf.Location,
                    QueryExpressionKind.Value,
                    scope,
                    problems,
                    out var copied
                )
                    ? new MessagePart(
                        MessagePartKind.CopyOf,
                        copyOf.Location,
                        expression: copied,
                        copyNamespaces: copyOf.CopyNamespaces
                    )
                    : null;
            case SchematronName name:
                QueryExpression? path = null;
                return
                    name.Path is null
                    || Compile(binding, name.Path, name.Location, QueryExpressionKind.Value, scope, problems, out path)
                    ? new MessagePart(MessagePartKind.Name, name.Location, expression: path)
                    : null;
            case SchematronEmphasis emphasis:
                return Inline(binding, MessagePartKind.Emphasis, emphasis, null, emphasis.Parts, scope, problems);
            case SchematronDirection direction:
                return Inline(
                    binding,
                    MessagePartKind.Direction,
                    direction,
                    direction.Value,
                    direction.Parts,
                    scope,
                    problems
                );
            case SchematronSpan span:
                return Inline(binding, MessagePartKind.Span, span, span.StyleClass, span.Parts, scope, problems);
            default:
                throw new NotSupportedException($"The message part {part.GetType().Name} is not known.");
        }
    }

    private static MessagePart? Inline(
        IQueryBinding binding,
        MessagePartKind kind,
        SchematronMessagePart element,
        string? attribute,
        IReadOnlyList<SchematronMessagePart> children,
        QueryStaticScope scope,
        IProblemSink problems
    ) =>
        TryCompileParts(binding, children, scope, problems, out var parts)
            ? new MessagePart(kind, element.Location, attribute: attribute, children: parts)
            : null;

    private static bool TryCompileReferences(
        IQueryBinding binding,
        SchematronAssertion assertion,
        SchematronSchema schema,
        bool isProperty,
        QueryStaticScope scope,
        IProblemSink problems,
        out CompiledMessage[]? references,
        IPropertyContentCompiler? contents = null
    )
    {
        var ids = isProperty ? assertion.PropertyIds : assertion.DiagnosticIds;
        var ok = true;
        var compiled = new CompiledMessage[ids.Count];
        for (var i = 0; i < ids.Count; i++)
        {
            var found = Find(assertion, schema, ids[i], isProperty);
            if (found is null)
            {
                var problem = new SchematronProblem(
                    SchematronDiagnosticCodes.IdrefUnresolved,
                    $"The assertion names the {(isProperty ? "property" : "diagnostic")} '{ids[i]}', which is not declared.",
                    assertion.Location
                );
                problems.Add(in problem);
                ok = false;
            }
            else if (
                TryCompileMessage(
                    binding,
                    ids[i],
                    found.Value.Message,
                    scope,
                    problems,
                    out var message,
                    found.Value.Role,
                    found.Value.Scheme,
                    found.Value.Fpi,
                    found.Value.Icon,
                    found.Value.See,
                    contents
                )
            )
            {
                compiled[i] = message!;
            }
            else
            {
                ok = false;
            }
        }

        references = ok ? compiled : null;
        return ok;
    }

    private static (
        SchematronMessage Message,
        string? Role,
        string? Scheme,
        string? Fpi,
        string? Icon,
        string? See
    )? Find(SchematronAssertion assertion, SchematronSchema schema, string id, bool isProperty)
    {
        if (isProperty)
        {
            var properties = assertion.InstanceProperties ?? schema.Properties?.Items;
            for (var i = 0; properties is not null && i < properties.Count; i++)
            {
                if (string.Equals(properties[i].Id, id, StringComparison.Ordinal))
                {
                    var property = properties[i];
                    return (
                        property.Message,
                        property.Role,
                        property.Scheme,
                        property.Fpi,
                        property.Icon,
                        property.See
                    );
                }
            }

            return null;
        }

        var diagnostics = assertion.InstanceDiagnostics ?? schema.Diagnostics?.Items;
        for (var i = 0; diagnostics is not null && i < diagnostics.Count; i++)
        {
            if (string.Equals(diagnostics[i].Id, id, StringComparison.Ordinal))
            {
                var diagnostic = diagnostics[i];
                return (diagnostic.Message, diagnostic.Role, null, diagnostic.Fpi, diagnostic.Icon, diagnostic.See);
            }
        }

        return null;
    }
}
