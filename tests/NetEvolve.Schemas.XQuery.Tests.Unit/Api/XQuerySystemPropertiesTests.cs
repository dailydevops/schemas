namespace NetEvolve.Schemas.XQuery.Tests.Unit.Api;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XQuery.Api;

/// <summary>XQuery rejects <c>import schema</c>, so <c>fn:system-properties</c> does not report it as supported (#3510).</summary>
public class XQuerySystemPropertiesTests
{
    [Test]
    [Arguments("string(system-properties()?#schema-aware)", "false")]
    [Arguments("string(system-properties#0()?#schema-aware)", "false")]
    [Arguments("declare function local:f() { system-properties()?#schema-aware }; string(local:f())", "false")]
    [Arguments("string(system-properties()?#supports-xinclude)", "true")]
    [Arguments("string(system-properties()?#xsd-version)", "1.1")]
    public async Task SystemProperties_ReportWhatXQueryDoes(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var expression = XQueryExpression.Compile(
            query,
            XQueryStaticContext.Default.ToBuilder().WithVersion(XQueryVersion.V40).Build(),
            cancellationToken: cancellationToken
        );
        using var context = new XQueryEvaluationContext();

        var result = expression.Evaluate(context);

        _ = result[0].TryGetString(out var text);
        await Assert.That(text).IsEqualTo(expected);
    }
}
