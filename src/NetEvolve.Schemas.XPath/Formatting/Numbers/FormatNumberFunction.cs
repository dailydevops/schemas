namespace NetEvolve.Schemas.XPath.Formatting.Numbers;

using System;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>format-number</c> in two arities (Functions and Operators 3.1, 4.7.2; XSLT 2.0, 16.4): the number formatted with a picture string
/// and a decimal format. There are four instances in the default catalog: the XPath 4.0 function (the 4.0 rules, an
/// option map as third argument), the XPath 3.0 and 3.1 function (the 3.1 rules, FODF codes, no host
/// flag), the XSLT 2.0 function (the XSLT 2.0 rules, XTDE codes, visible in a 2.0 static context only under
/// <see cref="XPathHostRequirements.Xslt20Host"/>), and the XSLT 3.0 function (the 3.1 rules, FODF codes, visible in a 2.0 static context only
/// under <see cref="XPathHostRequirements.Xslt30Host"/>). The empty sequence as the number is NaN.
/// </summary>
/// <remarks>
/// <para>
/// The decimal formats come from <see cref="XPathHostSlots.DecimalFormats"/>. The two-argument form, and the three-argument form with an
/// empty name in XPath 3, use the unnamed format: the one the provider returns for the default name (<see langword="default"/> of
/// <see cref="XPathQName"/>), and the default format of <see cref="XPathDecimalFormat"/> when the slot is empty or has none. A named format needs
/// the slot, as every host slot does (XPDY0002 when it is empty), and the name has to be known to it (FODF1280, XTDE1280).
/// </para>
/// <para>
/// A call that is compiled binds the function to its static context (<see cref="BindTo"/>): a prefixed name is resolved with the static
/// namespaces (an unprefixed name stays in no namespace), an XPath 3.0 static context reads pictures without the exponent separator, and
/// 1.0 compatibility mode takes the number as <c>xs:double?</c>. The XPath 4.0 function keeps its parameter declarations on that copy.
/// </para>
/// <para>
/// Limitations: a function that is not bound resolves a prefix with the namespace context it was built with, and with none in the default
/// catalog. The characters of a decimal format are UTF-16 code units.
/// </para>
/// </remarks>
internal sealed class FormatNumberFunction : XPathFunction
{
    private const int InitialLength = 256;

    // Pictures of the default decimal format, per rule set (indexed by NumberPictureRules); a host format is read on every call.
    private static readonly PictureCache<NumberPicture>[] Pictures = [new(), new(), new(), new()];

    private static readonly PictureCache<NumberPicture>.Parser[] Parsers =
    [
        DefaultParser(NumberPictureRules.Xslt20),
        DefaultParser(NumberPictureRules.Xpath31),
        DefaultParser(NumberPictureRules.Xpath30),
        DefaultParser(NumberPictureRules.Xpath40),
    ];

    private readonly bool _xslt20;
    private readonly bool _xslt30;
    private readonly bool _xpath4;
    private readonly INamespaceContext _namespaces;
    private readonly NumberPictureRules _rules;

    private FormatNumberFunction(
        bool xslt20,
        bool xslt30,
        INamespaceContext? namespaces,
        NumberPictureRules rules,
        bool compatibility = false,
        bool xpath4 = false
    )
        : base(
            new XPathQName(XPathStaticContext.Default.DefaultFunctionNamespace, "format-number"),
            2,
            3,
            [
                // 1.0 compatibility mode converts an argument to xs:double? (XPath 3.0, 3.1.5), but not to xs:numeric?.
                new XPathParameterType(
                    compatibility ? XPathItemType.Double : XPathItemType.Numeric,
                    Occurrence.ZeroOrOne
                ),
                new XPathParameterType(XPathItemType.String, Occurrence.ExactlyOne),
                // XPath 4.0 takes a name or an option map, which the function reads itself.
                new XPathParameterType(
                    xpath4 ? XPathItemType.Item : XPathItemType.String,
                    xslt20 ? Occurrence.ExactlyOne : Occurrence.ZeroOrOne
                ),
            ]
        )
    {
        _xslt20 = xslt20;
        _xslt30 = xslt30;
        _xpath4 = xpath4;
        _namespaces = namespaces ?? NoNamespaceContext.Instance;
        _rules = rules;
    }

