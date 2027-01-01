namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// <c>fn:error</c> (Functions and Operators 1.0, 3.1.1): raises the error of the given code, <c>FOER0000</c> when there is none. The
/// description becomes the message; the error object travels in <see cref="XPathException.ErrorObject"/>.
/// </summary>
/// <remarks>
/// The one-argument form takes <c>xs:QName</c> exactly once in XPath 2.0 and 3.0, so the empty sequence is a type error there. XPath 3.1
/// takes <c>xs:QName?</c> (F&amp;O 3.1, 3.1.1) and raises FOER0000 for the empty sequence. XPath 4.0 also takes <c>xs:string?</c> as the description, so
/// <c>error((), (), $value)</c> carries its value. Three instances serve the three rule sets.
/// </remarks>
internal sealed class ErrorFunction : SequenceFunction
{
    private readonly bool _emptyCodeAllowed;
    private readonly bool _optionalDescription;

    /// <summary>Initializes a new instance of the <see cref="ErrorFunction"/> class.</summary>
    /// <param name="emptyCodeAllowed">Whether the one-argument form accepts the empty sequence as the code (XPath 3.1).</param>
    /// <param name="optionalDescription">Whether the description may be the empty sequence (XPath 4.0); the function then serves XPath 4.0 only.</param>
    public ErrorFunction(bool emptyCodeAllowed, bool optionalDescription = false)
        : base("error", 0, 3, [OptionalAtomic, optionalDescription ? OptionalDescription : Collation, Items])
    {
        _emptyCodeAllowed = emptyCodeAllowed;
        _optionalDescription = optionalDescription;
    }

    private static XPathParameterType OptionalDescription => new(XPathItemType.String, Occurrence.ZeroOrOne);

    /// <inheritdoc />
    public override XPathVersionMask Versions =>
        _optionalDescription ? XPathVersionMask.V40
        : _emptyCodeAllowed ? XPathVersionMask.V31
        : XPathVersionMask.V20 | XPathVersionMask.V30;

    /// <inheritdoc />
    /// <exception cref="XPathException">Always: the given code, or FOER0000; XPTY0004 when the code is no <c>xs:QName</c> or, before XPath 3.1, is the empty sequence in the one-argument form.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        var code = XPathErrorCodes.FOER0000;
        string? prefix = null;
        if (!_emptyCodeAllowed && arguments.Length == 1 && arguments[0].IsEmpty)
        {
            // The one-argument form takes xs:QName exactly once; the empty sequence is allowed only with a description.
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (arguments.Length > 0 && !arguments[0].IsEmpty)
        {
            if (!arguments[0][0].TryGetQName(out var name))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            code = new XPathErrorCode(name!.Name.NamespaceName ?? string.Empty, name.Name.LocalName);
            prefix = name.Prefix;
        }

        var message =
            arguments.Length > 1 && !arguments[1].IsEmpty && arguments[1][0].TryGetString(out var description)
                ? description!
                : null;
        // A code of the caller's own namespace is no engine condition: the exception maps it to a function error.
        throw new XPathException(
            code.ToString(),
            message ?? (XPathErrorCodes.TryGetMessage(code, out var known) ? known : code.ToString()),
            arguments.Length > 2 ? arguments[2] : null
        )
        {
            CodePrefix = prefix,
        };
    }
}
