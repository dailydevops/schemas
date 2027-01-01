namespace NetEvolve.Schemas.XPath.Functions.HigherOrder;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// The registration file of the higher-order group: its module initializer stages <see cref="Register"/> into the default catalog (#123,
/// AP8, option B). The group holds <c>fn:for-each</c>, <c>fn:filter</c>, <c>fn:fold-left</c>, <c>fn:fold-right</c>,
/// <c>fn:for-each-pair</c> (XPath 3.0 on), and <c>fn:sort</c> in three arities and <c>fn:apply</c> (XPath 3.1 on).
/// </summary>
internal static class Registration
{
    private const XPathVersionMask V40 = XPathVersionMask.V40;
    private const XPathVersionMask V30Up = XPathVersionMask.V30 | XPathVersionMask.V31;

    private static readonly XPathParameterType One = new(XPathItemType.Item, Occurrence.ExactlyOne);
    private static readonly XPathParameterType Items = new(XPathItemType.Item, Occurrence.ZeroOrMore);
    private static readonly XPathParameterType Collation = new(XPathItemType.String, Occurrence.ZeroOrOne);
    private static readonly XPathParameterType OptionalItem = new(XPathItemType.Item, Occurrence.ZeroOrOne);
    private static readonly XPathParameterType Text = new(XPathItemType.String, Occurrence.ExactlyOne);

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

        // The functions that Functions and Operators 4.0 adds, and the changed signatures of the existing ones (#50, #2776). A changed signature
        // is a V40 overload that comes before the unchanged V30/V31 one, because the first match wins and XPath 4.0 sees the functions of
        // XPath 3.1 as well; the V30/V31 entries below keep their bodies.
        builder.Add(new HigherOrderFunction("for-each", 2, [Items, One], V40, Xpath4HigherOrderBodies.ForEach));
        builder.Add(new HigherOrderFunction("filter", 2, [Items, One], V40, Xpath4HigherOrderBodies.Filter));
        builder.Add(
            new HigherOrderFunction("fold-left", 3, [Items, Items, One], V40, Xpath4HigherOrderBodies.FoldLeft)
        );
        builder.Add(
            new HigherOrderFunction("fold-right", 3, [Items, Items, One], V40, Xpath4HigherOrderBodies.FoldRight)
        );
        builder.Add(
            new HigherOrderFunction("for-each-pair", 3, [Items, Items, One], V40, Xpath4HigherOrderBodies.ForEachPair)
        );
        builder.Add(
            new HigherOrderFunction("sort", 1, [Items, Collation, OptionalItem], V40, Xpath4HigherOrderBodies.Sort)
        );
        builder.Add(new HigherOrderFunction("apply", 2, [One, One], V40, Xpath4HigherOrderBodies.Apply));
        builder.Add(new HigherOrderFunction("while-do", 3, [Items, One, One], V40, Xpath4HigherOrderBodies.WhileDo));
        builder.Add(new HigherOrderFunction("do-until", 3, [Items, One, One], V40, Xpath4HigherOrderBodies.DoUntil));
        builder.Add(new HigherOrderFunction("every", 1, [Items, OptionalItem], V40, Xpath4HigherOrderBodies.Every));
        builder.Add(new HigherOrderFunction("some", 1, [Items, OptionalItem], V40, Xpath4HigherOrderBodies.Some));
        builder.Add(new HigherOrderFunction("index-where", 2, [Items, One], V40, Xpath4HigherOrderBodies.IndexWhere));
        builder.Add(new HigherOrderFunction("take-while", 2, [Items, One], V40, Xpath4HigherOrderBodies.TakeWhile));
        builder.Add(new HigherOrderFunction("drop-while", 2, [Items, One], V40, Xpath4HigherOrderBodies.DropWhile));
        builder.Add(new HigherOrderFunction("partition", 2, [Items, One], V40, Xpath4HigherOrderBodies.Partition));
        builder.Add(new HigherOrderFunction("scan", 3, [Items, Items, One], V40, Xpath4HigherOrderBodies.Scan));
        builder.Add(
            new HigherOrderFunction(
                "highest",
                1,
                [Items, Collation, OptionalItem],
                V40,
                Xpath4HigherOrderBodies.Highest
            )
        );
        builder.Add(
            new HigherOrderFunction("lowest", 1, [Items, Collation, OptionalItem], V40, Xpath4HigherOrderBodies.Lowest)
        );
        builder.Add(new HigherOrderFunction("sort-by", 2, [Items, Items], V40, Xpath4HigherOrderBodies.SortBy));
        builder.Add(new HigherOrderFunction("sort-with", 2, [Items, Items], V40, Xpath4HigherOrderBodies.SortWith));
        builder.Add(new HigherOrderFunction("partial-apply", 2, [One, One], V40, Xpath4HigherOrderBodies.PartialApply));
        builder.Add(new HigherOrderFunction("op", 1, [Text], V40, Xpath4HigherOrderBodies.Op));
        builder.Add(
            new HigherOrderFunction(
                "transitive-closure",
                2,
                [OptionalItem, One],
                V40,
                Xpath4HigherOrderBodies.TransitiveClosure
            )
        );
        builder.Add(
            new HigherOrderFunction("function-annotations", 1, [One], V40, Xpath4HigherOrderBodies.FunctionAnnotations)
        );

