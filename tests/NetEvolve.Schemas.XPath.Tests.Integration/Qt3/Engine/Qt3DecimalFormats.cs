namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// Resolves the named decimal formats of an environment; an unprefixed name is in no namespace. Limitation: the unnamed format of an
/// environment is not offered, so the default format applies to a call without a name.
/// </summary>
/// <param name="environment">The environment.</param>
internal sealed class Qt3DecimalFormats(Qt3Environment environment) : IXPathDecimalFormatProvider
{
    public bool TryGetDecimalFormat(XPathQName name, out XPathDecimalFormat? format)
    {
        foreach (var candidate in environment.DecimalFormats)
        {
            if (candidate.Name is not null && Qt3Engine.VariableName(candidate.Name, environment) == name)
            {
                format = candidate.Format;
                return true;
            }
        }
        format = null;
        return false;
    }
}
