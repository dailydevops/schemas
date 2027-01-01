namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Nodes;

/// <summary>
/// <c>fn:string-join</c> (Functions and Operators 1.0, 7.2.2): the strings of the first argument joined with the separator of the second.
/// </summary>
/// <remarks>
/// The one-argument form of XPath 3.0 is a function of its own in <c>Functions/Delta3</c>. XPath 2.0 and 3.0 take <c>xs:string*</c>
/// for the first argument; XPath 3.1 takes <c>xs:anyAtomicType*</c> (Functions and Operators 3.1, 5.4.2), so every atomized item
/// is converted to its string value, and the 3.1 form is a function of its own.
/// </remarks>
internal sealed class StringJoinFunction : TextFunction
{
    private const int InitialBuffer = 256;

    private readonly bool _atomic;

    /// <summary>Initializes a new instance of the <see cref="StringJoinFunction"/> class.</summary>
    /// <param name="atomic"><see langword="true"/> for the XPath 3.1 form, whose first argument is a sequence of atomic values.</param>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, whose separator may be the empty sequence, which stands for the zero-length string.</param>
    public StringJoinFunction(bool atomic = false, bool xpath4 = false)
        : base("string-join", 2, 2, [atomic || xpath4 ? AtomicItems : StringItems, xpath4 ? OptionalString : OneString])
    {
        _atomic = atomic;
        _xpath4 = xpath4;
    }

    private readonly bool _xpath4;

    /// <inheritdoc />
    /// <remarks>The masks must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40
        : _atomic ? XPathVersionMask.V31
        : XPathVersionMask.V20 | XPathVersionMask.V30;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var strings = invocation.Arguments[0];
        if (strings.Count < 2)
        {
            // Nothing to separate: the empty sequence gives the zero-length string, one string stays as it is.
            Return(ref invocation, strings.Count == 0 ? string.Empty : StringFunction.OfAtomic(strings[0]));
            return XPathEvaluationStatus.Ok;
        }

        var separator = Text(invocation.Arguments[1]);
        Span<char> initial = stackalloc char[InitialBuffer];
        var builder = new TextBuilder(initial, invocation.Context.Limits);
        try
        {
            for (var i = 0; i < strings.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(separator.AsSpan());
                }

                builder.Append(StringFunction.OfAtomic(strings[i]).AsSpan());
            }

            Return(ref invocation, builder.ToString());
            return XPathEvaluationStatus.Ok;
        }
        finally
        {
            builder.Dispose();
        }
    }
}
