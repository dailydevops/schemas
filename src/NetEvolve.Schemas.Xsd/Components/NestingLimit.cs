namespace NetEvolve.Schemas.Xsd.Components;

using NetEvolve.Schemas.Xsd.Diagnostics;

/// <summary>
/// The ceiling for the depth of a chain that the compiler walks recursively: a derivation chain nests one model group per
/// extension step, and group and attribute group references nest once per link. The depth is the length of the chain, not the
/// depth of the XML, so a small schema can ask for any depth; past the ceiling the walk stops with an engine error and never
/// consumes the stack.
/// </summary>
internal static class NestingLimit
{
    /// <summary>The deepest chain that is walked; real schemas stay far below it, and the frames of the deepest walker stay below 1 MB at this depth.</summary>
    internal const int MaxDepth = 256;

    /// <summary>Reports that a chain nests deeper than <see cref="MaxDepth"/>.</summary>
    /// <param name="reporter">Receives the engine error.</param>
    /// <param name="location">The location of the component at which the walk stopped.</param>
    internal static void Report(XsdIssueReporter reporter, DocumentLocation location)
    {
        ArgumentNullException.ThrowIfNull(reporter);

        reporter.Report(
            XsdRuleCodes.ContentModelPositionCeilingExceeded,
            location,
            $"An extension, group, or attribute group chain nests deeper than {MaxDepth} levels."
        );
    }
}
