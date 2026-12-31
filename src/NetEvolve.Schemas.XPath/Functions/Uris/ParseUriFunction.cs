namespace NetEvolve.Schemas.XPath.Functions.Uris;

using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:parse-uri($value as xs:string?, $options as map(*)? := {}) as fn:uri-structure-record?</c> (Functions and Operators 4.0): the parts of a URI, or of a
/// string that is no URI but looks like one, such as a file name. The empty sequence gives the empty sequence. It exists in XPath 4.0 only.
/// </summary>
/// <remarks>
/// The result is an ordinary map with one entry for each of the fourteen fields of the record type, in the order of the draft; a field that is not present is
/// the empty sequence. Limitation: the map carries no record label. See <see cref="UriParser"/> for the transformations, and <see cref="UriOptions"/> for the options.
/// </remarks>
internal sealed class ParseUriFunction : Delta4Function
{
    /// <summary>Initializes a new instance of the <see cref="ParseUriFunction"/> class.</summary>
    public ParseUriFunction()
        : base("parse-uri", 1, 2, [OptionalString, new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)])
    { }

    /// <inheritdoc />
    /// <exception cref="XPathException">An option is invalid (XPTY0004), or the authority has an open square bracket without a closing one (FOUR0001).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = UriOptions.Read(invocation.Arguments.Length > 1 ? invocation.Arguments[1] : XdmSequence.Empty);
        var argument = invocation.Arguments[0];
        if (argument.Count == 0 || !argument[0].TryGetString(out var value))
        {
            return XPathEvaluationStatus.Ok;
        }

        var text = value ?? string.Empty;
        invocation.Context.Charge(text.Length);
        var uri = UriParser.Parse(text, options.AllowDeprecated, options.OmitDefaultPorts, options.UncPath);
        invocation.Result = ToMap(uri).ToSequence();
        return XPathEvaluationStatus.Ok;
    }

    private static XdmMap ToMap(UriStructure uri) =>
        XdmMap
            .Empty.Put(Key("uri"), Text(uri.Uri))
            .Put(Key("scheme"), Text(uri.Scheme))
            .Put(Key("absolute"), Flag(uri.Absolute))
            .Put(Key("hierarchical"), Flag(uri.Hierarchical))
            .Put(Key("authority"), Text(uri.Authority))
            .Put(Key("userinfo"), Text(uri.Userinfo))
            .Put(Key("host"), Text(uri.Host))
            .Put(Key("port"), Number(uri.Port))
            .Put(Key("path"), Text(uri.Path))
            .Put(Key("query"), Text(uri.Query))
            .Put(Key("fragment"), Text(uri.Fragment))
            .Put(Key("path-segments"), Strings(uri.PathSegments))
            .Put(Key("query-parameters"), Parameters(uri))
            .Put(Key("filepath"), Text(uri.Filepath))
            .WithLabel(BuiltInRecordTypes.Get("uri-structure-record"));

    private static XdmItem Key(string name) => XdmItem.FromString(name);

    private static XdmSequence Text(string? value) =>
        value is null ? XdmSequence.Empty : XdmSequence.Create(XdmItem.FromString(value));

    private static XdmSequence Flag(bool? value) =>
        value is { } flag ? XdmSequence.Create(XdmItem.FromBoolean(flag)) : XdmSequence.Empty;

    // A port of more digits than an xs:integer may have is an implementation limit (FOCA0003), as for the cast to xs:integer.
    private static XdmSequence Number(string? digits)
    {
        if (digits is null)
        {
            return XdmSequence.Empty;
        }

        if (digits.Length > XsdDecimal.DefaultMaxDigits)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOCA0003);
        }

        return XdmSequence.Create(
            XdmItem.FromBigInteger(BigInteger.Parse(digits, System.Globalization.CultureInfo.InvariantCulture))
        );
    }

    private static XdmSequence Strings(System.Collections.Generic.IReadOnlyList<string> values)
    {
        var items = new XdmItem[values.Count];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = XdmItem.FromString(values[i]);
        }

        return XdmSequence.Create(items);
    }

    private static XdmSequence Parameters(UriStructure uri)
    {
        if (uri.QueryParameters is null)
        {
            return XdmSequence.Empty;
        }

        var map = XdmMap.Empty;
        for (var i = 0; i < uri.QueryParameters.Count; i++)
        {
            map = map.Put(Key(uri.QueryParameters[i].Key), Strings(uri.QueryParameters[i].Value));
        }

        return map.ToSequence();
    }
}
