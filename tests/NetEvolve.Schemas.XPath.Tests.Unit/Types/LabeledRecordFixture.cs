namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A static context with synthetic labeled record types, as a host language would declare them, and a runner for expressions over it.
/// The types are created once, so a name always resolves to the same declaration, as the identity of a labeled record type requires.
/// </summary>
internal static class LabeledRecordFixture
{
    public const string Uri = "urn:test:records";

    private static readonly Table Types = new();

    public static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .WithNamespace("t", Uri)
        .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
        .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
        .WithLabeledRecordTypes(Types)
        .WithNamedItemTypes(new Aliases())
        .Build();

    static LabeledRecordFixture()
    {
        var person = Types.Add("person", null, Field("name", "xs:string"), Field("age", "xs:integer", () => One(18)));
        _ = Types.Add(
            "student",
            person,
            Field("name", "xs:string"),
            Field("age", "xs:integer", () => One(18)),
            Field("school", "xs:string?")
        );
        _ = Types.Add("twin-a", null, Field("x", "xs:integer"));
        _ = Types.Add("twin-b", null, Field("x", "xs:integer"));
        _ = Types.Add("list", null, Field("value", "item()*"), Field("next", "t:list?"));
        _ = Types.Add("tree", null, Field("label", "xs:string"), Field("kids", "t:forest"));
        _ = Types.Add("forest", null, Field("trees", "t:tree*"));
        _ = Types.Add(
            "tagged",
            null,
            Field("kind", "xs:string", () => XdmSequence.Create(XdmItem.FromString("k")), isFixed: true),
            Field("n", "xs:integer")
        );
        _ = Types.Add(
            "range",
            null,
            static map => Int(map, "lo") <= Int(map, "hi"),
            Field("lo", "xs:integer"),
            Field("hi", "xs:integer")
        );
        _ = Types.Add("measure", null, Field("v", "xs:double"));
        _ = Types.Add("with-map", null, Field("m", "map(xs:string, xs:integer)"));
        _ = Types.Add("with-array", null, Field("a", "array(xs:integer)"));
        _ = Types.Add("with-choice", null, Field("c", "(xs:integer | xs:boolean)"));
        _ = Types.Add("with-enum", null, Field("e", "enum('red', 'green')"));
        _ = Types.Add("with-record", null, Field("r", "record(x as xs:integer)"));
        _ = Types.Add("with-items", null, Field("m", "map(xs:string, xs:integer)*"));
        // The prefix q is bound only in the context of the field, as for a field that a derived type inherits from another module.
        _ = Types.Add(
            "own-context",
            null,
            Field("n", "q:integer", context: () =>
                Statics.ToBuilder().WithNamespace("q", "http://www.w3.org/2001/XMLSchema").Build()
            )
        );
        var kinded = Types.Add(
            "kinded",
            null,
            Field("kind", "xs:string", () => XdmSequence.Create(XdmItem.FromString("k")), isFixed: true),
            Field("n", "xs:integer")
        );
        _ = Types.Add(
            "kinded-a",
            kinded,
            Field("kind", "xs:string", () => XdmSequence.Create(XdmItem.FromString("k")), isFixed: true),
            Field("n", "xs:integer"),
            Field("a", "xs:string?")
        );
        _ = Types.Add(
            "kinded-b",
            kinded,
            Field("kind", "xs:string", () => XdmSequence.Create(XdmItem.FromString("k")), isFixed: true),
            Field("n", "xs:integer"),
            Field("b", "xs:string?")
        );
    }

    /// <summary>Gets a declared type by its local name.</summary>
    public static LabeledRecordType TypeNamed(string name)
    {
        _ = Types.TryGet(new XPathQName(Uri, name), out var type);
        return type;
    }

    public static XdmSequence Evaluate(string expression)
    {
        var compiled = TryCompile(expression, out var diagnostic)
            ?? throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return compiled.Evaluate(context);
    }

    public static string Run(string expression) => ArithmeticFixture.Describe(Evaluate(expression));

    public static string Code(string expression, bool staticTyping = false)
    {
        var compiled = TryCompile(expression, out var diagnostic, staticTyping);
        if (compiled is null)
        {
            return diagnostic.QName.LocalName;
        }

        try
        {
            using var context = new XPathEvaluationContext();
            _ = compiled.Evaluate(context);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    /// <summary>Gets the label of the single map that an expression returns, <see langword="null"/> for a plain map.</summary>
    public static string? LabelOf(string expression)
    {
        var result = Evaluate(expression);
        _ = XdmMap.TryRead(result, out var map);
        return map!.Label?.Name.LocalName;
    }

    /// <summary>Gets the keys of the single map that an expression returns, in entry order.</summary>
    public static string KeysOf(string expression)
    {
        _ = XdmMap.TryRead(Evaluate(expression), out var map);
        var keys = new List<string>();
        foreach (var entry in map!.Entries())
        {
            _ = entry.Key.TryGetString(out var key);
            keys.Add(key!);
        }

        return string.Join(',', keys);
    }

    private static CompiledExpression? TryCompile(
        string expression,
        out XPathDiagnostic diagnostic,
        bool staticTyping = false
    )
    {
        if (!XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out diagnostic))
        {
            throw new InvalidOperationException($"The test expression does not parse: {diagnostic.Code}");
        }

        _ = ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            staticTyping ? Statics.ToBuilder().WithStaticTyping().Build() : Statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out diagnostic
        );
        return compiled;
    }

    private static XdmSequence One(long value) => XdmSequence.Create(XdmItem.FromInteger(value));

    private static long Int(XdmMap map, string name)
    {
        _ = map.TryGet(XdmItem.FromString(name), out var value);
        _ = value[0].TryGetInteger(out var number);
        return (long)number;
    }

    private static LabeledRecordField Field(
        string name,
        string type,
        Func<XdmSequence>? initializer = null,
        bool isFixed = false,
        Func<XPathStaticContext>? context = null
    )
    {
        _ = XPathParser.TryParse($"() instance of {type}", XPathVersion.V40, out var tree, out _);
        return new(
            name,
            ((InstanceOfExpression)tree!).Type,
            isFixed,
            initializer is null ? null : _ => initializer(),
            context
        );
    }

    // A named item type that stands for a labeled record type.
    private sealed class Aliases : IXPathNamedItemTypes
    {
        public bool TryGet(XPathQName name, out ItemType itemType, out XPathStaticContext declaration)
        {
            itemType = null!;
            declaration = Statics;
            if (name != new XPathQName(Uri, "human"))
            {
                return false;
            }

            _ = XPathParser.TryParse("() instance of t:person", XPathVersion.V40, out var tree, out _);
            itemType = ((InstanceOfExpression)tree!).Type.ItemType!;
            return true;
        }
    }

    private sealed class Table : IXPathLabeledRecordTypes
    {
        private readonly Dictionary<XPathQName, LabeledRecordType> _types = [];

        public LabeledRecordType Add(string name, LabeledRecordType? baseType, params LabeledRecordField[] fields) =>
            Add(name, baseType, null, fields);

        public LabeledRecordType Add(
            string name,
            LabeledRecordType? baseType,
            Func<XdmMap, bool>? constraint,
            params LabeledRecordField[] fields
        )
        {
            var type = new LabeledRecordType(
                new(Uri, name),
                baseType,
                fields,
                () => Statics,
                constraint is null ? null : (map, _) => constraint(map)
            );
            _types.Add(type.Name, type);
            return type;
        }

        public bool TryGet(XPathQName name, out LabeledRecordType type) => _types.TryGetValue(name, out type!);
    }
}
