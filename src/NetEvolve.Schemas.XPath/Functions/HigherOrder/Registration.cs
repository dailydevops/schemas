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
    private const XPathVersionMask V30Up = XPathVersionMask.V30 | XPathVersionMask.V31;

    private static readonly XPathParameterType One = new(XPathItemType.Item, Occurrence.ExactlyOne);
    private static readonly XPathParameterType Items = new(XPathItemType.Item, Occurrence.ZeroOrMore);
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

        // The function parameters, for the static typing pass: the conversion at run time is item().
        builder.DeclareParameter("for-each", 1, "function(item()) as item()*");
        builder.DeclareParameter("filter", 1, "function(item()) as xs:boolean");
        builder.DeclareParameter("for-each-pair", 2, "function(item(), item()) as item()*");
    }
}
