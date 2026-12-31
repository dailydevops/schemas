namespace NetEvolve.Schemas.XPath.Functions.Binding;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// The parameter and result types that Functions and Operators 4.0 declares for built-in functions (qt4cg/qtspecs commit f0c99407, <c>function-catalog.xml</c>, as the keyword
/// test set <c>misc-BuiltInKeywords</c> of the pinned QT4 suite spells them), for a function item under XPath 4.0. Under XPath 4.0 a function test requires the same parameter
/// types as the function item, so a function item reports these types and not the wider ones that the function converts its arguments to. XPath 3.1 and lower never read this
/// table. A function is keyed like <see cref="FunctionParameterNames"/>: the local name of an fn function, otherwise the prefix, a colon, and the local name. The longest
/// signature of a function is listed; a call with fewer arguments takes the leading types. Not listed are the functions whose callback types the callback signature tests of XPath 4.0 declare on their own (<c>fold-left</c>, <c>fold-right</c>, <c>scan</c>, <c>sort-with</c>, and the array forms of the first two).
/// </summary>
internal static class BuiltInSignatures40
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    // concat takes the type of its only parameter for every argument.
    private const string Variadic = "concat";

    private static readonly Dictionary<string, (string[] Parameters, string Result)> Table = new(StringComparer.Ordinal)
    {
        ["array:append"] = (["array(*)", "item()*"], "array(*)"),
        ["array:build"] = (["item()*", "(fn($item as item(), $pos as xs:integer) as item()*)?"], "array(*)"),
        ["array:empty"] = (["array(*)"], "xs:boolean"),
        ["array:filter"] = (["array(*)", "fn($member as item()*, $pos as xs:integer) as xs:boolean?"], "array(*)"),
        ["array:foot"] = (["array(*)"], "item()*"),
        ["array:for-each"] = (["array(*)", "fn($member as item()*, $pos as xs:integer) as item()*"], "array(*)"),
        ["array:for-each-pair"] = (
            ["array(*)", "array(*)", "fn($member1 as item()*, $member2 as item()*, $pos as xs:integer) as item()*"],
            "array(*)"
        ),
        ["array:get"] = (["array(*)", "xs:integer", "item()*"], "item()*"),
        ["array:head"] = (["array(*)"], "item()*"),
        ["array:index-of"] = (["array(*)", "item()*", "xs:string?"], "xs:integer*"),
        ["array:index-where"] = (
            ["array(*)", "fn($member as item()*, $pos as xs:integer) as xs:boolean?"],
            "xs:integer*"
        ),
        ["array:insert-before"] = (["array(*)", "xs:integer", "item()*"], "array(*)"),
        ["array:items"] = (["array(*)"], "item()*"),
        ["array:join"] = (["array(*)*"], "array(*)"),
        ["array:put"] = (["array(*)", "xs:integer", "item()*"], "array(*)"),
        ["array:remove"] = (["array(*)", "xs:integer*"], "array(*)"),
        ["array:reverse"] = (["array(*)"], "array(*)"),
        ["array:size"] = (["array(*)"], "xs:integer"),
        ["array:slice"] = (["array(*)", "xs:integer?", "xs:integer?", "xs:integer?"], "array(*)"),
        ["array:sort"] = (["array(*)", "xs:string?", "(fn($member as item()*) as xs:anyAtomicType*)?"], "array(*)"),
        ["array:sort-with"] = (
            ["array(*)", "(fn($member1 as item()*, $member2 as item()*) as xs:integer)+"],
            "array(*)"
        ),
        ["array:split"] = (["array(*)"], "array(*)*"),
        ["array:subarray"] = (["array(*)", "xs:integer", "xs:integer?"], "array(*)"),
        ["array:tail"] = (["array(*)"], "array(*)"),
        ["array:trunk"] = (["array(*)"], "array(*)"),
        ["analyze-string"] = (["xs:string?", "xs:string", "xs:string?"], "element(fn:analyze-string-result)"),
        ["apply"] = (["fn(*)", "array(*)"], "item()*"),
        ["char"] = (["(xs:string | xs:integer)"], "xs:string"),
        ["collation"] = (["map(*)"], "xs:string"),
        ["collation-key"] = (["xs:string", "xs:string?"], "xs:base64Binary"),
        ["collection"] = (["xs:anyURI?", "map(*)?"], "item()*"),
        ["concat"] = (["xs:anyAtomicType*"], "xs:string"),
        ["contains"] = (["xs:string?", "xs:string?", "xs:string?"], "xs:boolean"),
        ["contains-subsequence"] = (
            ["item()*", "item()*", "(fn($item1 as item(), $item2 as item()) as xs:boolean?)?"],
            "xs:boolean"
        ),
        ["contains-token"] = (["xs:string*", "xs:string", "xs:string?"], "xs:boolean"),
        ["csv-to-xml"] = (["xs:string?", "map(*)?"], "document-node(fn:csv)?"),
        ["current-dateTime"] = ([], "xs:dateTimeStamp"),
        ["data"] = (["item()*"], "xs:anyAtomicType*"),
        ["day-from-dateTime"] = (
            ["(xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?"],
            "xs:integer?"
        ),
        ["days-in-month"] = (["(xs:dateTime | xs:date | xs:gYearMonth)?"], "xs:integer?"),
        ["deep-equal"] = (["item()*", "item()*", "(xs:string | map(*))?"], "xs:boolean"),
        ["distinct-values"] = (["xs:anyAtomicType*", "xs:string?"], "xs:anyAtomicType*"),
        ["duration-to-seconds"] = (["xs:dayTimeDuration?"], "xs:decimal?"),
        ["element-to-map"] = (["(document-node(*) | element())?", "map(*)?"], "map(xs:string, item()?)?"),
        ["element-to-map-plan"] = (
            ["(document-node() | element())*"],
            "map( xs:string, ( fn:element-conversion-plan-record | fn:attribute-conversion-plan-record ) )"
        ),
        ["ends-with"] = (["xs:string?", "xs:string?", "xs:string?"], "xs:boolean"),
        ["ends-with-subsequence"] = (
            ["item()*", "item()*", "(fn($item1 as item(), $item2 as item()) as xs:boolean?)?"],
            "xs:boolean"
        ),
        ["expanded-QName"] = (["xs:QName?"], "xs:string?"),
        ["format-number"] = (["xs:numeric?", "xs:string", "(xs:string | map(*))?"], "xs:string"),
        ["function-annotations"] = (["fn(*)"], "map(xs:QName, xs:anyAtomicType*)*"),
        ["function-lookup"] = (["xs:QName", "xs:integer"], "fn(*)?"),
        ["hash"] = (["(xs:string | xs:hexBinary | xs:base64Binary)?", "xs:string?", "map(*)?"], "xs:hexBinary?"),
        ["hours-from-dateTime"] = (
            ["(xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?"],
            "xs:integer?"
        ),
        ["html-doc"] = (["xs:string?", "map(*)?"], "document-node(*:html)?"),
        ["idref"] = (["xs:string*", "xnode()"], "xnode()*"),
        ["in-scope-namespaces"] = (["element()"], "map((xs:NCName | enum('')), xs:anyURI)"),
        ["in-scope-prefixes"] = (["element()"], "xs:string*"),
        ["invisible-xml"] = (["(xs:string | element(Q{}ixml))?", "map(*)?"], "fn($input as xs:string) as item()"),
        ["jkey"] = (["jnode()?"], "xs:anyAtomicType?"),
        ["json-doc"] = (["xs:string?", "map(*)?"], "item()?"),
        ["json-to-xml"] = (["xs:string?", "map(*)?"], "document-node(fn:*)?"),
        ["jtree"] = (["item()*"], "jnode(())"),
        ["local-name-from-QName"] = (["xs:QName?"], "xs:NCName?"),
        ["map-to-element"] = (["map(*)?", "map(*)?"], "element()?"),
        ["minutes-from-dateTime"] = (
            ["(xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?"],
            "xs:integer?"
        ),
        ["month-from-dateTime"] = (
            ["(xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?"],
            "xs:integer?"
        ),
        ["namespace-uri-for-prefix"] = (["(xs:NCName | enum(''))?", "element()"], "xs:anyURI?"),
        ["namespace-uri-from-QName"] = (["xs:QName?"], "xs:anyURI?"),
        ["normalize-space"] = (["xs:anyAtomicType?"], "xs:string"),
        ["normalize-unicode"] = (["xs:string?", "xs:string?"], "xs:string"),
        ["op"] = (["xs:string"], "fn(item()*, item()*) as item()*"),
        ["pad-string"] = (["xs:anyAtomicType?", "xs:integer", "map(*)?"], "xs:string"),
        ["parse-html"] = (["(xs:string | xs:hexBinary | xs:base64Binary)?", "map(*)?"], "document-node(*:html)?"),
        ["parse-json"] = (["xs:string?", "map(*)?"], "item()?"),
        ["partial-apply"] = (["fn(*)", "map(xs:integer, item()*)"], "fn(*)"),
        ["prefix-from-QName"] = (["xs:QName?"], "xs:NCName?"),
        ["build-dateTime"] = (
            ["fn:dateTime-record"],
            "(xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?"
        ),
        ["build-uri"] = (["fn:uri-structure-record", "map(*)?"], "xs:string"),
        ["csv-doc"] = (["xs:string?", "map(*)?"], "fn:parsed-csv-structure-record?"),
        ["divide-decimals"] = (["xs:decimal", "xs:decimal", "xs:integer?"], "fn:division-record"),
        ["error"] = (["xs:QName?", "xs:string?", "item()*"], "xs:error"),
        ["load-xquery-module"] = (["xs:string", "map(*)?"], "fn:load-xquery-module-record"),
        ["location"] = (["xnode()?"], "fn:location-record?"),
        ["matching-segments"] = (["xs:string?", "xs:string", "xs:string?"], "fn:matching-segment-record*"),
        ["parse-csv"] = (["xs:string?", "map(*)?"], "fn:parsed-csv-structure-record?"),
        ["parse-uri"] = (["xs:string?", "map(*)?"], "fn:uri-structure-record?"),
        ["parts-of-dateTime"] = (
            ["(xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?"],
            "fn:dateTime-record?"
        ),
        ["random-number-generator"] = (["xs:anyAtomicType?"], "fn:random-number-generator-record"),
        ["regex"] = (["xs:string", "xs:string?"], "fn:compiled-regex-record"),
        ["remove"] = (["item()*", "xs:integer*"], "item()*"),
        ["replicate"] = (["item()*", "xs:nonNegativeInteger"], "item()*"),
        ["resolve-QName"] = (["xs:string?", "element()"], "xs:QName?"),
        ["resolve-uri"] = (["xs:string?", "xs:string?"], "xs:anyURI?"),
        ["round"] = (
            [
                "xs:numeric?",
                "xs:integer?",
                "enum('floor', 'ceiling', 'toward-zero', 'away-from-zero', 'half-to-floor', 'half-to-ceiling', 'half-toward-zero', 'half-away-from-zero', 'half-to-even')?",
            ],
            "xs:numeric?"
        ),
        ["round-half-to-even"] = (["xs:numeric?", "xs:integer?"], "xs:numeric?"),
        ["seconds"] = (["xs:decimal?"], "xs:dayTimeDuration?"),
        ["seconds-from-dateTime"] = (
            ["(xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?"],
            "xs:decimal?"
        ),
        ["starts-with"] = (["xs:string?", "xs:string?", "xs:string?"], "xs:boolean"),
        ["starts-with-subsequence"] = (
            ["item()*", "item()*", "(fn($item1 as item(), $item2 as item()) as xs:boolean?)?"],
            "xs:boolean"
        ),
        ["string-join"] = (["xs:anyAtomicType*", "xs:string?"], "xs:string"),
        ["string-length"] = (["xs:anyAtomicType?"], "xs:integer"),
        ["subsequence"] = (["item()*", "xs:numeric", "xs:numeric?"], "item()*"),
        ["substring"] = (["xs:string?", "xs:numeric", "xs:numeric?"], "xs:string"),
        ["substring-after"] = (["xs:string?", "xs:string?", "xs:string?"], "xs:string"),
        ["substring-before"] = (["xs:string?", "xs:string?", "xs:string?"], "xs:string"),
        ["timezone-from-dateTime"] = (
            ["(xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?"],
            "xs:dayTimeDuration?"
        ),
        ["trace"] = (["item()*", "xs:string?"], "item()*"),
        ["transform"] = (["map(*)"], "map(*)"),
        ["trim-space"] = (["xs:anyAtomicType?", "map(*)?"], "xs:string"),
        ["unix-dateTime"] = (["xs:integer?"], "xs:dateTimeStamp"),
        ["update"] = (
            [
                "(node() | map(*) | array(*))",
                "fn($node as node()) as node()*",
                "map(enum('delete', 'replace', 'replace-value', 'rename', 'insert-before', 'insert-after'), item()*)",
            ],
            "(node() | map(*) | array(*))"
        ),
        ["uri-collection"] = (["xs:anyURI?", "map(*)?"], "xs:anyURI*"),
        ["xml-to-json"] = (["xnode()?", "map(*)?"], "xs:string?"),
        ["year-from-dateTime"] = (
            ["(xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?"],
            "xs:integer?"
        ),
        ["map:build"] = (
            [
                "item()*",
                "(fn($item as item(), $pos as xs:integer) as xs:anyAtomicType*)?",
                "(fn($item as item(), $pos as xs:integer) as item()*)?",
                "map(*)?",
            ],
            "map(*)"
        ),
        ["map:contains"] = (["map(*)", "xs:anyAtomicType"], "xs:boolean"),
        ["map:empty"] = (["map(*)"], "xs:boolean"),
        ["map:entries"] = (["map(*)"], "map(*)*"),
        ["map:filter"] = (
            ["map(*)", "fn($key as xs:anyAtomicType, $value as item()*, $pos as xs:integer) as xs:boolean?"],
            "map(*)"
        ),
        ["map:for-each"] = (
            ["map(*)", "fn($key as xs:anyAtomicType, $value as item()*, $pos as xs:integer) as item()*"],
            "item()*"
        ),
        ["map:get"] = (["map(*)", "xs:anyAtomicType", "item()*"], "item()*"),
        ["map:items"] = (["map(*)"], "item()*"),
        ["map:keys"] = (["map(*)"], "xs:anyAtomicType*"),
        ["map:merge"] = (["map(*)*", "map(*)?"], "map(*)"),
        ["map:put"] = (["map(*)", "xs:anyAtomicType", "item()*"], "map(*)"),
        ["map:remove"] = (["map(*)", "xs:anyAtomicType*"], "map(*)"),
        ["map:size"] = (["map(*)"], "xs:integer"),
        ["math:pow"] = (["xs:double?", "xs:numeric"], "xs:double?"),
    };

    /// <summary>Gets the signature of a built-in function under XPath 4.0.</summary>
    /// <param name="function">The function.</param>
    /// <param name="arity">The arity, within the range of the function.</param>
    /// <param name="signature">The signature.</param>
    /// <returns><see langword="true"/> when the table lists the function and the arity fits its signature; otherwise <see langword="false"/>, and the declared types of the function stand.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="function"/> is <see langword="null"/>.</exception>
    internal static bool TryGet(XPathFunction function, int arity, out FunctionSignature? signature)
    {
        ArgumentNullException.ThrowIfNull(function);

        signature = null;
        if (function is HostFunctionAdapter || !Table.TryGetValue(KeyOf(function), out var entry))
        {
            return false;
        }

        var variadic = string.Equals(function.Name.LocalName, Variadic, StringComparison.Ordinal);
        if (arity > entry.Parameters.Length && !variadic)
        {
            return false;
        }

        var parameters = new SequenceTypeInfo[arity];
        for (var i = 0; i < parameters.Length; i++)
        {
            parameters[i] = DeclaredResultTypes.Bind(entry.Parameters[Math.Min(i, entry.Parameters.Length - 1)]);
        }

        signature = new FunctionSignature(parameters, DeclaredResultTypes.Bind(entry.Result));
        return true;
    }

    /// <summary>Gets the keys of the table, for a test that every type binds.</summary>
    /// <returns>The keys.</returns>
    internal static IEnumerable<string> Keys() => Table.Keys;

    /// <summary>Gets every type text of an entry: the parameters, then the result.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The type texts.</returns>
    internal static IEnumerable<string> TypesOf(string key)
    {
        var (parameters, result) = Table[key];
        foreach (var parameter in parameters)
        {
            yield return parameter;
        }

        yield return result;
    }

    private static string KeyOf(XPathFunction function)
    {
        var name = function.Name;
        return name.NamespaceName switch
        {
            FunctionNamespace => name.LocalName,
            FunctionNamespace + "/map" => "map:" + name.LocalName,
            FunctionNamespace + "/array" => "array:" + name.LocalName,
            FunctionNamespace + "/math" => "math:" + name.LocalName,
            _ => string.Empty,
        };
    }
}
