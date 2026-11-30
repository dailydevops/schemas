namespace NetEvolve.Schemas.XPath.Functions.DefaultLanguage;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:default-language() as xs:language</c> (Functions and Operators 3.1, 16.5.3): the default language of the dynamic context,
/// <c>en</c> unless the caller sets <see cref="XPathEvaluationContext.DefaultLanguage"/>. It exists from XPath 3.1 on.
/// </summary>
internal sealed class DefaultLanguageFunction : XPathFunction
{
    private static readonly XdmTypeId Language = XdmTypes.Get("language");

    /// <summary>Initializes a new instance of the <see cref="DefaultLanguageFunction"/> class.</summary>
    public DefaultLanguageFunction()
        : base(new XPathQName(XPathStaticContext.Default.DefaultFunctionNamespace, "default-language"), 0, 0, []) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V31;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        invocation.Result = XdmSequence.Create(
            XdmItem.FromString(invocation.Context.DefaultLanguage ?? "en").WithTypeId(Language)
        );
        return XPathEvaluationStatus.Ok;
    }
}
