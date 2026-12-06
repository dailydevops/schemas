namespace NetEvolve.Schemas.Xsd.Derivation.Subsumption11;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Derivation.Particles10;
using NetEvolve.Schemas.Xsd.Derivation.Types;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.IdentityConstraints.Evaluation;
using NetEvolve.Schemas.Xsd.Substitution;
using NetEvolve.Schemas.Xsd.TypeAlternatives;
using NetEvolve.Schemas.Xsd.Wildcards.Negation;

/// <summary>
/// Content type restricts (Complex Content) (<c>cos-content-act-restrict</c>, Structures 1.1, 3.4.6.4): whether every sequence of
/// element information items that the content particle of a restriction accepts is accepted by the content particle of its base
/// (clause 1), and whether the base binds each element of the sequence as generally as the restriction does (clause 2, the
/// definition of subsuming default bindings).
/// </summary>
/// <remarks>
/// <para>
/// The check is a pure function of immutable components and keeps no state, so one instance serves any number of calls. It is not
/// yet part of the content check of a derived type (clause 2.4.2 of <c>derivation-ok-restriction</c>); the pipeline of XSD-78
/// composes it, and a caller passes the content particles of both types. The inclusion of the two content models is decided on
/// their counting automata with the values of the counters kept as bounds (see <see cref="SubsumptionSearch"/> and
/// <see cref="CounterZone"/>), so an occurrence bound of one billion costs what a bound of two costs. A violation of clause 1 is
/// located at the particle of the restriction that is not covered, with the clause <c>cos-content-act-restrict.1</c>, and a
/// violation of clause 2 at the particle whose element declaration does not correspond, with a clause of the form
/// <c>cos-content-act-restrict.2.subsumes.4.1</c> that carries the numbers of the definition of subsumption.
/// </para>
/// <para>
/// A restriction and a base that are not compared give the verdict <see cref="SubsumptionVerdict.NotCompared"/>, as for the
/// restriction of XSD 1.0: a term that is not resolved (the resolver reports it), a circular group definition
/// (<c>mg-props-correct.2</c>), and an <c>all</c> group below the content model or one that may occur more than once, which the
/// standard allows an implementation to accept provisionally. An <c>all</c> group that is the content model is compared as one
/// counter per member (see <see cref="SubsumptionSide"/>). A check that exceeds its work limit or a ceiling of the content
/// model (more positions or transitions than the automaton compiler accepts,
/// more than <see cref="SubsumptionSearch.MaxVariables"/> counters, or an occurrence bound of 2^60 or more), or finds a violation only in a zone that is not exact (see <see cref="SubsumptionSearch"/>), gives
/// <see cref="SubsumptionVerdict.Undecided"/>, and a report of it is an error with the clause
/// <c>cos-content-act-restrict.ceiling</c>, as the other analyses of content models fail when they exceed a ceiling; a restriction whose expanded comparison is undecided is compared as the heads again, and only an undecided verdict of that comparison is reported.
/// </para>
/// <para>
/// An element that a strict or lax wildcard matches has the global element declaration of its name as governing declaration when
/// the component registry given to the constructor holds one, and is compared as that declaration; without a registry, or for a
/// skip wildcard, it is bound by the keyword of the wildcard (a global element declaration of the restriction is its own
/// governing declaration for a wildcard of the base). A wildcard of the base subsumes a local element declaration whatever its
/// process contents, so a restriction that the XSTS accepts stays valid. The names that <c>##defined</c> and
/// <c>##definedSibling</c> refer to are symbols of the comparison too: a wildcard that uses a keyword is bound to the global
/// element declarations of the registry and to the element declarations of its own content model. Of the global element
/// names that neither model names, one per namespace joins the alphabet of the comparison. Limitations: a global element declaration that heads a
/// substitution group is compared as the choice of its instance members when <see cref="Substitutions"/> is set (a position of an
/// all group compares the head, not the member), and as itself when the group is too large to expand; identity constraints (clause 4.3, #818) are not compared yet because the element declaration carries none; the type tables of clause 4.6 are compared
/// by equivalence (<see cref="TypeTable.AreEquivalent"/>); the fixed values of clause 4.2 are compared
/// in the value space of the element types; both models are read with the priority of an element declaration over a wildcard, see <see cref="SubsumptionSearch"/>, and
/// the counters of a loop that are not run in step are decided only up to <see cref="SubsumptionSearch.WidenScatteredAfter"/> values per
/// pair of positions; occurrence bounds above <see cref="long.MaxValue"/> are
/// read as unbounded (<see cref="Particle"/>). The recursion over nested groups is bounded by the depth of the schema documents,
/// and the number of positions by the ceiling of the automaton compiler, which a group definition that is used many times
/// reaches before it is expanded further.
/// </para>
/// </remarks>
internal sealed class ContentSubsumption
{
    /// <summary>The work limit of one check: expansions of states and moves of the restriction tried in them.</summary>
    internal const int DefaultMaxWork = 200_000;

