namespace NetEvolve.Schemas.XPath.Functions.Strings;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:string-length</c> (Functions and Operators 1.0, 7.4.4): the number of code points of the argument, 0 for the empty sequence,
/// and the number of the string value of the context item without an argument. Allocates nothing for a string argument.
/// </summary>
internal sealed class StringLengthFunction : TextFunction
{
    /// <summary>Initializes a new instance of the <see cref="StringLengthFunction"/> class.</summary>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, whose argument is any atomic item, whose string value is measured.</param>
    public StringLengthFunction(bool xpath4 = false)
        : base("string-length", 0, 1, [xpath4 ? OptionalAtomic : OptionalString]) => _xpath4 = xpath4;

    private readonly bool _xpath4;

    /// <inheritdoc />
    /// <remarks>The masks must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40 : XPathVersionMask.All & ~XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var text =
            invocation.Arguments.Length == 0 ? ContextText(ref invocation)
            : _xpath4 ? AtomicText(invocation.Arguments[0])
            : Text(invocation.Arguments[0]);
        invocation.Result = XdmSequence.Create(XdmItem.FromInteger(CodePoints.Count(text.AsSpan())));
        return XPathEvaluationStatus.Ok;
    }
}
