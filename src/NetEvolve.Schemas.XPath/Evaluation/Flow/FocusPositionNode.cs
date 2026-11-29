namespace NetEvolve.Schemas.XPath.Evaluation.Flow;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The executable form of the built-in <c>fn:position</c> call: the focus position as <c>xs:integer</c>, raising XPDY0002 when the focus is absent, exactly like the function.</summary>
internal sealed class FocusPositionNode : ExecutableNode
{
    /// <inheritdoc />
    /// <exception cref="System.ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="XPathException">The focus is absent (XPDY0002).</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        System.ArgumentNullException.ThrowIfNull(context);

        return context.ContextItem is null
            ? throw XPathErrors.Exception(XPathErrorCodes.XPDY0002)
            : XdmSequence.Create(XdmItem.FromInteger(context.Position));
    }
}
