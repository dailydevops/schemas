namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// Resolves the decimal formats of an environment; an unprefixed name is in no namespace, and the unnamed format is asked for with the
/// default name.
/// </summary>
/// <param name="environment">The environment.</param>
internal sealed class Qt3DecimalFormats(Qt3Environment environment) : IXPathDecimalFormatProvider
{
    public bool TryGetDecimalFormat(XPathQName name, out XPathDecimalFormat? format)
    {
        foreach (var candidate in environment.DecimalFormats)
        {
            var candidateName = candidate.Name is null ? default : Qt3Engine.VariableName(candidate.Name, environment);
            if (candidateName == name)
            {
                format = candidate.Format;
                return true;
            }
        }
        format = null;
        return false;
    }
}