        builder.Add(new HigherOrderFunction("for-each", 2, [Items, One], V30Up, HigherOrderBodies.ForEach));
        builder.Add(new HigherOrderFunction("filter", 2, [Items, One], V30Up, HigherOrderBodies.Filter));
        builder.Add(new HigherOrderFunction("fold-left", 3, [Items, Items, One], V30Up, HigherOrderBodies.FoldLeft));
        builder.Add(new HigherOrderFunction("fold-right", 3, [Items, Items, One], V30Up, HigherOrderBodies.FoldRight));
        builder.Add(
            new HigherOrderFunction("for-each-pair", 3, [Items, Items, One], V30Up, HigherOrderBodies.ForEachPair)
        );
        builder.Add(
            new HigherOrderFunction("sort", 1, [Items, Collation, One], XPathVersionMask.V31, HigherOrderBodies.Sort)
        );
        builder.Add(new HigherOrderFunction("apply", 2, [One, One], XPathVersionMask.V31, HigherOrderBodies.Apply));

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("apply", "item()*");
        builder.Declare("filter", "item()*");
        builder.Declare("fold-left", "item()*");
        builder.Declare("fold-right", "item()*");
        builder.Declare("for-each", "item()*");
        builder.Declare("for-each-pair", "item()*");
        builder.Declare("sort", "item()*");
        builder.Declare("while-do", "item()*");
        builder.Declare("do-until", "item()*");
        builder.Declare("every", "xs:boolean");
        builder.Declare("some", "xs:boolean");
        builder.Declare("index-where", "xs:integer*");
        builder.Declare("take-while", "item()*");
        builder.Declare("drop-while", "item()*");
        builder.Declare("partition", "array(*)*");
        builder.Declare("scan", "array(*)*");
        builder.Declare("highest", "item()*");
        builder.Declare("lowest", "item()*");
        builder.Declare("sort-by", "item()*");
        builder.Declare("sort-with", "item()*");
        builder.Declare("partial-apply", "function(*)");
        builder.Declare("op", "function(*)");
        builder.Declare("transitive-closure", "node()*");
        builder.Declare("function-annotations", "map(*)*");

        // The function parameters, for the static typing pass: the conversion at run time is item().
        // The parameter is fn(*), which the conversion type item() cannot express; the typing pass reads it, so a branch that is no function item is a static type error.
        builder.DeclareParameter("function-annotations", 0, "function(*)", V40);
        builder.DeclareParameter("for-each", 1, "function(item()) as item()*", V30Up);
        builder.DeclareParameter("filter", 1, "function(item()) as xs:boolean", V30Up);
        builder.DeclareParameter("for-each-pair", 2, "function(item(), item()) as item()*", V30Up);

        // The callback signatures of the XPath 4.0 draft (qt4cg/qtspecs f0c99407) for the V40 overloads: the position is the last parameter, and a callback
        // may declare fewer parameters than the draft passes, which the bodies allow (#2973).
        builder.DeclareParameter("for-each", 1, "function(item(), xs:integer) as item()*", V40);
        builder.DeclareParameter("filter", 1, "function(item(), xs:integer) as xs:boolean?", V40);
        builder.DeclareParameter("fold-left", 2, "function(item()*, item(), xs:integer) as item()*", V40);
        builder.DeclareParameter("fold-right", 2, "function(item(), item()*, xs:integer) as item()*", V40);
        builder.DeclareParameter("for-each-pair", 2, "function(item(), item(), xs:integer) as item()*", V40);
        builder.DeclareParameter("sort", 2, "(function(item()) as xs:anyAtomicType*)?", V40);
        builder.DeclareParameter("while-do", 1, "function(item()*, xs:integer) as xs:boolean?", V40);
        builder.DeclareParameter("while-do", 2, "function(item()*, xs:integer) as item()*", V40);
        builder.DeclareParameter("do-until", 1, "function(item()*, xs:integer) as item()*", V40);
        builder.DeclareParameter("do-until", 2, "function(item()*, xs:integer) as xs:boolean?", V40);
        builder.DeclareParameter("every", 1, "(function(item(), xs:integer) as xs:boolean?)?", V40);
        builder.DeclareParameter("some", 1, "(function(item(), xs:integer) as xs:boolean?)?", V40);
        builder.DeclareParameter("index-where", 1, "function(item(), xs:integer) as xs:boolean?", V40);
        builder.DeclareParameter("take-while", 1, "function(item(), xs:integer) as xs:boolean?", V40);
        builder.DeclareParameter("drop-while", 1, "function(item(), xs:integer) as xs:boolean?", V40);
        builder.DeclareParameter("partition", 1, "function(item()*, item(), xs:integer) as xs:boolean?", V40);
        builder.DeclareParameter("scan", 2, "function(item()*, item()) as item()*", V40);
        builder.DeclareParameter("highest", 2, "(function(item()) as xs:anyAtomicType*)?", V40);
        builder.DeclareParameter("lowest", 2, "(function(item()) as xs:anyAtomicType*)?", V40);
        builder.DeclareParameter("sort-with", 1, "(function(item(), item()) as xs:integer)*", V40);
        builder.DeclareParameter("transitive-closure", 0, "node()?", V40);
        builder.DeclareParameter("transitive-closure", 1, "function(node()) as node()*", V40);
    }
}
