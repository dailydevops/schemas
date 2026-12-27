namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Core;

using System.Linq;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Compilation;

public class CancellationTests
{
    [Test]
    [Arguments("<r>{0}</r>", "<a/>", "")]
    [Arguments("element r {{ {0} }}", "element a {{}}", ", ")]
    [Arguments("({0})", "text {{ 'a' }}", ", ")]
    public async Task Construction_WithACanceledToken_Throws(
        string query,
        string item,
        string separator,
        CancellationToken cancellationToken
    )
    {
        var items = string.Join(
            separator,
            Enumerable.Repeat(string.Format(System.Globalization.CultureInfo.InvariantCulture, item), 5_000)
        );
        var compiled = XQueryCompiler.TryCompile(
            string.Format(System.Globalization.CultureInfo.InvariantCulture, query, items)
        );
        await Assert.That(compiled.Success).IsTrue();

        cancellationToken.ThrowIfCancellationRequested();

        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await source.CancelAsync();
        using var context = new XPathEvaluationContext { CancellationToken = source.Token };

        _ = Assert.Throws<OperationCanceledException>(() => compiled.Program!.Evaluate(context));
    }
}
