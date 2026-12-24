namespace NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

internal sealed class FakePatternMatcher : IPatternMatcher
{
    internal int MatchCalls { get; private set; }

    public bool TryCompile(
        string pattern,
        PatternUse use,
        QueryStaticScope scope,
        out CompiledPattern compiled,
        out SchematronProblem problem
    )
    {
        compiled = new CompiledPattern(QueryNodeKinds.Element, [new XPathQName(string.Empty, pattern.ToString())]);
        problem = default;
        return true;
    }

    public QueryStatus Matches(CompiledPattern compiled, IQueryRun run, in XPathNode candidate, out bool matched)
    {
        MatchCalls++;
        matched = true;
        return QueryStatus.Ok;
    }

    public QueryStatus Matches(CompiledPattern compiled, IQueryRun run, in XdmItem candidate, out bool matched)
    {
        if (candidate.TryGetNode(out var node))
        {
            return Matches(compiled, run, in node, out matched);
        }

        matched = false;
        return QueryStatus.Ok;
    }
}
