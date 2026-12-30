namespace NetEvolve.Schemas.XPath.Functions.Html;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>The registration file of the HTML group (Functions and Operators 4.0): <c>fn:parse-html</c> and <c>fn:html-doc</c>, both for XPath 4.0 only.</summary>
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
        System.ArgumentNullException.ThrowIfNull(builder);

        builder.Add(new ParseHtmlFunction());
        builder.Add(new HtmlDocFunction());

        builder.Declare("parse-html", "document-node()?");
        builder.Declare("html-doc", "document-node()?");
    }
}