    /// <summary>Binds the function to the static context of one call.</summary>
    /// <param name="statics">The static context of the call.</param>
    /// <returns>
    /// A copy that resolves a prefix of the decimal format name with the namespaces of the static context (an unprefixed name stays in no
    /// namespace), reads a picture under the rules of Functions and Operators 3.0 in an XPath 3.0 static context, and takes the number as
    /// <c>xs:double?</c> in XPath 1.0 compatibility mode.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="statics"/> is <see langword="null"/>.</exception>
    public FormatNumberFunction BindTo(XPathStaticContext statics)
    {
        ArgumentNullException.ThrowIfNull(statics);

        var rules = !_xslt20 && !_xslt30 && statics.Version == XPathVersion.V30 ? NumberPictureRules.Xpath30 : _rules;
        var bound = new FormatNumberFunction(
            _xslt20,
            _xslt30,
            new PrefixedNamespaces(new StaticNamespaceContext(statics)),
            rules,
            statics.XPath10Compatibility,
            _xpath4
        );
        if (_xpath4)
        {
            bound.CopyDeclarationsFrom(this);
        }

        return bound;
    }

    /// <summary>Gets the language versions in which the function is visible: XPath 2.0 for the XSLT 2.0 function, XPath 3.0 and 3.1 for the other.</summary>
    public override XPathVersionMask Versions =>
        _xslt20 || _xslt30 ? XPathVersionMask.V20
        : _xpath4 ? XPathVersionMask.V40
        : XPathVersionMask.V30 | XPathVersionMask.V31;

    /// <summary>
    /// Gets the host flag: the XSLT 2.0 function is visible only when the host sets <see cref="XPathHostRequirements.Xslt20Host"/>, the
    /// XSLT 3.0 function only when it sets <see cref="XPathHostRequirements.Xslt30Host"/>.
    /// </summary>
    public override XPathHostRequirements HostRequirements =>
        _xslt20 ? XPathHostRequirements.Xslt20Host
        : _xslt30 ? XPathHostRequirements.Xslt30Host
        : XPathHostRequirements.None;

    /// <summary>Creates the function of XPath 3.0 and 3.1: the 3.1 rules and the FODF error codes.</summary>
    /// <param name="namespaces">The namespaces that resolve a prefix of the decimal format name, <see langword="null"/> for none.</param>
    /// <returns>The function.</returns>
    public static FormatNumberFunction ForXPath3(INamespaceContext? namespaces = null) =>
        new(false, false, namespaces, NumberPictureRules.Xpath31);

    /// <summary>
    /// Creates the function of XPath 4.0: the 4.0 rules, the FODF error codes, and a third argument that is a decimal format name or an
    /// option map (<see cref="DecimalFormatOptions"/>).
    /// </summary>
    /// <returns>The function.</returns>
    public static FormatNumberFunction ForXPath4() => new(false, false, null, NumberPictureRules.Xpath40, xpath4: true);

    /// <summary>
    /// Creates the function of the XSLT 3.0 host in a 2.0 static context: the 3.1 rules and the FODF error codes, so the exponent separator
    /// of the decimal format is read.
    /// </summary>
    /// <param name="namespaces">The namespaces that resolve a prefix of the decimal format name, <see langword="null"/> for none.</param>
    /// <returns>The function.</returns>
    public static FormatNumberFunction ForXslt30(INamespaceContext? namespaces = null) =>
        new(false, true, namespaces, NumberPictureRules.Xpath31);

    /// <summary>Creates the function of the XSLT 2.0 host: the XSLT 2.0 rules and the XTDE error codes.</summary>
    /// <param name="namespaces">The namespaces that resolve a prefix of the decimal format name, <see langword="null"/> for none.</param>
    /// <returns>The function.</returns>
    public static FormatNumberFunction ForXslt20(INamespaceContext? namespaces = null) =>
        new(true, false, namespaces, NumberPictureRules.Xslt20);

    /// <inheritdoc />
    /// <exception cref="XPathException">
    /// The decimal format name is invalid or unknown (FODF1280, XTDE1280), the slot is empty for a named format (XPDY0002), or the picture
    /// string or the decimal format breaks a rule (FODF1310, XTDE1310).
    /// </exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        var rules = _rules;

