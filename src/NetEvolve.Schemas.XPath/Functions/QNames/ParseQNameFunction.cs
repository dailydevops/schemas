namespace NetEvolve.Schemas.XPath.Functions.QNames;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:parse-QName($value as xs:string?) as xs:QName?</c> (Functions and Operators 4.0): the QName that an EQName denotes. An
/// unprefixed name is in no namespace, and a prefix is resolved in the namespaces of the static context.
/// </summary>
/// <remarks>
/// The URI of a URIQualifiedName is whitespace normalized like the one of an expression. The registry binds a copy that holds the
/// namespaces of the static context when it resolves the call; the one in the default catalog knows no prefix.
/// </remarks>
internal sealed class ParseQNameFunction : QNameFunction
{
    private static readonly char[] Whitespace = [' ', '\t', '\r', '\n'];

    private readonly INamespaceContext _namespaces;

    /// <summary>Initializes a new instance of the <see cref="ParseQNameFunction"/> class without a static context.</summary>
    public ParseQNameFunction()
        : this(NoNamespaceContext.Instance) { }

    /// <summary>Initializes a new instance of the <see cref="ParseQNameFunction"/> class.</summary>
    /// <param name="namespaces">The namespaces that resolve a prefix.</param>
    /// <exception cref="ArgumentNullException"><paramref name="namespaces"/> is <see langword="null"/>.</exception>
    public ParseQNameFunction(INamespaceContext namespaces)
        : base("parse-QName", 1, 1, [OptionalString])
    {
        ArgumentNullException.ThrowIfNull(namespaces);

        _namespaces = namespaces;
    }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    /// <exception cref="XPathException">The value is no EQName, or has a prefix without a URI (FOCA0002), or its prefix is not bound (FONS0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (invocation.Arguments[0].IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        var name = Text(invocation.Arguments[0]).Trim(Whitespace);
        string? uri = null;
        if (name.StartsWith("Q{", StringComparison.Ordinal))
        {
            var close = name.AsSpan().IndexOf('}');
            if (close < 0 || name.AsSpan(2, close - 2).IndexOf('{') >= 0)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOCA0002);
            }

            uri = ExpressionParser.NormalizeBracedUri(name.AsSpan(2, close - 2));
            name = name.Substring(close + 1);
        }

        if (XsdQName.Scan(name.AsSpan(), out var colon, out _) != DatatypeError.None)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOCA0002);
        }

        var prefix = colon < 0 ? null : name.Substring(0, colon);
        if (prefix is not null)
        {
            if (uri is null)
            {
                uri = _namespaces.TryResolvePrefix(prefix.AsSpan(), out var bound)
                    ? bound
                    : throw XPathErrors.Exception(XPathErrorCodes.FONS0004);
            }
            else if (uri.Length == 0)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOCA0002);
            }
        }

        var parsed = new XsdQName(string.IsNullOrEmpty(uri) ? null : uri, name.Substring(colon + 1));
        invocation.Result = XdmSequence.Create(XdmItem.FromQName(new XdmQName(parsed, prefix)));
        return XPathEvaluationStatus.Ok;
    }
}
