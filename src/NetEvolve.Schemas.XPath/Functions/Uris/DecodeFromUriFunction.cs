namespace NetEvolve.Schemas.XPath.Functions.Uris;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:decode-from-uri($value as xs:string?) as xs:string</c> (Functions and Operators 4.0): the string with its percent escapes replaced by the characters
/// that their octets spell in UTF-8. The empty sequence gives the zero-length string. It exists in XPath 4.0 only.
/// </summary>
/// <remarks>The plus sign stays a plus sign. See <see cref="UriText"/> for the replacement of invalid escapes and octets.</remarks>
internal sealed class DecodeFromUriFunction : Delta4Function
{
    /// <summary>Initializes a new instance of the <see cref="DecodeFromUriFunction"/> class.</summary>
    public DecodeFromUriFunction()
        : base("decode-from-uri", 1, 1, [OptionalString]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        var text =
            argument.Count == 0 || !argument[0].TryGetString(out var value) ? string.Empty : value ?? string.Empty;
        invocation.Context.Charge(text.Length);
        invocation.Result = XdmSequence.Create(XdmItem.FromString(UriText.Decode(text)));
        return XPathEvaluationStatus.Ok;
    }
}
