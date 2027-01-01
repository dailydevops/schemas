namespace NetEvolve.Schemas.XPath.Functions.Arrays;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// The registration file of the array group: its module initializer stages <see cref="Register"/> into the default catalog (#123, AP8,
/// option B). The group holds the 18 functions of the <c>array</c> namespace that exist from XPath 3.1 on and the 11 that Functions and Operators 4.0 adds.
/// </summary>
internal static class Registration
{
    private const XPathVersionMask V40 = XPathVersionMask.V40;

    private static readonly XPathParameterType One = new(XPathItemType.Item, Occurrence.ExactlyOne);
    private static readonly XPathParameterType Items = new(XPathItemType.Item, Occurrence.ZeroOrMore);
    private static readonly XPathParameterType Position = new(XPathItemType.Integer, Occurrence.ExactlyOne);
    private static readonly XPathParameterType OptionalPosition = new(XPathItemType.Integer, Occurrence.ZeroOrOne);
    private static readonly XPathParameterType Positions = new(XPathItemType.Integer, Occurrence.ZeroOrMore);
    private static readonly XPathParameterType OptionalInteger = new(XPathItemType.Integer, Occurrence.ZeroOrOne);
    private static readonly XPathParameterType OptionalItem = new(XPathItemType.Item, Occurrence.ZeroOrOne);
    private static readonly XPathParameterType Collation = new(XPathItemType.String, Occurrence.ZeroOrOne);

    // Decision (#123, AP8, option B): a library registers its function groups through a module initializer, so CA2255 is suppressed in this file, once, and not in any other.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() => FunctionCatalog.Default.Stage(Register);
#pragma warning restore CA2255

    /// <summary>Adds the functions of the group.</summary>
    /// <param name="builder">The catalog builder.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    internal static void Register(FunctionCatalogBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add(new ArrayFunction("size", 1, [One], ArrayBodies.Size));
        builder.Add(new ArrayFunction("get", 2, [One, Position], ArrayBodies.Get));
        builder.Add(new ArrayFunction("put", 3, [One, Position, Items], ArrayBodies.Put));
        builder.Add(new ArrayFunction("append", 2, [One, Items], ArrayBodies.Append));
        // The length of the XPath 4.0 function may be the empty sequence; the function comes before the XPath 3.1 one, because the first match wins.
        builder.Add(new ArrayFunction("subarray", 2, [One, Position, OptionalPosition], ArrayBodies.Subarray, V40));
        builder.Add(new ArrayFunction("subarray", 2, [One, Position, Position], ArrayBodies.Subarray));
        builder.Add(new ArrayFunction("remove", 2, [One, Positions], ArrayBodies.Remove));
        builder.Add(new ArrayFunction("insert-before", 3, [One, Position, Items], ArrayBodies.InsertBefore));
        builder.Add(new ArrayFunction("head", 1, [One], ArrayBodies.Head));
        builder.Add(new ArrayFunction("tail", 1, [One], ArrayBodies.Tail));
        builder.Add(new ArrayFunction("reverse", 1, [One], ArrayBodies.Reverse));
        builder.Add(new ArrayFunction("join", 1, [Items], ArrayBodies.Join));
        // The changed signatures of Functions and Operators 4.0 (#50, #2776): a V40 overload that comes before the unchanged V31 one, because the
        // first match wins and XPath 4.0 sees the functions of XPath 3.1 as well. The callback may declare fewer parameters than the draft passes.
        builder.Add(new ArrayFunction("get", 3, [One, Position, Items], Xpath4ArrayBodies.GetOrDefault, V40));
        builder.Add(new ArrayFunction("for-each", 2, [One, One], Xpath4ArrayBodies.ForEach, V40));
        builder.Add(new ArrayFunction("filter", 2, [One, One], Xpath4ArrayBodies.Filter, V40));
        builder.Add(new ArrayFunction("fold-left", 3, [One, Items, One], Xpath4ArrayBodies.FoldLeft, V40));
        builder.Add(new ArrayFunction("fold-right", 3, [One, Items, One], Xpath4ArrayBodies.FoldRight, V40));
        builder.Add(new ArrayFunction("for-each-pair", 3, [One, One, One], Xpath4ArrayBodies.ForEachPair, V40));
        builder.Add(new ArrayFunction("sort", 1, [One, Collation, OptionalItem], Xpath4ArrayBodies.Sort, V40));
        builder.Add(new ArrayFunction("for-each", 2, [One, One], ArrayBodies.ForEach));
        builder.Add(new ArrayFunction("filter", 2, [One, One], ArrayBodies.Filter));
        builder.Add(new ArrayFunction("fold-left", 3, [One, Items, One], ArrayBodies.FoldLeft));
        builder.Add(new ArrayFunction("fold-right", 3, [One, Items, One], ArrayBodies.FoldRight));
        builder.Add(new ArrayFunction("for-each-pair", 3, [One, One, One], ArrayBodies.ForEachPair));
        builder.Add(new ArrayFunction("sort", 1, [One, Collation, One], ArrayBodies.Sort));
        builder.Add(new ArrayFunction("flatten", 1, [Items], ArrayBodies.Flatten));

