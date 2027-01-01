namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the XPath 3.0 and 3.1 function delta: its module initializer stages <see cref="Register"/> into the default
/// catalog (#123, AP8, option B). Every function here is visible from XPath 3.0 on and unknown in XPath 2.0 mode.
/// </summary>
/// <remarks>
/// Limitation: the environment of the process is never exposed (<see cref="EnvironmentFunction"/>).
/// </remarks>
internal static class Registration
{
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

        builder.Add(new HeadFunction());
        builder.Add(new TailFunction());
        builder.Add(new NodeSelectionFunction(outermost: false, generic: true));
        builder.Add(new NodeSelectionFunction(outermost: true, generic: true));
        builder.Add(new NodeSelectionFunction(outermost: false));
        builder.Add(new NodeSelectionFunction(outermost: true));
        builder.Add(new PathFunction(generic: true));
        builder.Add(new PathFunction());
        builder.Add(new HasChildrenFunction(generic: true));
        builder.Add(new HasChildrenFunction());
        builder.Add(new StringJoinItemsFunction());
        builder.Add(new StringJoinItemsFunction(atomic: true));
        builder.Add(new TokenizeWhitespaceFunction());
        builder.Add(new ContainsTokenFunction(xpath4: true));
        builder.Add(new ContainsTokenFunction());
        builder.Add(new CollationKeyFunction(xpath4: true));
        builder.Add(new CollationKeyFunction());
        // XPath 4.0: binary input, the option map, and secure external access; the V40 forms come first, the unchanged 3.1 form after them.
        builder.Add(new ParseXmlFunction(false, version40: true));
        builder.Add(new ParseXmlFunction(true));
        builder.Add(new ParseXmlFunction());
        builder.Add(new ParseXmlFragmentFunction(false, version40: true));
        builder.Add(new ParseXmlFragmentFunction(true));
        builder.Add(new ParseXmlFragmentFunction());
        // Decision 3 of #2989: under XPath 4.0 the two-argument form reads the Serialization 4.0 parameters and the csv method; the V40 overload comes first.
        builder.Add(new SerializeFunction(withParameters: false, version40: true));
        builder.Add(new SerializeFunction(withParameters: true, version40: true));
        builder.Add(new SerializeFunction(withParameters: false));
        builder.Add(new SerializeFunction(withParameters: true));
        builder.Add(new EnvironmentFunction(all: false));
        builder.Add(new EnvironmentFunction(all: true));
        // The XPath 4.0 instance comes first: an XPath 4.0 context also matches the XPath 3.1 mask, and the first match wins.
        builder.Add(new TransformFunction(default, version40: true));
        builder.Add(new TransformFunction());
        builder.Add(new LoadXQueryModuleFunction(withOptions: false, version40: true));
        builder.Add(new LoadXQueryModuleFunction(withOptions: true, version40: true));
        builder.Add(new LoadXQueryModuleFunction(withOptions: false));
        builder.Add(new LoadXQueryModuleFunction(withOptions: true));
        builder.Add(new FootFunction());
        builder.Add(new TrunkFunction());
        builder.Add(new ItemsAtFunction());
        builder.Add(new ReplicateFunction());
        builder.Add(new AllEqualFunction());
        builder.Add(new AllEqualFunction(different: true));
        builder.Add(new ParseIntegerFunction());
        builder.Add(new JTreeFunction());
        builder.Add(new JValueFunction());
        builder.Add(new JKeyFunction());
        builder.Add(new DistinctOrderedNodesFunction());
        builder.Add(new SiblingsFunction());

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        // Limitation: the result of jtree is jnode(()) and the parameter of jkey is jnode()?; the item type arrives with slice 2 of #3011.
        builder.Declare("jtree", "item()");
        builder.Declare("jkey", "xs:anyAtomicType?");
        builder.Declare("distinct-ordered-nodes", "node()*");
        builder.Declare("siblings", "node()*");
        builder.DeclareParameter("distinct-ordered-nodes", 0, "node()*");
        builder.DeclareParameter("siblings", 0, "node()?");
        builder.Declare("jvalue", "item()*");
        builder.Declare("head", "item()?");
        builder.Declare("tail", "item()*");
        builder.Declare("foot", "item()?");
        builder.Declare("trunk", "item()*");
        builder.Declare("items-at", "item()*");
        builder.Declare("replicate", "item()*");
        builder.Declare("all-equal", "xs:boolean");
        builder.Declare("all-different", "xs:boolean");
        builder.Declare("parse-integer", "xs:integer?");
        builder.Declare("innermost", "node()*");
        // The XPath 4.0 forms take any generic node, and the parameter is checked in the body; the declared type is the one of the draft.
        builder.DeclareParameter("innermost", 0, "node()*", XPathVersionMask.V40);
        builder.DeclareParameter("outermost", 0, "node()*", XPathVersionMask.V40);
        builder.Declare("outermost", "node()*");
        builder.Declare("path", "xs:string?");
        builder.DeclareParameter("path", 0, "node()?", XPathVersionMask.V40);
        builder.DeclareParameter("path", 1, "map(*)?", XPathVersionMask.V40);
        builder.Declare("has-children", "xs:boolean");
        builder.DeclareParameter("has-children", 0, "node()?", XPathVersionMask.V40);
        builder.Declare("contains-token", "xs:boolean");
        builder.Declare("collation-key", "xs:base64Binary");
        builder.Declare("parse-xml", "document-node(element())?");
        builder.DeclareParameter("parse-xml", 0, "(xs:string | xs:hexBinary | xs:base64Binary)?", XPathVersionMask.V40);
        builder.DeclareParameter("parse-xml", 1, "map(*)?", XPathVersionMask.V40);
        builder.Declare("parse-xml-fragment", "document-node()?");
        builder.DeclareParameter(
            "parse-xml-fragment",
            0,
            "(xs:string | xs:hexBinary | xs:base64Binary)?",
            XPathVersionMask.V40
        );
        builder.DeclareParameter("parse-xml-fragment", 1, "map(*)?", XPathVersionMask.V40);
        builder.Declare("serialize", "xs:string");
        builder.Declare("environment-variable", "xs:string?");
        builder.Declare("available-environment-variables", "xs:string*");
        builder.Declare("transform", "map(xs:string, item()*)");
        builder.Declare("load-xquery-module", "map(*)");
    }
}