    // A namespace that no schema uses stands for the namespaces that neither model names.
    private const string RemainderNamespace = "urn:x-schemas:subsumption:remainder";

    // An NCName never contains an asterisk, so no declared name has this local name.
    private const string RemainderLocalName = "*remainder*";

    private readonly TypeDerivationOk _derivation;
    private readonly ValueSpace _values;
    private readonly int _maxWork;
    private readonly IComponentRegistry? _registry;

    /// <summary>Initializes a new instance of the <see cref="ContentSubsumption"/> class.</summary>
    /// <param name="derivation">Type Derivation OK of XSD 1.1, for the types of element declarations.</param>
    /// <param name="values">The value space, which compares the fixed values of element declarations.</param>
    /// <param name="maxWork">The work limit of one check.</param>
    /// <param name="registry">The component registry, which holds the global element declarations a wildcard binds its elements to.</param>
    internal ContentSubsumption(
        TypeDerivationOk derivation,
        ValueSpace values,
        int maxWork = DefaultMaxWork,
        IComponentRegistry? registry = null
    )
    {
        ArgumentNullException.ThrowIfNull(derivation);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxWork, 1);

        _derivation = derivation;
        _values = values;
        _maxWork = maxWork;
        _registry = registry;
    }

    /// <summary>Gets or sets the substitution groups; an element declaration that heads one is compared as the group of its members.</summary>
    internal SubstitutionGroups? Substitutions { get; set; }

    /// <summary>Checks a content particle against the content particle it restricts.</summary>
    /// <param name="restriction">The content particle of the restriction.</param>
    /// <param name="baseParticle">The content particle of the base.</param>
    /// <returns>The verdict, with the first violation in the order of the exploration for a verdict that has one.</returns>
    internal SubsumptionOutcome Check(Particle restriction, Particle baseParticle)
    {
        ArgumentNullException.ThrowIfNull(restriction);
        ArgumentNullException.ThrowIfNull(baseParticle);

        // A group that is too large to expand, or an expansion that exceeds the work limit, is compared as the heads again.
        var outcome = Check(restriction, baseParticle, Substitutions);
        return outcome.Verdict == SubsumptionVerdict.Undecided && Substitutions is not null
            ? Check(restriction, baseParticle, null)
            : outcome;
    }

    private SubsumptionOutcome Check(Particle restriction, Particle baseParticle, SubstitutionGroups? groups)
    {
        // The expansion needs finite structures; the resolver reports a circular group definition.
        if (ParticleStructure.IsCircular(restriction) || ParticleStructure.IsCircular(baseParticle))
        {
            return new(SubsumptionVerdict.NotCompared, ParticleViolation.None, 0);
        }

        var ids = new Dictionary<XPathQName, int>();
        var names = new List<XPathQName>();
        var defined = _registry is null ? null : DeclaredNames.Of(_registry, XsdComponentKind.ElementDeclaration);
        var side = SubsumptionSide.Build(restriction, ids, names, groups, defined);
        var baseSide = SubsumptionSide.Build(baseParticle, ids, names, groups, defined);
        if (side.Status == SideStatus.NotComparable || baseSide.Status == SideStatus.NotComparable)
        {
            return new(SubsumptionVerdict.NotCompared, ParticleViolation.None, 0);
        }

        if (
            side.Status != SideStatus.Ready
            || baseSide.Status != SideStatus.Ready
            || side.Caps.Length + baseSide.Caps.Length > SubsumptionSearch.MaxVariables
        )
        {
            return Undecided(restriction, 0);
        }

        var search = new SubsumptionSearch(
            side,
            baseSide,
            SymbolsOf(names, side, baseSide),
            (position, basePosition) =>
                Correspond(side.Particles[position], side.Terms[position], baseSide.Terms[basePosition]),
            _maxWork
        );
        var (violation, exceeded) = search.Run();
        if (exceeded)
        {
            return Undecided(restriction, search.Work);
        }

        return violation.IsViolation
            ? new(SubsumptionVerdict.NotSubsumed, violation, search.Work)
            : new(SubsumptionVerdict.Subsumed, ParticleViolation.None, search.Work);
    }

    /// <summary>Checks a content particle against the particle it restricts and reports a violation as a located issue.</summary>
    /// <param name="restriction">The content particle of the restriction.</param>
    /// <param name="baseParticle">The content particle of the base.</param>
    /// <param name="reporter">The reporter.</param>
    internal void Report(Particle restriction, Particle baseParticle, XsdIssueReporter reporter)
    {
        ArgumentNullException.ThrowIfNull(reporter);

        var violation = Check(restriction, baseParticle).Violation;
        if (violation.IsViolation)
        {
            reporter.Report(
                XsdRuleLookup.Find(violation.Code),
                violation.Location,
                violation.Message!,
                violation.Clause
            );
        }
    }

    private static SubsumptionOutcome Undecided(Particle restriction, int work) =>
        new(
            SubsumptionVerdict.Undecided,
            new ParticleViolation(
                XsdRuleCodes.CosContentActRestrict,
                "cos-content-act-restrict.ceiling",
                "The content model of the restriction could not be compared with that of its base within the ceilings of the check.",
                restriction.Location
            ),
            work
        );

    // The element names of both models, the names a wildcard disallows, and one name of each namespace for all other names.
    private static XPathQName[] SymbolsOf(List<XPathQName> names, SubsumptionSide side, SubsumptionSide baseSide)
    {
        var symbols = new List<XPathQName>(names);
        var known = new HashSet<XPathQName>(names);
        var namespaces = new SortedSet<string>(StringComparer.Ordinal) { string.Empty, RemainderNamespace };
        foreach (var name in names)
        {
            _ = namespaces.Add(name.NamespaceName);
        }

        var wildcards = new List<IWildcard>();
        foreach (var terms in new[] { side.Terms, baseSide.Terms })
        {
            foreach (var term in terms)
            {
                if (term is not IWildcard wildcard)
                {
                    continue;
                }

                wildcards.Add(wildcard);
                var constraint = NegatedWildcard.ConstraintOf(wildcard);
                foreach (var space in constraint.Namespaces)
                {
                    _ = namespaces.Add(space);
                }

                foreach (var disallowed in constraint.DisallowedNames)
                {
                    if (known.Add(disallowed))
                    {
                        symbols.Add(disallowed);
                    }
                }
            }
        }

        // The names of ##definedSibling are element names of the model, so they are symbols already. Of the names of ##defined that no
        // model names, one per namespace is enough: a wildcard cannot tell two of them apart, but it tells them from the rest.
        var defined = new HashSet<string>(StringComparer.Ordinal);
        foreach (var wildcard in wildcards)
        {
            foreach (var name in (wildcard as NegatedWildcard)?.DefinedNames?.AllNames ?? [])
            {
                if (!known.Contains(name) && defined.Add(name.NamespaceName))
                {
                    _ = known.Add(name);
                    symbols.Add(name);
                    _ = namespaces.Add(name.NamespaceName);
                }
            }
        }

        foreach (var space in namespaces)
        {
            symbols.Add(new XPathQName(space, RemainderLocalName));
        }

        return symbols.ToArray();
    }

    private static ParticleViolation Fail(string clause, Particle at, string message) =>
        new(XsdRuleCodes.CosContentActRestrict, $"cos-content-act-restrict.2.subsumes.{clause}", message, at.Location);

    private static IXsdComponent? TypeOf(ElementDeclaration element) =>
        element.TypeDefinition
        ?? (element.InlineTypeSyntax is null && element.ReferenceCount == 0 ? ComplexTypeDefinition.AnyType : null);

    // The fixed values are equal in the value space of the types; a declaration without a type compares the lexical forms.
    private bool SameFixedValue(ElementDeclaration element, ElementDeclaration baseElement) =>
        TypeOf(element) is { } type && TypeOf(baseElement) is { } baseType
            ? _values.AreEqual(
                type,
                (element.ValueConstraint.Value ?? string.Empty).AsSpan(),
                baseType,
                (baseElement.ValueConstraint.Value ?? string.Empty).AsSpan()
            )
            : string.Equals(element.ValueConstraint.Value, baseElement.ValueConstraint.Value, StringComparison.Ordinal);

    // The default binding G of the base subsumes the default binding S of the restriction (clause 2 and the definition of subsumption).
    private ParticleViolation Correspond(Particle at, IXsdComponent specific, IXsdComponent general)
    {
        if (ReferenceEquals(specific, general))
        {
            return ParticleViolation.None;
        }

        switch (specific, general)
        {
            case (ElementDeclaration element, ElementDeclaration baseElement):
                return CorrespondElements(at, element, baseElement);
            case (ElementDeclaration element, IWildcard baseWildcard)
                when GlobalOf(element, baseWildcard) is { } global:
                // The wildcard binds an element of this name to its global declaration, which must subsume the local one.
                return ReferenceEquals(element, global)
                    ? ParticleViolation.None
                    : CorrespondElements(at, element, global);
            case (IWildcard wildcard, ElementDeclaration baseElement)
                when GlobalOf(baseElement, wildcard) is { } global:
                return CorrespondElements(at, global, baseElement);
            case (ElementDeclaration, IWildcard):
                // A wildcard subsumes an element declaration of any binding: the strict wildcard of the base binds a local element
                // that no global declaration backs like the restriction does, which the XSTS accepts (clause 3 needs both strict).
                return ParticleViolation.None;
            case (IWildcard wildcard, IWildcard baseWildcard):
                // Strict, lax, skip are ordered from the strongest to the weakest binding; the base may only be weaker.
                return wildcard.ProcessContents > baseWildcard.ProcessContents
                    ? Fail(
                        baseWildcard.ProcessContents == XsdProcessContents.Strict ? "3" : "2",
                        at,
                        "The process contents of the wildcard must be identical to or stronger than that of the wildcard of the base."
                    )
                    : ParticleViolation.None;
            default:
                // A wildcard of the restriction is bound by a keyword, which no element declaration of the base subsumes (clause 4).
                return Fail(
                    "4",
                    at,
                    "A wildcard of the restriction cannot restrict an element declaration of the base."
                );
        }
    }

    // The global element declaration that a strict or lax wildcard binds the elements of the name of the declaration to, if any.
    private ElementDeclaration? GlobalOf(ElementDeclaration element, IWildcard wildcard) =>
        _registry is not null
        && wildcard.ProcessContents != XsdProcessContents.Skip
        && _registry.TryGet(XsdComponentKind.ElementDeclaration, element.Name, out var component)
        && component is ElementDeclaration { IsGlobal: true } global
            ? global
            : null;

    private ParticleViolation CorrespondElements(
        Particle at,
        ElementDeclaration element,
        ElementDeclaration baseElement
    )
    {
        var name = element.Name.LocalName;
        if (element.IsNillable && !baseElement.IsNillable)
        {
            return Fail("4.1", at, $"The element '{name}' is nillable but the element of the base is not.");
        }

        if (
            baseElement.ValueConstraint.Kind == ElementValueConstraintKind.Fixed
            && (
                element.ValueConstraint.Kind != ElementValueConstraintKind.Fixed
                || !SameFixedValue(element, baseElement)
            )
        )
        {
            return Fail("4.2", at, $"The element '{name}' is fixed in the base and must keep the same fixed value.");
        }

        if ((baseElement.Block & ~element.Block) != XsdDerivationMethod.None)
        {
            return Fail(
                "4.4",
                at,
                $"The disallowed substitutions of the element '{name}' must include those of the element of the base."
            );
        }

        // Clause 4.6: both type tables are absent, or both are present and equivalent.
        if (!TypeTable.AreEquivalent(element.TypeTable, baseElement.TypeTable))
        {
            return Fail("4.6", at, $"The type table of the element '{name}' is not equivalent to the one of the base.");
        }

        // Clause 4.5: validly substitutable as a restriction, so a step by extension is blocked.
        if (TypeOf(element) is not { } type || TypeOf(baseElement) is not { } baseType)
        {
            return ParticleViolation.None;
        }

        var violation = _derivation.Check(type, baseType, XsdDerivationMethod.Extension);
        return violation.IsViolation
            ? Fail(
                "4.5",
                at,
                "The type of the element '"
                    + name
                    + "' must be derived by restriction from the type of the element of the base: "
                    + violation.Message
            )
            : ParticleViolation.None;
    }
}
