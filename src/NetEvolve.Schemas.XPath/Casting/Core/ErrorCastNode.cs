namespace NetEvolve.Schemas.XPath.Casting.Core;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The executable form of <c>E cast as xs:error</c> and <c>E castable as xs:error</c> (XPath 4.0): the type has no value, so no value can be cast to it.</summary>
/// <remarks>
/// The operand is atomized. The empty sequence gives the empty sequence with the optional marker and XPTY0004 without it, and more than one item is
/// XPTY0004. A single value is FORG0001, because the cast has no value to give. <c>castable as</c> is true only for the empty sequence with the optional marker,
/// and raises no error of the cast; an error of the operand itself propagates.
/// </remarks>
internal sealed class ErrorCastNode : ExecutableNode
{
    private readonly ExecutableNode _operand;
    private readonly bool _allowsEmpty;
    private readonly bool _castable;
    private readonly SourceSpan _location;

    /// <summary>Initializes a new instance of the <see cref="ErrorCastNode"/> class.</summary>
    /// <param name="operand">The operand.</param>
    /// <param name="allowsEmpty">Whether the optional marker is present.</param>
    /// <param name="castable"><see langword="true"/> for <c>castable as</c>, <see langword="false"/> for <c>cast as</c>.</param>
    /// <param name="location">The location of the expression, reported with a dynamic error.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="operand"/> is <see langword="null"/>.</exception>
    public ErrorCastNode(ExecutableNode operand, bool allowsEmpty, bool castable, SourceSpan location)
    {
        ArgumentNullException.ThrowIfNull(operand);

        _operand = operand;
        _allowsEmpty = allowsEmpty;
        _castable = castable;
        _location = location;
    }

    /// <summary>Gets the operand.</summary>
    public ExecutableNode Operand => _operand;

    /// <inheritdoc />
    /// <exception cref="XPathException">The operand is not the empty sequence with the optional marker (XPTY0004 for no item or several, FORG0001 for one).</exception>
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var value = XPathAtomization.Atomize(_operand.Evaluate(context), context.Annotations);
        if (_castable)
        {
            return XdmSequence.Create(XdmItem.FromBoolean(value.Count == 0 && _allowsEmpty));
        }

        if (value.Count == 0 && _allowsEmpty)
        {
            return XdmSequence.Empty;
        }

        throw XPathErrors.Exception(
            value.Count == 1 ? XPathErrorCodes.FORG0001 : XPathErrorCodes.XPTY0004,
            _location.Offset,
            _location.Length
        );
    }
}
