namespace NetEvolve.Schemas.XPath.Tests.Unit.Limits;

using System;
using System.Threading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;

/// <summary>
/// Every accepted value of the recursion depth is safe on a small stack (#1855): input at the ceiling ends in a result or a coded
/// diagnostic, never in a stack overflow. The work runs on a thread with a 1 MB stack, the default of Windows.
/// </summary>
public class CeilingStackSafetyTests
{
    private const int OneMegabyte = 1024 * 1024;

    private static XPathStaticContext AtTheCeiling() =>
        XPathStaticContext.Default.ToBuilder().WithMaxRecursionDepth(XPathLimits.MaxRecursionDepthCeiling).Build();

    private static T OnSmallStack<T>(Func<T> work) => OnStack(OneMegabyte, work);

    private static T OnStack<T>(int size, Func<T> work)
    {
        T result = default!;
        Exception? failure = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    result = work();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            },
            size
        );
        thread.Start();
        thread.Join();
        return failure is null ? result : throw new InvalidOperationException("The work failed.", failure);
    }

    [Test]
    [Arguments(9_000)]
    [Arguments(XPathLimits.MaxRecursionDepthCeiling - 1)]
    public async Task Compile_NestedParenthesesNearTheCeiling_EndsInADiagnostic_NotAStackOverflow(int depth)
    {
        var xpath = new string('(', depth) + "1" + new string(')', depth);
        var statics = AtTheCeiling();

        var result = OnSmallStack(() => XPathExpression.TryCompile(xpath, statics));

        await Assert.That(result.Success || result.Diagnostic.Code.Length > 0).IsTrue();
    }

    [Test]
    public async Task Compile_ALongChainAtTheCeiling_EndsInADiagnostic_NotAStackOverflow()
    {
        var xpath = "1" + string.Concat(System.Linq.Enumerable.Repeat("+1", XPathLimits.MaxRecursionDepthCeiling - 1));
        var statics = AtTheCeiling();

        var result = OnSmallStack(() => XPathExpression.TryCompile(xpath, statics));

        await Assert.That(result.Success || result.Diagnostic.Code.Length > 0).IsTrue();
    }
}
