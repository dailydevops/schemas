namespace NetEvolve.Schemas.XPath.Functions.Uris;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:build-uri($parts as fn:uri-structure-record, $options as map(*)? := {}) as xs:string</c> (Functions and Operators 4.0): the URI that the fields of the
/// record spell. It exists in XPath 4.0 only.
/// </summary>
/// <remarks>
/// A map that is no record of that type (a key that is not a field, a value of another type) is an error (XPTY0004), as is an option that the function does not know.
/// A field is present when it is supplied and not the empty sequence, so the zero-length string is a value. Limitations: a record without a scheme but with an authority
/// gets no leading <c>//</c>, because the draft ties that delimiter to the scheme; the field <c>uri</c> is ignored, as the draft says.
/// </remarks>
internal sealed class BuildUriFunction : Delta4Function
{
    /// <summary>Initializes a new instance of the <see cref="BuildUriFunction"/> class.</summary>
    public BuildUriFunction()
        : base(
            "build-uri",
            1,
            2,
            [
                new XPathParameterType(XPathItemType.Item, Occurrence.ExactlyOne),
                new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne),
            ]
        ) { }

    /// <inheritdoc />
    /// <exception cref="XPathException">The record or an option is invalid (XPTY0004), or the result is longer than the limit of the string length.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        // unc-path is accepted and has no effect: the path of a UNC file URI already carries its two slashes (QT4 fn-build-uri-020).
        var options = UriOptions.Read(invocation.Arguments.Length > 1 ? invocation.Arguments[1] : XdmSequence.Empty);
        if (!XdmMap.TryRead(invocation.Arguments[0], out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var parts = Parts.Read(map!);
        var builder = new StringBuilder();
        parts.Build(options, builder, invocation.Context);
        invocation.Result = XdmSequence.Create(XdmItem.FromString(builder.ToString()));
        return XPathEvaluationStatus.Ok;
    }

    private sealed class Parts
    {
        private string? _scheme;
        private bool? _hierarchical;
        private string? _authority;
        private string? _userinfo;
        private string? _host;
        private string? _port;
        private string? _path;
        private string? _query;
        private string? _fragment;
        private List<string>? _segments;
        private List<KeyValuePair<string, List<string>>>? _parameters;

        internal static Parts Read(XdmMap map)
        {
            var parts = new Parts();
            var entries = map.Entries();
            for (var i = 0; i < entries.Length; i++)
            {
                if (!UriValues.TryGetText(entries[i].Key, out var key))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }

                parts.Set(key!, entries[i].Value);
            }

            return parts;
        }

        internal void Build(UriOptions options, StringBuilder builder, XPathEvaluationContext context)
        {
            var userinfo = _userinfo;
            if (userinfo is not null && !options.AllowDeprecated)
            {
                var colon = UriText.IndexOf(userinfo, ':');
                if (colon >= 0 && colon < userinfo.Length - 1)
                {
                    userinfo = null;
                }
            }

            var port = _port;
            if (
                port is not null
                && options.OmitDefaultPorts
                && _scheme is not null
                && long.TryParse(
                    port,
                    System.Globalization.NumberStyles.AllowLeadingSign,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var number
                )
                && UriSchemes.IsDefaultPort(_scheme, number)
            )
            {
                port = null;
            }

            var nonHierarchical =
                _hierarchical == false || (_scheme is not null && UriSchemes.IsNonHierarchical(_scheme));
            if (_scheme is not null)
            {
                _ = builder.Append(_scheme).Append(nonHierarchical ? ":" : "://");
            }

            if (userinfo is not null || _host is not null || port is not null)
            {
                if (userinfo is not null)
                {
                    Reserve(builder, context, userinfo.Length + 1);
                    _ = builder.Append(userinfo).Append('@');
                }

                Reserve(builder, context, _host?.Length ?? 0);
                _ = builder.Append(_host);
                if (port is not null)
                {
                    Reserve(builder, context, port.Length + 1);
                    _ = builder.Append(':').Append(port);
                }
            }
            else if (_authority is not null && _userinfo is null && _port is null)
            {
                Reserve(builder, context, _authority.Length);
                _ = builder.Append(_authority);
            }

            AppendPath(builder, nonHierarchical, context);
            AppendQuery(builder, context);
            if (_fragment is not null)
            {
                Reserve(builder, context, 1 + _fragment.Length);
                _ = builder.Append('#');
                UriText.Encode(_fragment, UriPart.Fragment, builder);
            }

            Reserve(builder, context, 0);
        }

        // Checked before a part is appended, with the length that it has at least, and once more at the end: the result of one part is at most three times its input, so the
        // overshoot of a result that the limit forbids stays within one part (#2007).
        private static void Reserve(StringBuilder builder, XPathEvaluationContext context, long additional)
        {
            context.Limits.ThrowIfStringTooLong(builder.Length + additional, new SourceSpan(-1, 0));
            context.Charge(additional);
        }

        private void AppendPath(StringBuilder builder, bool nonHierarchical, XPathEvaluationContext context)
        {
            if (_segments is { Count: > 0 })
            {
                for (var i = 0; i < _segments.Count; i++)
                {
                    Reserve(builder, context, 1 + _segments[i].Length);
                    if (i > 0)
                    {
                        _ = builder.Append('/');
                    }

                    if (nonHierarchical)
                    {
                        _ = builder.Append(_segments[i]);
                    }
                    else
                    {
                        UriText.Encode(_segments[i], UriPart.Path, builder);
                    }
                }
            }
            else if (_path is not null)
            {
                Reserve(builder, context, _path.Length);
                _ = builder.Append(_path);
            }
        }

        // The query-parameters field decides when it is present, even as an empty map; the query field is the fallback of an absent one.
        private void AppendQuery(StringBuilder builder, XPathEvaluationContext context)
        {
            if (_parameters is not null)
            {
                var first = true;
                for (var i = 0; i < _parameters.Count; i++)
                {
                    var key = _parameters[i].Key;
                    for (var j = 0; j < _parameters[i].Value.Count; j++)
                    {
                        var value = _parameters[i].Value[j];
                        Reserve(builder, context, 2 + key.Length + value.Length);
                        _ = builder.Append(first ? '?' : '&');
                        first = false;
                        if (key.Length > 0)
                        {
                            UriText.Encode(key, UriPart.Query, builder);
                            _ = builder.Append('=');
                        }

                        UriText.Encode(value, UriPart.Query, builder);
                    }
                }
            }
            else if (_query is not null)
            {
                Reserve(builder, context, 1 + _query.Length);
                _ = builder.Append('?').Append(_query);
            }
        }

        private void Set(string key, in XdmSequence value)
        {
            switch (key)
            {
                case "uri":
                    _ = OptionalString(value);
                    break;
                case "scheme":
                    _scheme = OptionalString(value);
                    break;
                case "absolute":
                    _ = OptionalBoolean(value);
                    break;
                case "hierarchical":
                    _hierarchical = OptionalBoolean(value);
                    break;
                case "authority":
                    _authority = OptionalString(value);
                    break;
                case "userinfo":
                    _userinfo = OptionalString(value);
                    break;
                case "host":
                    _host = OptionalString(value);
                    break;
                case "port":
                    _port = OptionalInteger(value);
                    break;
                case "path":
                    _path = OptionalString(value);
                    break;
                case "query":
                    _query = OptionalString(value);
                    break;
                case "fragment":
                    _fragment = OptionalString(value);
                    break;
                case "path-segments":
                    _segments = Strings(value);
                    break;
                case "query-parameters":
                    _parameters = Parameters(value);
                    break;
                case "filepath":
                    _ = OptionalString(value);
                    break;
                default:
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        private static string? OptionalString(in XdmSequence value)
        {
            if (value.Count == 0)
            {
                return null;
            }

            return value.Count == 1 ? UriValues.Text(value[0]) : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        private static bool? OptionalBoolean(in XdmSequence value)
        {
            if (value.Count == 0)
            {
                return null;
            }

            return value.Count == 1
                ? UriValues.Boolean(value[0])
                : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        private static string? OptionalInteger(in XdmSequence value)
        {
            if (value.Count == 0)
            {
                return null;
            }

            return value.Count == 1
                ? UriValues.Integer(value[0])
                : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        private static List<string> Strings(in XdmSequence value)
        {
            var strings = new List<string>(value.Count);
            for (var i = 0; i < value.Count; i++)
            {
                strings.Add(UriValues.Text(value[i]));
            }

            return strings;
        }

        private static List<KeyValuePair<string, List<string>>>? Parameters(in XdmSequence value)
        {
            if (value.Count == 0)
            {
                return null;
            }

            if (!XdmMap.TryRead(value, out var map))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            var entries = map!.Entries();
            var parameters = new List<KeyValuePair<string, List<string>>>(entries.Length);
            for (var i = 0; i < entries.Length; i++)
            {
                if (!UriValues.TryGetText(entries[i].Key, out var key))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }

                parameters.Add(new KeyValuePair<string, List<string>>(key ?? string.Empty, Strings(entries[i].Value)));
            }

            return parameters;
        }
    }
}
