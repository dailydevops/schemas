namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;

/// <summary>
/// A compilation after another one on the same thread sees nothing of it: not its static context, not its variables in scope, not its
/// depth. The state of a lowering is rebuilt for each expression, whether the earlier one compiled or failed.
/// </summary>
public class LoweringContextReuseTests
{
    private static readonly XPathQName X = new(string.Empty, "x");

    private static XPathStaticContext WithVariable() => ApiFixture.Builder().WithVariable(X).Build();

    private static XPathStaticContext WithoutVariable() => ApiFixture.Builder().Build();

    [Test]
    public async Task FailedCompilation_InsideAVariableScope_LeavesNoVariableForTheNextOne()
    {
        var failed = XPathExpression.TryCompile("for $i in (1, 2) return $undefined", WithoutVariable());
        var next = XPathExpression.TryCompile("$i", WithoutVariable());

        await Assert.That(failed.Success).IsFalse();
        await Assert.That(failed.Diagnostic.Code).IsEqualTo("XPST0008");
        await Assert.That(next.Success).IsFalse();
        await Assert.That(next.Diagnostic.Code).IsEqualTo("XPST0008");
        await Assert.That(next.Diagnostic.Offset).IsEqualTo(1);
        await Assert.That(next.Diagnostic.Length).IsEqualTo(1);
    }

    [Test]
    public async Task Compilation_UnderAnotherStaticContext_DoesNotSeeTheVariableOfTheEarlierOne()
    {
        var first = XPathExpression.TryCompile("$x + 1", WithVariable());
        var second = XPathExpression.TryCompile("$x + 1", WithoutVariable());
        var third = XPathExpression.TryCompile("$x + 1", WithVariable());

        await Assert.That(first.Success).IsTrue();
        await Assert.That(second.Success).IsFalse();
        await Assert.That(second.Diagnostic.Code).IsEqualTo("XPST0008");
        await Assert.That(third.Success).IsTrue();
    }

    [Test]
    public async Task Compilation_AfterADeepOne_ReportsItsOwnDepth()
    {
        var shallow = XPathExpression.TryCompile("1 + 2");
        var deep = XPathExpression.TryCompile("(((((((((1 + 2) + 3) + 4) + 5) + 6) + 7) + 8) + 9) + 10)");
        var again = XPathExpression.TryCompile("1 + 2");

        await Assert.That(shallow.Success).IsTrue();
        await Assert.That(deep.Success).IsTrue();
        await Assert.That(again.Success).IsTrue();
        await Assert.That(again.Expression!.Compiled.Depth).IsEqualTo(shallow.Expression!.Compiled.Depth);
        await Assert.That(deep.Expression!.Compiled.Depth).IsGreaterThan(shallow.Expression.Compiled.Depth);
    }

    [Test]
    public async Task Compilation_AfterOneThatExceededTheRecursionDepth_StartsAtTheRoot()
    {
        var limited = ApiFixture.Builder().WithMaxRecursionDepth(5).Build();
        var chain = "1+1+1+1+1+1+1+1+1+1";

        var exceeded = XPathExpression.TryCompile(chain, limited);
        var fits = XPathExpression.TryCompile("1+1+1", limited);
        var exceededAgain = XPathExpression.TryCompile(chain, limited);

        await Assert.That(exceeded.Success).IsFalse();
        await Assert.That(fits.Success).IsTrue();
        await Assert.That(exceededAgain.Success).IsFalse();
        await Assert.That(exceededAgain.Diagnostic.Code).IsEqualTo(exceeded.Diagnostic.Code);
        await Assert.That(exceededAgain.Diagnostic.Offset).IsEqualTo(exceeded.Diagnostic.Offset);
    }
}
