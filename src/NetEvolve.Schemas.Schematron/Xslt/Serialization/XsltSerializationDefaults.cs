namespace NetEvolve.Schemas.Schematron.Xslt.Serialization;

using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The defaults of the serialization parameters that XSLT 4.0 adds to Serialization 4.0 (draft, qtspecs f0c99407): the default
/// <c>method</c> is <c>json</c> when the first item of the raw result is a map, an array, or a JNode, and the default <c>indent</c> is
/// <c>yes</c> for the <c>html</c> and <c>xhtml</c> methods and <c>no</c> for every other method. These are defaults of the host language, so
/// they are not part of <see cref="SerializationParameters"/>, which <c>fn:serialize</c> shares.
/// </summary>
/// <remarks>
/// Apply the defaults to the map that is final, after the output definition, the attributes of <c>xsl:result-document</c>, and the
/// <c>serialization-params</c> option are merged: a later layer can still change the method. Under
/// <see cref="SerializationProfile.V31"/> the map is returned unchanged. An entry with the empty sequence as its value counts as absent.
/// </remarks>
internal static class XsltSerializationDefaults
{
    private const string MethodKey = "method";
    private const string IndentKey = "indent";

    /// <summary>Adds the defaults of the edition to the final parameter map.</summary>
    /// <param name="parameters">The merged serialization parameters.</param>
    /// <param name="rawResult">The raw result of the transformation.</param>
    /// <param name="profile">The edition of the serialization parameters.</param>
    /// <returns>The parameters with the defaults; <paramref name="parameters"/> itself under <see cref="SerializationProfile.V31"/>.</returns>
    internal static XdmMap Apply(XdmMap parameters, in XdmSequence rawResult, SerializationProfile profile)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        if (profile != SerializationProfile.V40)
        {
            return parameters;
        }

        var methodKey = XdmItem.FromString(MethodKey);
        string? name = null;
        var explicitMethod = parameters.TryGet(methodKey, out var method) && method.Count > 0;
        if (explicitMethod)
        {
            _ = method.Count == 1 && method[0].TryGetString(out name);
        }
        else if (IsJsonItem(in rawResult))
        {
            parameters = parameters.Put(methodKey, XdmSequence.Create(XdmItem.FromString("json")));
            name = "json";
        }

        var indentKey = XdmItem.FromString(IndentKey);
        if (
            name is not null
            && name.Trim() is "html" or "xhtml"
            && (!parameters.TryGet(indentKey, out var indent) || indent.Count == 0)
        )
        {
            parameters = parameters.Put(indentKey, XdmSequence.Create(XdmItem.FromBoolean(true)));
        }

        return parameters;
    }

    // XSLT 4.0: the first item of the raw result is a map, an array, or a JNode.
    private static bool IsJsonItem(in XdmSequence rawResult) =>
        rawResult.Count > 0
        && (rawResult[0].IsJNode || (rawResult[0].TryGetFunction(out var function) && function is XdmMap or XdmArray));
}
