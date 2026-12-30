namespace NetEvolve.Schemas.XPath.Functions.Processor;

using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:system-properties() as map(xs:QName, xs:anyAtomicType)</c> (Functions and Operators 4.0): the built-in properties, keyed by
/// QNames in no namespace. A feature flag states what this package does, not what the specification allows: the XSD version is that of
/// the casting rules (1.0); <c>fn:parse-xml</c> rejects the <c>xinclude</c> and <c>dtd-validation</c> options, so the three flags of
/// XInclude and DTD support are <see langword="false"/> although <c>fn:doc</c> reads the options; the two dynamic language flags are
/// <see langword="true"/> while the context carries the provider of the function.
/// </summary>
/// <remarks>Limitation: the properties of the XSLT namespace, which an XSLT host adds, are not part of the map.</remarks>
internal sealed class SystemPropertiesFunction : XPathFunction
{
    private static readonly string ProductVersion = typeof(SystemPropertiesFunction)
        .Assembly.GetName()
        .Version?.ToString()
        ?? "0.0.0.0";

    public SystemPropertiesFunction()
        : base(new XPathQName(XPathStaticContext.Default.DefaultFunctionNamespace, "system-properties"), 0, 0, []) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var context = invocation.Context;
        var map = XdmMap.Empty;
        Add("xpath-version", XdmItem.FromDecimal(new XsdDecimal(4, 0)));
        Add("xsd-version", XdmItem.FromDecimal(new XsdDecimal(1, 0)));
        Add("product-name", XdmItem.FromString("NetEvolve.Schemas.XPath"));
        Add("product-version", XdmItem.FromString(ProductVersion));
        Add("schema-aware", XdmItem.FromBoolean(false));
        Add("accepts-typed-data", XdmItem.FromBoolean(true));
        Add("supports-xinclude", XdmItem.FromBoolean(false));
        Add("supports-dtd-validation", XdmItem.FromBoolean(false));
        Add("supports-dtd-attribute-typing", XdmItem.FromBoolean(false));
        Add("supports-invisible-xml", XdmItem.FromBoolean(false));
        Add("supports-dynamic-xquery", XdmItem.FromBoolean(context.ModuleProvider is not null));
        Add("supports-dynamic-xslt", XdmItem.FromBoolean(context.Host.Transform is not null));
        Add("supports-binary-library", XdmItem.FromBoolean(false));
        Add("supports-file-library", XdmItem.FromBoolean(false));
        Add("supports-arithmetic-mode-decimal", XdmItem.FromBoolean(false));

        invocation.Result = map.ToSequence();
        return XPathEvaluationStatus.Ok;

        void Add(string name, XdmItem value) =>
            map = map.Put(XdmItem.FromQName(new XdmQName(new XsdQName(null, name), null)), XdmSequence.Create(value));
    }
}
