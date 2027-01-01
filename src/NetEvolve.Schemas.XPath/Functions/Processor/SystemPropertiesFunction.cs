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
/// QNames in no namespace. A feature flag states what this package does, not what the specification allows: the XSD version is 1.1, whose
/// rules the casts of XPath 4.0 follow; <c>schema-aware</c> is <see langword="true"/> for XPath, whose host adds schema components with
/// <c>XPathStaticContext.Builder.WithSchemaProvider</c>, and <see langword="false"/> for XQuery, which rejects <c>import schema</c>; the two
/// DTD flags stay <see langword="false"/>; the two dynamic language flags are <see langword="true"/> while the context carries the provider
/// of the function; the file library is supported while the host has granted file access (<c>XPathEvaluationContext.FileAccess</c>), which is all that the value tells.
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
        Add("xsd-version", XdmItem.FromDecimal(new XsdDecimal(11, 1)));
        Add("product-name", XdmItem.FromString("NetEvolve.Schemas.XPath"));
        Add("product-version", XdmItem.FromString(ProductVersion));
        Add("schema-aware", XdmItem.FromBoolean(!context.SchemaImportRejected));
        Add("accepts-typed-data", XdmItem.FromBoolean(true));
        Add("supports-xinclude", XdmItem.FromBoolean(true));
        Add("supports-dtd-validation", XdmItem.FromBoolean(true));
        Add("supports-dtd-attribute-typing", XdmItem.FromBoolean(true));
        Add("supports-invisible-xml", XdmItem.FromBoolean(true));
        Add("supports-dynamic-xquery", XdmItem.FromBoolean(context.ModuleProvider is not null));
        Add("supports-dynamic-xslt", XdmItem.FromBoolean(context.Host.Transform is not null));
        Add("supports-binary-library", XdmItem.FromBoolean(true));
        Add("supports-file-library", XdmItem.FromBoolean(context.FileAccess is not null));
        Add("supports-arithmetic-mode-decimal", XdmItem.FromBoolean(false));

        invocation.Result = map.ToSequence();
        return XPathEvaluationStatus.Ok;

        void Add(string name, XdmItem value) =>
            map = map.Put(XdmItem.FromQName(new XdmQName(new XsdQName(null, name), null)), XdmSequence.Create(value));
    }
}
