namespace NetEvolve.Schemas.XPath.Formatting.Dates;

using System;
using System.Collections.Generic;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Formatting;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>format-date</c>, <c>format-dateTime</c>, and <c>format-time</c> with two and with five arguments (Functions and Operators 3.1,
/// 9.8; XPath 4.0 takes two to five): the value formatted with a picture string. The empty sequence gives the empty sequence. The picture is read by
/// <see cref="DatePicture"/>, the components are written by <see cref="DateFormatter"/>. The function exists for XPath 3.0 and 3.1, and
/// for XPath 2.0 under <see cref="XPathHostRequirements.Xslt20Host"/> with the error codes of XSLT 2.0.
/// </summary>
/// <remarks>
/// Limitations: the languages with a name table are listed by <see cref="DateNamesRegistry"/> (English, German, French, Spanish, Italian,
/// and Dutch); the calendars with an implementation are listed by <see cref="DateCalendars"/> (<c>AD</c>, <c>CE</c>, <c>ISO</c>, <c>OS</c>,
/// <c>BE</c>, and <c>AH</c>). When the requested language has no table, the result starts with <c>[Language: en]</c>; when the
/// requested calendar has no implementation, or the year of the value is beyond the range of the calendar, it is written in the
/// Gregorian calendar and starts with <c>[Calendar: AD]</c>, which the specification prescribes for a fallback. The place is resolved by <see cref="TimeZoneInfo"/> (see <see cref="DatePlace"/>); an unknown place leaves the value unchanged.
/// </remarks>
internal sealed class FormatDateTimeFunction : XPathFunction
{
    private static readonly HashSet<string> KnownCalendars = new(StringComparer.Ordinal)
    {
        "AD",
        "AH",
        "AME",
        "AM",
        "AP",
        "AS",
        "BE",
        "CB",
        "CE",
        "CL",
        "CS",
        "EE",
        "FE",
        "ISO",
        "JE",
        "KE",
        "KY",
        "ME",
        "MS",
        "NS",
        "OS",
        "RS",
        "SE",
        "SH",
        "SS",
        "TE",
        "VE",
        "ZR",
    };

    private static readonly PictureCache<DatePicture> Pictures = new();

    private readonly bool _xslt20;
    private readonly bool _xpath4;

    /// <summary>Initializes a new instance of the <see cref="FormatDateTimeFunction"/> class.</summary>
    /// <param name="kind">The type of the value: <see cref="XsdDateTimeKind.DateTime"/>, <see cref="XsdDateTimeKind.Date"/>, or <see cref="XsdDateTimeKind.Time"/>.</param>
    /// <param name="arity">2 or 5.</param>
    /// <param name="xslt20">Whether the function is the one of the XSLT 2.0 host, with its error codes.</param>
    public FormatDateTimeFunction(XsdDateTimeKind kind, int arity, bool xslt20)
        : this(kind, arity, arity) => _xslt20 = xslt20;

    /// <summary>Initializes the XPath 4.0 function, which takes two to five arguments.</summary>
    /// <param name="kind">The type of the value.</param>
    public FormatDateTimeFunction(XsdDateTimeKind kind)
        : this(kind, 2, 5) => _xpath4 = true;

    private FormatDateTimeFunction(XsdDateTimeKind kind, int minArity, int maxArity)
        : base(
            new XPathQName(XPathStaticContext.Default.DefaultFunctionNamespace, NameOf(kind)),
            minArity,
            maxArity,
            Parameters(kind, maxArity)
        ) { }

    /// <summary>Gets the language versions in which the function is visible: XPath 2.0 for the XSLT 2.0 function, XPath 3.0 and 3.1 for the other.</summary>
    public override XPathVersionMask Versions =>
        _xslt20 ? XPathVersionMask.V20
        : _xpath4 ? XPathVersionMask.V40
        : XPathVersionMask.V30 | XPathVersionMask.V31;

    /// <summary>Gets the host flag: the XSLT 2.0 function is visible only when the host sets <see cref="XPathHostRequirements.Xslt20Host"/>.</summary>
    public override XPathHostRequirements HostRequirements =>
        _xslt20 ? XPathHostRequirements.Xslt20Host : XPathHostRequirements.None;

    private static string NameOf(XsdDateTimeKind kind) =>
        kind switch
        {
            XsdDateTimeKind.Date => "format-date",
            XsdDateTimeKind.Time => "format-time",
            _ => "format-dateTime",
        };

    private static XPathParameterType[] Parameters(XsdDateTimeKind kind, int arity)
    {
        var type = kind switch
        {
            XsdDateTimeKind.Date => XPathItemType.Date,
            XsdDateTimeKind.Time => XPathItemType.Time,
            _ => XPathItemType.DateTime,
        };
        var parameters = new XPathParameterType[arity];
        parameters[0] = new XPathParameterType(type, Occurrence.ZeroOrOne);
        parameters[1] = new XPathParameterType(XPathItemType.String, Occurrence.ExactlyOne);
        for (var i = 2; i < arity; i++)
        {
            parameters[i] = new XPathParameterType(XPathItemType.String, Occurrence.ZeroOrOne);
        }

        return parameters;
    }

    /// <inheritdoc />
    /// <exception cref="XPathException">
    /// The picture string or the calendar is not valid (FOFD1340, XTDE1340), or a component is not available for the type (FOFD1350, XTDE1350).
    /// </exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        if (arguments[0].IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        _ = arguments[1][0].TryGetString(out var text);
        if (!Pictures.TryGet(text!, DatePicture.TryParse, out var picture, out var problem))
        {
            throw DateFormatErrors.InvalidPicture(_xslt20, problem!);
        }

        // A value beyond the cap is formatted with its year reduced into the 400-year cycle of the calendar; the year itself and its
        // era are written from the exact one.
        XsdDateTime value;
        BigInteger? beyondCap = null;
        if (arguments[0][0].IsBeyondCap)
        {
            _ = arguments[0][0].TryGetBigTemporal(out var big);
            value = big.Reduced;
            beyondCap = big.Year;
        }
        else
        {
            _ = arguments[0][0].TryGetDateTime(out value);
        }

        var prefix = string.Empty;
        DateCalendar selected = DateCalendarGregorian.Ad;
        var names = DateNamesRegistry.Default;
        string? zoneName = null;
        var plainOffset = false;
        if (arguments.Length > 2)
        {
            names = DateNamesRegistry.Resolve(Text(arguments[2]), out var languageFallback);
            if (languageFallback)
            {
                prefix = "[Language: en]";
            }

            var fallback = ResolveCalendar(Optional(arguments, 3), out selected);
            if (
                !fallback
                && value.Kind != XsdDateTimeKind.Time
                && (beyondCap is null ? !selected.Supports(value.Year) : !selected.IsGregorian)
            )
            {
                fallback = true;
                selected = DateCalendarGregorian.Ad;
            }

            prefix += fallback ? "[Calendar: AD]" : string.Empty;
            // The time zone data of a place does not reach beyond the cap.
            value = beyondCap is null
                ? DatePlace.Apply(in value, Optional(arguments, 4), YearNumbering.Xsd11, out zoneName, out plainOffset)
                : value;
        }

        invocation.Result = XdmSequence.Create(
            XdmItem.FromString(
                prefix
                    + DateFormatter.Format(
                        in value,
                        picture!,
                        selected,
                        names,
                        _xslt20,
                        zoneName,
                        beyondCap,
                        _xpath4,
                        plainOffset
                    )
            )
        );
        return XPathEvaluationStatus.Ok;
    }

    private static string? Optional(ReadOnlySpan<XdmSequence> arguments, int index) =>
        index < arguments.Length ? Text(arguments[index]) : null;

    private static string? Text(XdmSequence argument) =>
        !argument.IsEmpty && argument[0].TryGetString(out var text) ? text : null;

    // The calendar is an EQName. A name in no namespace must be one of the calendars of the specification; a name in a namespace is a
    // calendar this library does not know. Returns whether the fallback to the Gregorian calendar was taken.
    private bool ResolveCalendar(string? requested, out DateCalendar calendar)
    {
        calendar = DateCalendarGregorian.Ad;
        if (string.IsNullOrEmpty(requested))
        {
            return false;
        }

        var name = requested!;
        ReadOnlySpan<char> local;
        bool namespaced;
        if (name.StartsWith("Q{", StringComparison.Ordinal))
        {
            var close = name.AsSpan().IndexOf('}');
            if (close < 0)
            {
                throw InvalidCalendar(name);
            }

            namespaced = close > 2;
            local = name.AsSpan(close + 1);
        }
        else
        {
            var colon = name.AsSpan().IndexOf(':');
            namespaced = colon >= 0;
            if (colon >= 0 && !IsNcName(name.AsSpan(0, colon)))
            {
                throw InvalidCalendar(name);
            }

            local = name.AsSpan(colon + 1);
        }

        if (!IsNcName(local))
        {
            throw InvalidCalendar(name);
        }

        if (namespaced)
        {
            return true;
        }

        var localName = local.ToString();
        if (!KnownCalendars.Contains(localName))
        {
            throw InvalidCalendar(name);
        }

        if (!DateCalendars.TryResolve(localName, out var resolved))
        {
            return true;
        }

        calendar = resolved!;
        return false;
    }

    private XPathException InvalidCalendar(string name) =>
        DateFormatErrors.InvalidPicture(
            _xslt20,
            $"The calendar '{name}' is not a valid name or names no known calendar."
        );

    private static bool IsNcName(ReadOnlySpan<char> text) => XmlNames.IsNCName(text);
}
