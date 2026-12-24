namespace NetEvolve.Schemas.Schematron.Seams;

using System;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The one matcher used by rule contexts and by <c>xsl:key</c>.</summary>
internal interface IPatternMatcher
{
    /// <summary>Compiles a pattern; an unsupported form is <see cref="SchematronDiagnosticCodes.PatternUnsupported"/> with a location.</summary>
    bool TryCompile(
        string pattern,
        PatternUse use,
        QueryStaticScope scope,
        out CompiledPattern compiled,
        out SchematronProblem problem
    );

    /// <summary>Matches one candidate node; the problem is read via <see cref="IQueryRun.GetProblem"/>.</summary>
    QueryStatus Matches(CompiledPattern compiled, IQueryRun run, in XPathNode candidate, out bool matched);

    /// <summary>
    /// Matches one candidate item, which is a node or not (XSLT 4.0 draft: item type, map, and array patterns); the problem is read via
    /// <see cref="IQueryRun.GetProblem"/>. A node item gives the answer of the node overload.
    /// </summary>
    QueryStatus Matches(CompiledPattern compiled, IQueryRun run, in XdmItem candidate, out bool matched);
}
