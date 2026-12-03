namespace NetEvolve.Schemas.Schematron.Evaluation.Subordinate;

using System.Collections.Generic;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// Checks <c>pattern/@documents</c> (also <c>group/@documents</c>) at build time (#388): under the deny-all resolver no document can be
/// served, so the attribute is <c>SCH-DOC-DENIED</c> before any run; under any other resolver it is accepted and evaluated by the
/// pattern evaluator, which reports a refused, missing, or malformed document per run.
/// </summary>
/// <remarks>
/// <para>
/// The resolver is never called here. The check runs on the expanded patterns, so an instance that inherits <c>documents</c> is
/// reported; abstract patterns are never evaluated and are skipped. An empty value counts as absent. Every problem is reported, in
/// document order.
/// </para>
/// <para>
/// Limitations: the model keeps the location of the element, not of the attribute, so the problem points at the pattern or group.
/// Like the phase check, the problem is raised in the compile stage, not the load stage of the design.
/// </para>
/// </remarks>
internal static class SubordinateConstructs
{
    /// <summary>Checks the patterns that evaluation would run.</summary>
    /// <param name="patterns">The expanded patterns and groups, in schema order.</param>
    /// <param name="resolver">The resolver of the build settings; only its identity is read.</param>
    /// <param name="problems">Receives one problem per construct, in document order.</param>
    /// <returns><see langword="true"/> when no problem was reported.</returns>
    internal static bool TryCheck(
        IReadOnlyList<SchematronPatternBase> patterns,
        IResourceResolver resolver,
        IProblemSink problems
    )
    {
        ArgumentNullException.ThrowIfNull(patterns);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(problems);

        if (!ReferenceEquals(resolver, DenyAllResourceResolver.Instance))
        {
            return true;
        }

        var ok = true;
        foreach (var pattern in patterns)
        {
            if (pattern.IsAbstract)
            {
                continue;
            }

            if (!string.IsNullOrEmpty(pattern.Documents))
            {
                problems.Add(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.DocumentDenied,
                        $"The attribute 'documents' of '{pattern.Id}' is denied: the resolver refuses every document.",
                        pattern.Location
                    )
                );
                ok = false;
            }
        }

        return ok;
    }
}
