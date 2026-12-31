namespace NetEvolve.Schemas.XPath.Functions.Nodes;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// The registration file of the node and context group: its module initializer stages <see cref="Register"/> into the default catalog
/// (#123, AP8, option B), so no shared list names the group. The group holds the name functions, <c>root</c>, <c>lang</c>, the
/// context functions <c>position</c> and <c>last</c>, the accessors <c>fn:string</c> and <c>fn:data</c>, and <c>generate-id</c>.
/// </summary>
/// <remarks>
/// Limitation: the design names the folders <c>Functions/Node</c>, <c>Functions/Accessor</c>, and <c>Functions/Context</c>; the work
/// package owns <c>Functions/Nodes</c>, so the three groups share this registration file. <c>generate-id</c> is registered twice
/// with disjoint version masks: for XPath 3.0 and 3.1 without a host flag, and for XPath 2.0 under <see cref="XPathHostRequirements.Xslt20Host"/>.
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

        builder.Add(new NameFunction());
        builder.Add(new LocalNameFunction());
        builder.Add(new NamespaceUriFunction());
        builder.Add(new NodeQNameFunction());
        builder.Add(new NodeQNameContextItemFunction());
        builder.Add(new NilledFunction());
        builder.Add(new NilledContextItemFunction());
        builder.Add(new DocumentUriFunction());
        builder.Add(new DocumentUriContextItemFunction());
        builder.Add(new RootFunction(generic: true));
        builder.Add(new RootFunction());
        builder.Add(new LangFunction());
        builder.Add(new PositionFunction());
        builder.Add(new LastFunction());
        builder.Add(new StringFunction());
        builder.Add(new DataFunction());
        builder.Add(new DataContextItemFunction());
        builder.Add(new GenerateIdFunction(generic: true));
        builder.Add(new GenerateIdFunction());
        builder.Add(new Xslt20GenerateIdFunction());
        builder.Add(new KeyFunction());

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("name", "xs:string");
        // fn:name takes XNodes only, so the parameter is node() and xnode() at once; fn:root has an XPath 4.0 form for JNodes (slice 5 of #3011).
        builder.DeclareParameter("name", 0, SequenceTypeInfo.BuiltInNodes(Occurrence.ZeroOrOne));
        builder.Declare("local-name", "xs:string");
        builder.Declare("namespace-uri", "xs:anyURI");
        builder.Declare("node-name", "xs:QName?");
        builder.Declare("nilled", "xs:boolean?");
        builder.Declare("document-uri", "xs:anyURI?");
        builder.Declare("root", "node()?");
        // The XPath 4.0 form takes any generic node, and its parameter is checked in the body; the declared type is the one of the draft.
        builder.DeclareParameter("root", 0, "node()?", XPathVersionMask.V40);
        builder.Declare("lang", "xs:boolean");
        builder.Declare("position", "xs:integer");
        builder.Declare("last", "xs:integer");
        builder.Declare("string", "xs:string");
        builder.Declare("data", "xs:anyAtomicType*");
        builder.Declare("generate-id", "xs:string");
        builder.DeclareParameter("generate-id", 0, "node()?", XPathVersionMask.V40);
        builder.Declare("key", "node()*");
    }
}
