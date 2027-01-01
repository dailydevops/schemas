namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Binding;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// Under XPath 4.0 the function conversion rules turn an integral <c>xs:decimal</c> argument into <c>xs:integer</c>
/// when the parameter asks for one; a value with a fraction, an <c>xs:double</c> or <c>xs:float</c> of any value, and every lower version, keep the type error.
/// </summary>
public class IntegerDowncastConversionTests
{
    private static string Run(string query, XPathVersion version)
    {
        var compiled = MapFixture.TryCompile(query, out var diagnostic, version);
        if (compiled is null)
        {
            return diagnostic.QName.LocalName;
        }

        // XPathExpression marks the run of an XPath 4.0 expression with this flag.
        using var context = new XPathEvaluationContext { Xsd11Floating = version == XPathVersion.V40 };
        try
        {
            return Delta3Harness.Show(compiled.Evaluate(context));
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    [Test]
    [Arguments("string-join(remove(1 to 5, 2.0) ! string(), ',')", "1,3,4,5")]
    [Arguments("string-join(remove(1 to 5, 2.50 + 0.50) ! string(), ',')", "1,2,4,5")]
    [Arguments("(function($i as xs:integer) as xs:integer { $i })(3.0) instance of xs:integer", "true")]
    [Arguments("(function($i as xs:integer) as xs:integer { $i })(10.0) + 1", "11")]
    public async Task IntegralArgument_UnderVersion40_IsAcceptedForAnIntegerParameter(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("remove(1 to 5, 2.5)")]
    [Arguments("remove(1 to 5, 2.5e0)")]
    [Arguments("remove(1 to 5, 2e0)")]
    [Arguments("remove(1 to 5, xs:float(2))")]
    [Arguments("remove(1 to 5, xs:double('NaN'))")]
    [Arguments("remove(1 to 5, xs:double('INF'))")]
    [Arguments("remove(1 to 5, '2')")]
    [Arguments("(function($i as xs:integer) as xs:integer { $i })(3.5)")]
    public async Task FractionalOrFloatingPointArgument_UnderVersion40_KeepsTheTypeError(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query, XPathVersion.V40)).IsEqualTo(XPathErrorCodes.XPTY0004.LocalName);
    }

    [Test]
    [Arguments("remove(1 to 5, 2.0)", XPathVersion.V31)]
    [Arguments("remove(1 to 5, 2e0)", XPathVersion.V31)]
    [Arguments("remove(1 to 5, 2.0)", XPathVersion.V30)]
    public async Task IntegralArgument_BelowVersion40_KeepsTheTypeError(
        string query,
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query, version)).IsEqualTo(XPathErrorCodes.XPTY0004.LocalName);
    }
}
