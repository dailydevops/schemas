namespace NetEvolve.Schemas.XPath.Casting.Core;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>xs:error($value as xs:anyAtomicType? := .) as xs:error?</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407, 2026-12-15):
/// the type <c>xs:error</c> has no value, so the empty sequence gives the empty sequence and every other value is FORG0001.
/// </summary>
internal sealed class ErrorConstructorFunction : XPathFunction
{
    private static readonly XPathParameterType[] Parameters = [new(XPathItemType.AnyAtomic, Occurrence.ZeroOrOne)];

    /// <summary>Initializes a new instance of the <see cref="ErrorConstructorFunction"/> class.</summary>
    public ErrorConstructorFunction()
        : base(new XPathQName(XdmTypes.SchemaNamespace, "error"), 1, 1, Parameters) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (invocation.Arguments[0].Count == 0)
        {
            invocation.Result = XdmSequence.Empty;
            return XPathEvaluationStatus.Ok;
        }

        invocation.Diagnostic = XPathDiagnostic.Create(XPathErrorCodes.FORG0001);
        return XPathEvaluationStatus.Error;
    }
}
