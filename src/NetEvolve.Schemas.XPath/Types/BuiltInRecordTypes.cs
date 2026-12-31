namespace NetEvolve.Schemas.XPath.Types;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// The built-in labeled record types (XPath and XQuery Functions and Operators 4.0 draft, "Built-in labeled record types",
/// qt4cg/qtspecs commit f0c99407a0db5b0f23fe892f2c6a66602aaece49). They are in the function namespace, are in scope in every XPath 4.0
/// static context, and have no constructor function. The fields and their types are those of the function catalog.
/// </summary>
/// <remarks>
/// Limitations: the values of the map of <c>fn:element-to-map-plan</c> are not labeled. The key type <c>(xs:integer | xs:string)</c>
/// of the two group maps is written <c>xs:anyAtomicType</c>, because the parser accepts only a type name as the key of a map type.
/// </remarks>
internal static class BuiltInRecordTypes
{
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    private const string ScalarPlan = "enum('integer', 'decimal', 'double', 'boolean', 'string'";

    private static readonly XPathStaticContext Statics = new XPathStaticContext.Builder()
        .WithVersion(XPathVersion.V40)
        .WithNamespace("fn", FunctionNamespace)
        .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
        .Build();

    private static readonly Dictionary<XPathQName, LabeledRecordType> Types = Create();

    /// <summary>Looks a built-in record type up.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="type">The type when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the name is a built-in record type.</returns>
    public static bool TryGet(XPathQName name, out LabeledRecordType type) => Types.TryGetValue(name, out type!);

    /// <summary>Gets a built-in record type that a function labels its result with.</summary>
    /// <param name="local">The local name.</param>
    /// <returns>The type.</returns>
    /// <exception cref="InvalidOperationException">No built-in record type has the name.</exception>
    public static LabeledRecordType Get(string local) =>
        Types.TryGetValue(new XPathQName(FunctionNamespace, local), out var type)
            ? type
            : throw new InvalidOperationException($"The built-in record type fn:{local} is not defined.");

