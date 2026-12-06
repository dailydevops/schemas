namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// The result types that the signatures of the Functions and Operators give to the built-in functions whose result does not depend on the
/// arity or on the argument types, so that a named function reference matches a function test with a covariant result type
/// (XPath 3.1, 2.5.5.7).
/// </summary>
/// <remarks>Limitation: this table is the fallback for a function whose registration declares no result type (see <see cref="XPathFunction.DeclaredResult"/>); a function that neither declares nor lists a result type keeps <c>item()*</c>, so a function test that names a narrower result type does not match it.</remarks>
internal static class BuiltInResultTypes
{
    private static readonly Dictionary<string, SequenceTypeInfo> Table = Create();

    /// <summary>Finds the declared result type of a built-in function.</summary>
    /// <param name="function">The function.</param>
    /// <returns>The result type; <c>item()*</c> when the function is not listed or does not belong to the function namespace.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="function"/> is <see langword="null"/>.</exception>
    public static SequenceTypeInfo Of(XPathFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);

        return
            string.Equals(function.Name.NamespaceName, FunctionItemFunction.FnNamespace, StringComparison.Ordinal)
            && Table.TryGetValue(function.Name.LocalName, out var type)
            ? type
            : SequenceTypeInfo.AnyItems;
    }

    private static Dictionary<string, SequenceTypeInfo> Create()
    {
        var table = new Dictionary<string, SequenceTypeInfo>(StringComparer.Ordinal);
        Add(
            table,
            XPathItemType.Boolean,
            Occurrence.ExactlyOne,
            "true",
            "false",
            "not",
            "boolean",
            "empty",
            "exists",
            "contains",
            "starts-with",
            "ends-with",
            "matches",
            "deep-equal",
            "lang"
        );
        Add(table, XPathItemType.Integer, Occurrence.ExactlyOne, "count", "string-length", "position", "last");
        Add(table, XPathItemType.Double, Occurrence.ExactlyOne, "number");
        Add(
            table,
            XPathItemType.String,
            Occurrence.ExactlyOne,
            "concat",
            "string-join",
            "substring",
            "substring-before",
            "substring-after",
            "normalize-space",
            "normalize-unicode",
            "upper-case",
            "lower-case",
            "translate",
            "string",
            "replace",
            "name",
            "local-name",
            "encode-for-uri",
            "iri-to-uri",
            "escape-html-uri",
            "codepoints-to-string"
        );
        Add(table, XPathItemType.String, Occurrence.ZeroOrMore, "tokenize");
        Add(table, XPathItemType.Integer, Occurrence.ZeroOrMore, "string-to-codepoints", "index-of");
        Add(table, XPathItemType.DateTime, Occurrence.ExactlyOne, "current-dateTime");
        Add(table, XPathItemType.Date, Occurrence.ExactlyOne, "current-date");
        Add(table, XPathItemType.Time, Occurrence.ExactlyOne, "current-time");
        return table;
    }

    private static void Add(
        Dictionary<string, SequenceTypeInfo> table,
        XPathItemType itemType,
        Occurrence occurrence,
        params string[] names
    )
    {
        var type = SequenceTypeInfo.FromParameter(new XPathParameterType(itemType, occurrence));
        for (var i = 0; i < names.Length; i++)
        {
            table[names[i]] = type;
        }
    }
}
