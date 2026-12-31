namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A dynamic call with keyword arguments (XPath 4.0). The names are known only for an inline function; the grammar has no
/// keyword argument for a function reference or a built-in function, so that call raises XPST0003. Any other function item, an
/// unknown or repeated name, and a skipped parameter raise XPTY0004. ponytail: no default values for a skipped parameter.
/// </summary>
internal sealed class KeywordDynamicCallNode : ExecutableNode
{
    private readonly ExecutableNode _function;
    private readonly ExecutableNode[] _positional;
    private readonly XPathQName[] _names;
    private readonly ExecutableNode[] _values;
    private readonly SourceSpan _location;

    public KeywordDynamicCallNode(
        ExecutableNode function,
        ExecutableNode[] positional,
        XPathQName[] names,
        ExecutableNode[] values,
        SourceSpan location
    )
    {
        _function = function;
        _positional = positional;
        _names = names;
        _values = values;
        _location = location;
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var function = FunctionInvoker.Require(_function.Evaluate(context), _location);
        if (function is not InlineFunction inline)
        {
            // The grammar has no keyword argument for a function reference or a built-in function.
            throw function is NamedFunction
                ? XPathErrors.Exception(XPathErrorCodes.XPST0003, _location.Offset, _location.Length)
                : Error();
        }

        var slots = new int[_names.Length];
        var arity = _positional.Length;
        for (var i = 0; i < slots.Length; i++)
        {
            slots[i] = inline.IndexOfParameter(_names[i]);
            if (slots[i] < _positional.Length)
            {
                throw Error();
            }

            arity = Math.Max(arity, slots[i] + 1);
        }

        var arguments = new XdmSequence[arity];
        var filled = new bool[arity];
        for (var i = 0; i < _positional.Length; i++)
        {
            arguments[i] = _positional[i].Evaluate(context);
            filled[i] = true;
        }

        for (var i = 0; i < slots.Length; i++)
        {
            arguments[slots[i]] = _values[i].Evaluate(context);
            filled[slots[i]] = true;
        }

        return Array.TrueForAll(filled, static f => f)
            ? FunctionInvoker.Call(function, context, arguments, _location)
            : throw Error();
    }

    private XPathException Error() =>
        XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length);
}
