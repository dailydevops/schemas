namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using System.Numerics;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Formatting;
using NetEvolve.Schemas.XPath.Formatting.Numbers;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>format-integer</c> in two arities (Functions and Operators 3.1, 4.6): the integer formatted with a picture string. The empty
/// sequence gives the zero-length string. The picture is read by <see cref="IntegerPicture"/>, the digits are written by
/// <see cref="IntegerFormatter"/>.
/// </summary>
/// <remarks>
/// Limitations: the words and the ordinals exist in English, German, French, Spanish, Italian, and Dutch (<see cref="IntegerWordsRegistry"/>);
/// any other language is English, which the specification permits; the output does not depend on the culture of the operating system.
/// </remarks>
internal sealed class FormatIntegerFunction : XPathFunction
{
    private static readonly PictureCache<IntegerPicture> Pictures = new();

    // The same picture text means something else with a radix, so the caches are separate.
    private static readonly PictureCache<IntegerPicture> RadixPictures = new();

    private readonly bool _xpath4;

    /// <summary>Initializes a new instance of the <see cref="FormatIntegerFunction"/> class.</summary>
    /// <param name="xpath4">Whether the function is the one of XPath 4.0, which reads a radix in the picture.</param>
    public FormatIntegerFunction(bool xpath4 = false)
        : base(
            new XPathQName(XPathStaticContext.Default.DefaultFunctionNamespace, "format-integer"),
            2,
            3,
            [
                new XPathParameterType(XPathItemType.Integer, Occurrence.ZeroOrOne),
                new XPathParameterType(XPathItemType.String, Occurrence.ExactlyOne),
                new XPathParameterType(XPathItemType.String, Occurrence.ZeroOrOne),
            ]
        ) => _xpath4 = xpath4;

    /// <inheritdoc />
    public override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40 : XPathVersionMask.V30 | XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="XPathException">The picture string is not valid (FODF1310).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        if (arguments[0].IsEmpty)
        {
            invocation.Result = XdmSequence.Create(XdmItem.FromString(string.Empty));
            return XPathEvaluationStatus.Ok;
        }

        _ = arguments[1][0].TryGetString(out var text);
        var valid = _xpath4
            ? RadixPictures.TryGet(text!, IntegerPicture.TryParseWithRadix, out var picture, out var problem)
            : Pictures.TryGet(text!, IntegerPicture.TryParse, out picture, out problem);
        if (!valid)
        {
            throw FormatNumberErrors.InvalidPicture(false, problem);
        }

        // The function conversion has made the argument one xs:integer.
        _ = arguments[0][0].TryGetBigInteger(out var value);
        string? language = null;
        if (arguments.Length > 2 && !arguments[2].IsEmpty)
        {
            _ = arguments[2][0].TryGetString(out language);
        }

        invocation.Result = XdmSequence.Create(
            XdmItem.FromString(IntegerFormatter.Format(value, picture!, IntegerWordsRegistry.Resolve(language)))
        );
        return XPathEvaluationStatus.Ok;
    }
}
