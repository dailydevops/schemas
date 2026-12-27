namespace NetEvolve.Schemas.Schematron.Patterns;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Schematron.Bindings.Stx;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The one pattern matcher of the package: it decides whether a node matches a rule context, and later serves
/// <c>xsl:key</c> and grouping. The pattern is parsed by the XPath parser, accepted by <see cref="PatternProfile"/>, and
/// matched right to left; predicates are compiled and evaluated through the <see cref="IQueryBinding"/>.
/// </summary>
/// <remarks>
/// Limitations: the XSLT 3.0 forms <c>intersect</c>, <c>except</c>, parentheses, and predicates on a parenthesized
/// pattern are accepted under every XSLT binding (<c>xslt</c>, <c>xslt2</c>, <c>xslt3</c>), so also where the version
/// predates them, which makes the matcher a superset there; the <c>xpath</c> family keeps the XSLT 2.0 subset and reports
/// them as unsupported. No binding version reaches the matcher. A pattern may start with a variable reference (#1091), another
/// function call (#1641), <c>id()</c>, or <c>key()</c> (#780) under an XSLT binding. The pattern use makes no difference yet. A predicate is judged numeric by its syntax
/// (see <see cref="PatternPredicates"/>).
/// </remarks>
internal sealed class PatternMatcher : IPatternMatcher
{
    private readonly IQueryBinding _binding;

    /// <summary>Initializes a new instance of the <see cref="PatternMatcher"/> class.</summary>
    /// <param name="binding">The binding that compiles and evaluates the predicates.</param>
    internal PatternMatcher(IQueryBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        _binding = binding;
    }

    /// <summary>Gets the default priority of every alternative of a compiled pattern, in pattern order.</summary>
    /// <param name="compiled">The pattern this matcher compiled.</param>
    /// <returns>The priorities.</returns>
    internal static IReadOnlyList<decimal> DefaultPriorities(CompiledPattern compiled)
    {
        ArgumentNullException.ThrowIfNull(compiled);
        return ((PatternPlan)compiled).Priorities;
    }

    /// <summary>
    /// Matches an item that is a node or not (XSLT 4.0 draft) and answers the highest default priority among the alternatives that match.
    /// </summary>
    /// <param name="compiled">The pattern this matcher compiled.</param>
    /// <param name="run">The run that evaluates the predicates.</param>
    /// <param name="candidate">The item.</param>
    /// <param name="matched">Whether an alternative matches.</param>
    /// <param name="priority">The highest default priority of a matching alternative; zero when none matches.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when a problem occurred that no pattern can mask.</returns>
    internal static QueryStatus MatchesItemWithPriority(
        CompiledPattern compiled,
        IQueryRun run,
        in XdmItem candidate,
        out bool matched,
        out decimal priority
    )
    {
        ArgumentNullException.ThrowIfNull(compiled);
        ArgumentNullException.ThrowIfNull(run);

        var plan = (PatternPlan)compiled;
        matched = false;
        priority = 0m;
        for (var i = 0; i < plan.Alternatives.Length; i++)
        {
            var status = plan.Alternatives[i].MatchesItem(run, in candidate, out var hit);
            if (status != QueryStatus.Ok)
            {
                return status;
            }

            if (hit && (!matched || plan.Priorities[i] > priority))
            {
                matched = true;
                priority = plan.Priorities[i];
            }
        }

        return QueryStatus.Ok;
    }

    /// <summary>Matches an item against the alternatives of a plan; a dynamic error is a non-match (XSLT 4.0 draft, "Errors in Patterns").</summary>
    /// <param name="plan">The plan.</param>
    /// <param name="run">The run that evaluates the predicates.</param>
    /// <param name="candidate">The item.</param>
    /// <param name="matched">Whether an alternative matches.</param>
    /// <returns><see cref="QueryStatus.Problem"/> for a problem that no pattern can mask.</returns>
    internal static QueryStatus MatchesItemOf(PatternPlan plan, IQueryRun run, in XdmItem candidate, out bool matched)
    {
        var alternatives = plan.Alternatives;
        for (var i = 0; i < alternatives.Length; i++)
        {
            var status = alternatives[i].MatchesItem(run, in candidate, out matched);
            if (status != QueryStatus.Ok)
            {
                return ItemPatternAlternative.Absorb(run, status, out matched);
            }

            if (matched)
            {
                return QueryStatus.Ok;
            }
        }

        matched = false;
        return QueryStatus.Ok;
    }

