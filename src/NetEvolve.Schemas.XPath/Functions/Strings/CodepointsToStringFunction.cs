namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using NetEvolve.Schemas.Xml.Text.CharClasses;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>
/// <c>fn:codepoints-to-string</c> (Functions and Operators 1.0, 7.2.3): the string of the code points of the argument. A value that is not
/// a character of XML (production 2: a control character other than tab, line feed, and carriage return, a surrogate, U+FFFE, U+FFFF,
/// or a value above U+10FFFF) is FOCH0001. XPath 4.0 permits the characters of XML 1.1 instead: the control characters U+0001 to U+001F
/// other than the three above are valid there as well, and only U+0000, the surrogates, U+FFFE, U+FFFF, and a value above U+10FFFF remain FOCH0001 (#3470).
/// </summary>
internal sealed class CodepointsToStringFunction : TextFunction
{
    private const int InitialBuffer = 256;
    private readonly XPathVersionMask _versions;

    /// <summary>Initializes a new instance of the <see cref="CodepointsToStringFunction"/> class.</summary>
    /// <param name="versions">The language versions of this registration; a registration of XPath 4.0 permits the characters of XML 1.1.</param>
    public CodepointsToStringFunction(XPathVersionMask versions = XPathVersionMask.All)
        : base("codepoints-to-string", 1, 1, [Integers]) => _versions = versions;

    /// <inheritdoc />
    public override XPathVersionMask Versions => _versions;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var codePoints = invocation.Arguments[0];
        Span<char> initial = stackalloc char[InitialBuffer];
        var xml11 = _versions == XPathVersionMask.V40;
        var builder = new TextBuilder(initial, invocation.Context.Limits);
        try
        {
            for (var i = 0; i < codePoints.Count; i++)
            {
                // An integer beyond 64 bits has no value to read and is out of range as well.
                if (
                    !codePoints[i].TryGetInteger(out var value)
                    || value < 0
                    || value > 0x10FFFF
                    || !(xml11 ? XmlCharClass.IsChar11((int)value) : XmlCharClass.IsChar((int)value))
                )
                {
                    throw XPathErrors.Exception(XPathErrorCodes.FOCH0001);
                }

                builder.AppendCodePoint((int)value);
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
