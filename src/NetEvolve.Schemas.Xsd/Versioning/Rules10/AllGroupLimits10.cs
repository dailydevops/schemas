namespace NetEvolve.Schemas.Xsd.Versioning.Rules10;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Elements;

/// <summary>
/// All Group Limited (Structures 1.0, section 3.8.6, <c>cos-all-limited</c>): in strict 1.0 mode an <c>all</c> group is the
/// whole content of a complex type or the model group of a model group definition, it occurs once, and its members are element
/// declarations that occur at most once. Everything else is a located schema error.
/// </summary>
/// <remarks>
/// <para>
/// The check reports a nested <c>all</c> group (inline, or through a group reference) at its particle, a member whose
/// <c>maxOccurs</c> is above 1 at the member, and a wildcard or a model group as member at the member. A group reference is
/// judged by the compositor of its target only; the members of a referenced definition are checked by
/// <see cref="CheckDefinition"/>, so no violation is reported twice. A particle whose term is unresolved is skipped, as the
/// resolver has reported it.
/// </para>
/// <para>
/// Two element members of one expanded name are also reported as <c>cos-nonambig</c> (Unique Particle Attribution), located at
/// the later member (where the validator finds the duplicate) and naming both locations, in 1.0 and 1.1 mode. Limitations: the other rules are a no-op in 1.1 mode,
/// where the relaxed rule is XSD-19 (#275); an element member against a wildcard member of a 1.1 all group is not reported, as
/// the element wins there.
/// </para>
/// </remarks>
internal static class AllGroupLimits10
{
    /// <summary>Checks the content particle of a complex type.</summary>
    /// <param name="content">The particle of an element-only or mixed content type.</param>
    /// <param name="version">The configured XSD version.</param>
    /// <param name="reporter">Receives the errors.</param>
    internal static void CheckContent(Particle content, XsdVersion version, XsdIssueReporter reporter)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(reporter);
        GuardVersion(version);

        VisitParticle(content, true, version == XsdVersion.V10, reporter);
    }

    /// <summary>Checks the model group of a model group definition.</summary>
    /// <param name="definition">The definition, after its references are resolved.</param>
    /// <param name="version">The configured XSD version.</param>
    /// <param name="reporter">Receives the errors.</param>
    internal static void CheckDefinition(ModelGroupDefinition definition, XsdVersion version, XsdIssueReporter reporter)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(reporter);
        GuardVersion(version);

        VisitGroup(definition.ModelGroup, version == XsdVersion.V10, reporter);
    }

    private static void GuardVersion(XsdVersion version)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)version, (int)XsdVersion.V10);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)version, (int)XsdVersion.V11);
    }

    // A particle that may hold an all group at its top: the content of a complex type, or any particle below a compositor.
    private static void VisitParticle(Particle particle, bool isContent, bool strict, XsdIssueReporter reporter)
    {
        switch (particle.Term)
        {
            case ModelGroup group:
                if (group.Compositor == ModelGroupCompositor.All)
                {
                    if (strict)
                    {
                        CheckPlacement(particle, isContent, reporter);
                    }

                    CheckMembers(group, strict, reporter);
                }
                else
                {
                    VisitMembers(group, strict, reporter);
                }

                break;
            case ModelGroupDefinition { ModelGroup.Compositor: ModelGroupCompositor.All } when strict:
                CheckPlacement(particle, isContent, reporter);
                break;
        }
    }

    private static void VisitGroup(ModelGroup group, bool strict, XsdIssueReporter reporter)
    {
        if (group.Compositor == ModelGroupCompositor.All)
        {
            CheckMembers(group, strict, reporter);
        }
        else
        {
            VisitMembers(group, strict, reporter);
        }
    }

    private static void VisitMembers(ModelGroup group, bool strict, XsdIssueReporter reporter)
    {
        for (var i = 0; i < group.Particles.Count; i++)
        {
            VisitParticle(group.Particles[i], false, strict, reporter);
        }
    }

    private static void CheckPlacement(Particle particle, bool isContent, XsdIssueReporter reporter)
    {
        if (!isContent)
        {
            Report(
                reporter,
                particle,
                "An all group must be the whole content of a complex type or of a group definition."
            );
        }
        else if (particle.MaxOccurs != 1)
        {
            Report(reporter, particle, "An all group as the content of a complex type must occur exactly once.");
        }
    }

    private static void CheckMembers(ModelGroup group, bool strict, XsdIssueReporter reporter)
    {
        for (var i = 0; i < group.Particles.Count; i++)
        {
            var member = group.Particles[i];
            if (member.Term is ElementDeclaration element)
            {
                // An all group is no automaton, so two members of one name are checked here (cos-nonambig, both versions);
                // groups are small, so no set.
                for (var j = 0; j < i; j++)
                {
                    if (
                        group.Particles[j] is { Term: ElementDeclaration earlier } first
                        && earlier.Name == element.Name
                    )
                    {
                        reporter.Report(
                            XsdRuleCodes.CosNonambig,
                            member.Location,
                            "The content model is ambiguous: the element "
                                + element.Name
                                + " at "
                                + first.Location
                                + " and the element "
                                + element.Name
                                + " at "
                                + member.Location
                                + " can match the same element."
                        );
                        break;
                    }
                }
            }

            if (!strict)
            {
                continue;
            }

            if (member.MaxOccurs > 1)
            {
                Report(reporter, member, "A member of an all group must not occur more than once in strict 1.0 mode.");
            }

            switch (member.Term)
            {
                case IWildcard:
                    Report(reporter, member, "An all group must not contain a wildcard in strict 1.0 mode.");
                    break;
                case ModelGroup or ModelGroupDefinition:
                    Report(reporter, member, "An all group must not contain a model group in strict 1.0 mode.");
                    break;
            }
        }
    }

    private static void Report(XsdIssueReporter reporter, Particle particle, string message) =>
        reporter.Report(XsdRuleCodes.CosAllLimited, particle.Location, message);
}
