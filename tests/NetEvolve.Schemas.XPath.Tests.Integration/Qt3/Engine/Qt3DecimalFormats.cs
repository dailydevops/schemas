namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using System;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// Resolves the decimal formats of an environment; an unprefixed name is in no namespace, and the unnamed format is asked for with the
/// default name.
/// </summary>
/// <param name="environment">The environment.</param>
/// <param name="expand">Expands a format name as written with the namespaces of the environment.</param>
internal sealed class Qt3DecimalFormats(Qt3Environment environment, Func<string, Qt3Environment, XPathQName> expand)
    : IXPathDecimalFormatProvider
{
    public bool TryGetDecimalFormat(XPathQName name, out XPathDecimalFormat? format)
    {
        foreach (var candidate in environment.DecimalFormats)
        {
            var candidateName = candidate.Name is null ? default : expand(candidate.Name, environment);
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