    /// <summary>Determines whether a pattern has an item pattern form (XSLT 4.0 draft), which matches an item that is not a node.</summary>
    /// <param name="compiled">The pattern this matcher compiled.</param>
    /// <returns><see langword="true"/> when an alternative is the context item pattern, or an atomic, map, or array pattern, of XSLT 4.0.</returns>
    internal static bool HasItemForms(CompiledPattern compiled)
    {
        ArgumentNullException.ThrowIfNull(compiled);

        var alternatives = ((PatternPlan)compiled).Alternatives;
        for (var i = 0; i < alternatives.Length; i++)
        {
            if (alternatives[i] is ItemPatternAlternative)
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public bool TryCompile(
        string pattern,
        PatternUse use,
        QueryStaticScope scope,
        out CompiledPattern compiled,
        out SchematronProblem problem
    )
    {
        ArgumentNullException.ThrowIfNull(scope);
        compiled = null!;
        if (string.Equals(_binding.Name, StxQueryBinding.BindingName, StringComparison.Ordinal))
        {
            return StxContextCompiler.TryCompile(pattern, scope, out compiled, out problem);
        }

        var text = pattern;
        var locator = new PatternLocator(text, scope.BaseUri);
        if (
            string.Equals(_binding.Name, "xslt4", StringComparison.Ordinal)
            && ItemPatternParser.TryClassify(text, 0, out var itemKind)
            && (itemKind != ItemPatternKind.AnyItem || (use == PatternUse.TemplateMatch && IsOnlyContextItem(text)))
        )
        {
            return TryCompileItem(text, use, scope, locator, itemKind, out compiled, out problem);
        }

        if (!XPathParser.TryParse(pattern, out var tree, out var syntaxError))
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.ExpressionInvalid,
                syntaxError.Message,
                locator.Locate(syntaxError.Offset),
                syntaxError.QName.LocalName
            );
            return false;
        }

        // Under an XSLT binding the builder checks the paths itself, because the XSLT 3.0 forms wrap them (DEF-60).
        var extended = _binding.AllowsXsltInstructions;
        if (!extended && !PatternProfile.Checker.Accepts(tree!, out var violation))
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.PatternUnsupported,
                violation.Message,
                locator.Locate(violation.Offset),
                violation.QName.LocalName
            );
            return false;
        }

        var builder = new PatternBuilder(_binding, scope, StaticContextOf(scope), text, locator, extended);
        if (!builder.TryBuild(tree!, out var plan, out problem))
        {
            return false;
        }

        compiled = plan;
        return true;
    }

    // The context item pattern with predicates is an item pattern only when nothing else follows; ". | b" and the like are node patterns.
    private static bool IsOnlyContextItem(string text) =>
        ItemPatternParser.TryParse(text, 0, out var syntax, out _, out _) && text.AsSpan(syntax.End).Trim().IsEmpty;

    // The item pattern forms of the XSLT 4.0 draft are read by their own parser; a node pattern is not, it stays with the XPath parser.
    private bool TryCompileItem(
        string text,
        PatternUse use,
        QueryStaticScope scope,
        PatternLocator locator,
        ItemPatternKind kind,
        out CompiledPattern compiled,
        out SchematronProblem problem
    )
    {
        compiled = null!;
        var form = kind switch
        {
            ItemPatternKind.AnyItem => "context item",
            ItemPatternKind.Atomic => "atomic",
            ItemPatternKind.Map => "map",
            ItemPatternKind.Array => "array",
            ItemPatternKind.Record => "record",
            _ => "jnode",
        };
        if (use != PatternUse.TemplateMatch && kind is not (ItemPatternKind.Record or ItemPatternKind.JNode))
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.PatternUnsupported,
                $"The {form} pattern is supported in the match attribute of xsl:template only.",
                locator.Locate(0),
                form
            );
            return false;
        }

        if (!ItemPatternParser.TryParse(text, 0, out var syntax, out var message, out var offset))
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.ExpressionInvalid,
                $"The {form} pattern is not valid: {message}",
                locator.Locate(offset),
                "XPST0003"
            );
            return false;
        }

        var rest = text.AsSpan(syntax.End).Trim();
        if (!rest.IsEmpty)
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.ExpressionInvalid,
                $"The {form} pattern is followed by text that is not part of it ('{rest.ToString()}'); item patterns cannot be combined by a union or a path.",
                locator.Locate(syntax.End),
                "XPST0003"
            );
            return false;
        }

        var builder = new ItemPatternBuilder(_binding, this, use, scope, StaticContextOf(scope), locator);
        if (!builder.TryBuild(syntax, out var plan, out problem))
        {
            return false;
        }

        compiled = plan;
        return true;
    }

    /// <inheritdoc />
    public QueryStatus Matches(CompiledPattern compiled, IQueryRun run, in XPathNode candidate, out bool matched)
    {
        ArgumentNullException.ThrowIfNull(compiled);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(candidate.Tree);

        var alternatives = ((PatternPlan)compiled).Alternatives;
        for (var i = 0; i < alternatives.Length; i++)
        {
            var status = alternatives[i].Matches(run, in candidate, out matched);
            if (status != QueryStatus.Ok || matched)
            {
                return status;
            }
        }

        matched = false;
        return QueryStatus.Ok;
    }

    /// <inheritdoc />
    public QueryStatus Matches(CompiledPattern compiled, IQueryRun run, in XdmItem candidate, out bool matched)
    {
        ArgumentNullException.ThrowIfNull(compiled);
        ArgumentNullException.ThrowIfNull(run);

        return MatchesItemOf((PatternPlan)compiled, run, in candidate, out matched);
    }

    // One matcher serves one build and the registry may share it between threads, so the memo is one immutable entry, published with
    // Volatile.Write and compared by reference to the namespace list (all rule contexts of a schema share it).
    private Memo? _memo;
    private int _built;

    /// <summary>Gets the number of static contexts this matcher built; a test hook for the reuse of the context per scope.</summary>
    internal int StaticContextsBuilt => Volatile.Read(ref _built);

    private XPathStaticContext StaticContextOf(QueryStaticScope scope)
    {
        var memo = Volatile.Read(ref _memo);
        if (
            memo is not null
            && ReferenceEquals(memo.Namespaces, scope.Namespaces)
            && string.Equals(memo.DefaultElementNamespace, scope.DefaultElementNamespace, StringComparison.Ordinal)
        )
        {
            return memo.Context;
        }

        var context = StaticContext(scope);
        _ = Interlocked.Increment(ref _built);
        Volatile.Write(ref _memo, new Memo(scope.Namespaces, scope.DefaultElementNamespace, context));
        return context;
    }

    private sealed class Memo(object namespaces, string? defaultElementNamespace, XPathStaticContext context)
    {
        internal object Namespaces { get; } = namespaces;

        internal string? DefaultElementNamespace { get; } = defaultElementNamespace;

        internal XPathStaticContext Context { get; } = context;
    }

    private static XPathStaticContext StaticContext(QueryStaticScope scope)
    {
        var builder = XPathStaticContext.Default.ToBuilder();

        // Rule contexts keep XPath 2.0 semantics under every binding (#838), so xs is predeclared; a declaration of the schema below wins.
        _ = builder.WithNamespace("xs", "http://www.w3.org/2001/XMLSchema");
        foreach (var declaration in scope.Namespaces)
        {
            if (declaration.Prefix.Length > 0)
            {
                _ = builder.WithNamespace(declaration.Prefix, declaration.NamespaceName);
            }
        }

        // XSLT 2.0 section 5.2: an unprefixed element name of a pattern uses xpath-default-namespace; an attribute name never does,
        // which the node test of the XPath package honors by axis.
        if (scope.IsAnyElementNamespace)
        {
            _ = builder.WithAnyElementNamespace();
        }
        else if (scope.DefaultElementNamespace is not null)
        {
            _ = builder.WithDefaultElementNamespace(scope.DefaultElementNamespace);
        }

        return builder.Build();
    }
}