    private static Dictionary<XPathQName, LabeledRecordType> Create()
    {
        var types = new Dictionary<XPathQName, LabeledRecordType>();

        Add(
            "uri-structure-record",
            ("uri", "xs:string?"),
            ("scheme", "xs:string?"),
            ("absolute", "xs:boolean?"),
            ("hierarchical", "xs:boolean?"),
            ("authority", "xs:string?"),
            ("userinfo", "xs:string?"),
            ("host", "xs:string?"),
            ("port", "xs:integer?"),
            ("path", "xs:string?"),
            ("query", "xs:string?"),
            ("fragment", "xs:string?"),
            ("path-segments", "xs:string*"),
            ("query-parameters", "map(xs:string, xs:string*)?"),
            ("filepath", "xs:string?")
        );
        Add(
            "element-conversion-plan-record",
            (
                "layout",
                "enum('empty', 'empty-plus', 'simple', 'simple-plus', 'list', 'list-plus', 'record', 'sequence', 'mixed', 'xml', 'error', 'deep-skip')"
            ),
            ("child", "xs:string?"),
            ("type", $"{ScalarPlan})?")
        );
        Add("attribute-conversion-plan-record", ("type", $"{ScalarPlan}, 'skip')?"));
        Add(
            "error-details-record",
            ("code", "xs:QName"),
            ("description", "xs:string?"),
            ("value", "item()*"),
            ("module", "xs:string?"),
            ("line-number", "xs:integer?"),
            ("column-number", "xs:integer?"),
            ("stack-trace", "xs:string?"),
            ("additional", "item()*")
        );
        Add(
            "location-record",
            ("system-id", "xs:anyURI?"),
            ("public-id", "xs:string?"),
            ("line-number", "xs:integer?"),
            ("column-number", "xs:integer?")
        );
        Add(
            "schema-type-record",
            ("name", "xs:QName?"),
            ("is-simple", "xs:boolean"),
            ("base-type", "fn() as fn:schema-type-record?"),
            ("primitive-type", "(fn() as fn:schema-type-record)?"),
            ("variety", "enum('atomic', 'list', 'union', 'empty', 'simple', 'element-only', 'mixed')?"),
            ("members", "(fn() as fn:schema-type-record*)?"),
            ("simple-content-type", "(fn() as fn:schema-type-record)?"),
            ("matches", "(fn($v as xs:anyAtomicType) as xs:boolean)?"),
            ("constructor", "(fn($v as xs:anyAtomicType?) as xs:anyAtomicType*)?")
        );
        Add(
            "compiled-regex-record",
            ("pattern", "xs:string"),
            ("flags", "xs:string"),
            ("matches", "fn($s as xs:string) as xs:boolean"),
            ("tokenize", "fn($s as xs:string) as xs:string*"),
            (
                "replace",
                "fn($s as xs:string, $r as (xs:string | fn($m as xs:untypedAtomic, $g as map(xs:anyAtomicType, xs:untypedAtomic)) as item()?)?) as xs:string"
            ),
            ("analyze-string", "fn($s as xs:string) as element(fn:analyze-string-result)"),
            ("matching-segments", "fn($s as xs:string) as fn:matching-segment-record*")
        );
        Add(
            "matching-segment-record",
            ("substring", "xs:string"),
            ("position", "xs:integer"),
            ("groups", "map(xs:anyAtomicType, fn:captured-group-record)")
        );
        Add(
            "captured-group-record",
            ("value", "xs:string"),
            ("position", "xs:integer"),
            ("nr", "xs:integer"),
            ("name", "xs:string?")
        );
        Add(
            "load-xquery-module-record",
            ("variables", "map(xs:QName, item()*)"),
            ("functions", "map(xs:QName, map(xs:integer, fn(*)))")
        );
        Add(
            "dateTime-record",
            ("year", "xs:integer?"),
            ("month", "xs:integer?"),
            ("day", "xs:integer?"),
            ("hours", "xs:integer?"),
            ("minutes", "xs:integer?"),
            ("seconds", "xs:decimal?"),
            ("timezone", "xs:dayTimeDuration?")
        );
        Add(
            "parsed-csv-structure-record",
            ("columns", "xs:string*"),
            ("column-index", "map(xs:string, xs:integer)?"),
            ("rows", "array(xs:string)*"),
            ("get", "fn($r as xs:integer, $c as (xs:integer | xs:string)) as xs:string")
        );
        Add(
            "random-number-generator-record",
            ("number", "xs:double"),
            ("next", "fn() as fn:random-number-generator-record"),
            ("permute", "fn($s as item()*) as item()*"),
            ("take", "fn($count as xs:nonNegativeInteger) as xs:double*")
        );
        Add("division-record", ("quotient", "xs:decimal"), ("remainder", "xs:decimal"));
        Add(
            "sort-key-record",
            ("key", "(fn($item as item()) as xs:anyAtomicType*)?"),
            ("collation", "xs:string?"),
            ("order", "enum('ascending', 'descending')?")
        );
        Add(
            "array-sort-key-record",
            ("key", "(fn($member as item()*) as xs:anyAtomicType*)?"),
            ("collation", "xs:string?"),
            ("order", "enum('ascending', 'descending')?")
        );
        Add(
            "validation-result-record",
            ("is-valid", "xs:boolean"),
            ("typed-node", "xnode()?"),
            ("error-details", "map(*)*")
        );

        return types;

        void Add(string local, params (string Name, string Type)[] fields)
        {
            var name = new XPathQName(FunctionNamespace, local);
            var labeled = new LabeledRecordField[fields.Length];
            for (var i = 0; i < fields.Length; i++)
            {
                labeled[i] = new(fields[i].Name, Parse(fields[i].Type), false, null);
            }

            types.Add(name, new LabeledRecordType(name, null, labeled, () => Statics));
        }
    }

    // The type is parsed as the right operand of instance of; the texts are fixed, so the parse cannot fail.
    private static SequenceType Parse(string text) =>
        XPathParser.TryParse($"() instance of {text}".AsSpan(), XPathVersion.V40, out var tree, out var diagnostic)
        && tree is InstanceOfExpression { Type: { } type }
            ? type
            : throw new InvalidOperationException($"'{text}' is not a sequence type: {diagnostic.Message}");
}
