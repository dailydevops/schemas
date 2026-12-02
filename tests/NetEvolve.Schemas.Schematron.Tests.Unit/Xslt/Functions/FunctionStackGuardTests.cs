namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions.FunctionFixture;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions.FunctionTree;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions.Fx;

/// <summary>A recursion of function calls ends with the coded limit error before the stack is exhausted, whatever the call depth limit is (#1915).</summary>
public class FunctionStackGuardTests
{
    private const int SmallStack = 256 * 1024;

    private static XsltFunctionComponent FindForever(FunctionFixture fixture)
    {
        _ = fixture.Table.TryGet(new XPathQName(Functions, "forever"), 1, out var function);
        return function;
    }

    [Test]
    public async Task Call_RecursionOnASmallStack_EndsWithTheCodedLimitErrorBeforeTheStackOverflows()
    {
        QueryStatus status = default;
        SchematronProblem problem = default;
        var thread = new Thread(
            () =>
            {
                var fixture = Create();
                _ = fixture.CompileAll(Simple("forever", "xs:integer", ["n"], "f:forever($n + 1)", 10));
                var (_, caller) = fixture.CreateRun(maxDepth: XsltFunctionCaller.MaxDepthCeiling);
                status = caller.TryCall(FindForever(fixture), [Int(0)], out _);
                problem = caller.GetProblem();
            },
            SmallStack
        );

        thread.Start();
        thread.Join();

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
    }
}