        // The functions that Functions and Operators 4.0 adds; each one is visible in XPath 4.0 only (#50, #2775). array:members and
        // array:of-members are defined on JNodes (slice 5 of #3011).
        builder.Add(new ArrayFunction("empty", 1, [One], Xpath4ArrayBodies.Empty, V40));
        builder.Add(new ArrayFunction("index-of", 2, [One, Items, Collation], Xpath4ArrayBodies.IndexOf, V40));
        builder.Add(new ArrayFunction("index-where", 2, [One, One], Xpath4ArrayBodies.IndexWhere, V40));
        builder.Add(
            new ArrayFunction(
                "slice",
                1,
                [One, OptionalInteger, OptionalInteger, OptionalInteger],
                Xpath4ArrayBodies.Slice,
                V40
            )
        );
        builder.Add(new ArrayFunction("foot", 1, [One], Xpath4ArrayBodies.Foot, V40));
        builder.Add(new ArrayFunction("trunk", 1, [One], Xpath4ArrayBodies.Trunk, V40));
        builder.Add(new ArrayFunction("build", 1, [Items, OptionalItem], Xpath4ArrayBodies.Build, V40));
        builder.Add(new ArrayFunction("split", 1, [One], Xpath4ArrayBodies.Split, V40));
        builder.Add(new ArrayFunction("sort-by", 2, [One, Items], Xpath4ArrayBodies.SortBy, V40));
        builder.Add(new ArrayFunction("sort-with", 2, [One, Items], Xpath4ArrayBodies.SortWith, V40));
        builder.Add(new ArrayFunction("items", 1, [One], Xpath4ArrayBodies.Items, V40));
        builder.Add(new ArrayFunction("members", 1, [One], Xpath4ArrayBodies.Members, V40));
        builder.Add(new ArrayFunction("of-members", 1, [Items], Xpath4ArrayBodies.OfMembers, V40));

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("append", "array(*)");
        builder.Declare("filter", "array(*)");
        builder.Declare("flatten", "item()*");
        builder.Declare("fold-left", "item()*");
        builder.Declare("fold-right", "item()*");
        builder.Declare("for-each", "array(*)");
        builder.Declare("for-each-pair", "array(*)");
        builder.Declare("get", "item()*");
        builder.Declare("head", "item()*");
        builder.Declare("insert-before", "array(*)");
        builder.Declare("join", "array(*)");
        builder.Declare("put", "array(*)");
        builder.Declare("remove", "array(*)");
        builder.Declare("reverse", "array(*)");
        builder.Declare("size", "xs:integer");
        builder.Declare("sort", "array(*)");
        builder.Declare("subarray", "array(*)");
        builder.Declare("tail", "array(*)");
        builder.Declare("empty", "xs:boolean");
        builder.Declare("index-of", "xs:integer*");
        builder.Declare("index-where", "xs:integer*");
        builder.Declare("slice", "array(*)");
        builder.Declare("foot", "item()*");
        builder.Declare("trunk", "array(*)");
        builder.Declare("build", "array(*)");
        builder.Declare("split", "array(*)*");
        builder.Declare("sort-by", "array(*)");
        builder.Declare("sort-with", "array(*)");
        builder.Declare("items", "item()*");
        builder.Declare("members", "jnode()*");
        builder.Declare("of-members", "array(*)");
        builder.DeclareParameter("members", 0, "array(*)", V40);
        builder.DeclareParameter("of-members", 0, "jnode()*", V40);

        // The callback signatures of the XPath 4.0 draft (qt4cg/qtspecs f0c99407) for the V40 overloads; a callback may declare fewer parameters (#2973).
        builder.DeclareParameter("for-each", 1, "function(item()*, xs:integer) as item()*", V40);
        builder.DeclareParameter("filter", 1, "function(item()*, xs:integer) as xs:boolean?", V40);
        builder.DeclareParameter("fold-left", 2, "function(item()*, item()*, xs:integer) as item()*", V40);
        builder.DeclareParameter("fold-right", 2, "function(item()*, item()*, xs:integer) as item()*", V40);
        builder.DeclareParameter("for-each-pair", 2, "function(item()*, item()*, xs:integer) as item()*", V40);
        builder.DeclareParameter("sort", 2, "(function(item()*) as xs:anyAtomicType*)?", V40);
    }
}
