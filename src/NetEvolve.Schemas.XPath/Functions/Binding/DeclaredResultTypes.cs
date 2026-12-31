namespace NetEvolve.Schemas.XPath.Functions.Binding;

using System;
using System.Collections.Concurrent;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// Binds the result types that a registration file declares as sequence type text in the notation of the Functions and Operators
/// signatures, for example <c>xs:string?</c>, <c>xs:integer*</c>, or <c>xs:numeric?</c>. The text is parsed and bound once and cached.
/// </summary>
/// <remarks>The text binds in an XPath 3.1 static context with the <c>xs</c> prefix, so that <c>xs:numeric</c> resolves; a text that only the XPath 4.0 grammar reads (<c>jnode()*</c>) binds in an XPath 4.0 static context. A type that is not an atomic or item type of the library raises the static error of the binding.</remarks>
internal static class DeclaredResultTypes
{
    private const string XsNamespace = "http://www.w3.org/2001/XMLSchema";

    private static readonly XPathStaticContext Context = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V31)
        .WithNamespace("xs", XsNamespace)
        .Build();

    private static readonly XPathStaticContext Context40 = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .WithNamespace("xs", XsNamespace)
        .Build();

    private static readonly ConcurrentDictionary<string, SequenceTypeInfo> Cache = new(StringComparer.Ordinal);

    /// <summary>Binds a result type.</summary>
    /// <param name="text">The sequence type text.</param>
    /// <returns>The type.</returns>
    /// <exception cref="ArgumentException"><paramref name="text"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="text"/> is not a sequence type.</exception>
    public static SequenceTypeInfo Bind(string text)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);

        return Cache.GetOrAdd(text, Parse);
    }

    private static SequenceTypeInfo Parse(string text)
    {
        // The built-in record types and xs:error bind under XPath 4.0 only.
        var onlyVersion40 = text.Contains("-record", StringComparison.Ordinal) || text == "xs:error";
        if (
            !onlyVersion40
            && XPathParser.TryParse($"() instance of {text}".AsSpan(), XPathVersion.V31, out var expression, out _)
            && expression is InstanceOfExpression instance
        )
        {
            return SequenceTypeInfo.Bind(instance.Type, Context);
        }

        // Only the XPath 4.0 grammar reads jnode(...), and only its static context knows the record types.
        if (
            XPathParser.TryParse($"() instance of {text}".AsSpan(), XPathVersion.V40, out var expression40, out _)
            && expression40 is InstanceOfExpression instance40
        )
        {
            return SequenceTypeInfo.Bind(instance40.Type, Context40);
        }

        throw new InvalidOperationException($"The declared result type '{text}' is not a sequence type.");
    }
}