        var format = ResolveFormat(invocation.Context, arguments, rules);
        _ = arguments[1][0].TryGetString(out var text);
        var valid = ReferenceEquals(format, DecimalFormatModel.Default)
            ? Pictures[(int)rules].TryGet(text!, Parsers[(int)rules], out var picture, out var problem)
            : NumberPictureParser.TryParse(text!, format, rules, out picture, out problem);
        if (!valid)
        {
            throw FormatNumberErrors.InvalidPicture(_xslt20, problem!);
        }

        var number = arguments[0].IsEmpty ? XdmItem.FromDouble(double.NaN) : arguments[0][0];
        Span<char> initial = stackalloc char[InitialLength];
        var builder = new TextBuilder(initial, invocation.Context.Limits);
        try
        {
            NumberFormatter.Format(in number, picture!, format, ref builder, rules == NumberPictureRules.Xpath40);
            invocation.Result = XdmSequence.Create(XdmItem.FromString(builder.ToString()));
        }
        finally
        {
            builder.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }

    private static PictureCache<NumberPicture>.Parser DefaultParser(NumberPictureRules rules) =>
        (string text, out NumberPicture? picture, out string? problem) =>
            NumberPictureParser.TryParse(text, DecimalFormatModel.Default, rules, out picture, out problem);

    private DecimalFormatModel ResolveFormat(
        XPathEvaluationContext context,
        ReadOnlySpan<XdmSequence> arguments,
        NumberPictureRules rules
    )
    {
        var provider = context.Host.DecimalFormats;
        XPathDecimalFormat? declared;
        string? name = null;
        XPathQName? qualified = null;
        DecimalFormatOptions? options = null;
        if (arguments.Length > 2 && !arguments[2].IsEmpty)
        {
            if (!_xpath4)
            {
                _ = arguments[2][0].TryGetString(out name);
            }
            else if (XdmMap.TryRead(arguments[2], out var map))
            {
                options = DecimalFormatOptions.Read(map!, context);
                qualified = options.FormatName;
                name = qualified?.LocalName;
            }
            else
            {
                name = DecimalFormatOptions.Text(arguments[2], context);
            }
        }

        // XPath 3: an empty name is the unnamed format. XSLT 2.0 has no empty name: the empty string is not a QName.
        if (name is not null && (_xslt20 || qualified is not null || name.Trim(' ', '\t', '\r', '\n').Length > 0))
        {
            var qname = qualified.GetValueOrDefault();
            if (qualified is null && !DecimalFormatName.TryParse(name, _xslt20, _namespaces, out qname))
            {
                throw FormatNumberErrors.UnknownFormat(_xslt20, name);
            }

            // A named format lives in the slot, as every host slot is a requirement of the function that reads it (#123, AP11).
            if (provider is null)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPDY0002);
            }

            if (!provider.TryGetDecimalFormat(qname, out declared) || declared is null)
            {
                throw FormatNumberErrors.UnknownFormat(_xslt20, name);
            }
        }
        else if (provider is null || !provider.TryGetDecimalFormat(default, out declared) || declared is null)
        {
            if (options is not { HasProperties: true })
            {
                return DecimalFormatModel.Default;
            }

            declared = new XPathDecimalFormat();
        }

        var overridden = options is { HasProperties: true };
        if (overridden)
        {
            declared = options!.ApplyTo(declared);
        }

        return DecimalFormatModel.TryCreate(declared, rules, out var model, out var problem) ? model!
            : overridden ? throw FormatNumberErrors.InvalidProperty(problem!)
            : throw FormatNumberErrors.InvalidPicture(_xslt20, problem);
    }

    // An unprefixed decimal format name is in no namespace: the default element namespace does not apply.
    private sealed class PrefixedNamespaces(INamespaceContext inner) : INamespaceContext
    {
        public bool TryResolvePrefix(ReadOnlySpan<char> prefix, out string? namespaceName)
        {
            if (prefix.IsEmpty)
            {
                namespaceName = null;
                return false;
            }

            return inner.TryResolvePrefix(prefix, out namespaceName);
        }
    }
}
