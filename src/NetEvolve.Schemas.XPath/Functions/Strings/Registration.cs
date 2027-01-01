namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the string group: its module initializer stages <see cref="Register"/> into the default catalog
/// (#123, AP8, option B), so no shared list names the group. The group holds the functions of Functions and Operators 1.0, section 7,
/// that XPath 2.0 needs and that no other work package owns.
/// </summary>
/// <remarks>
/// Limitations: the design names the folder <c>Functions/String</c>; the work package owns <c>Functions/Strings</c>. The functions that
/// use regular expressions live in <c>Functions/Regex</c>. <c>fn:compare</c>, <c>fn:codepoint-equal</c>, and the collation registry are left to XP-25 (#267),
/// <c>fn:encode-for-uri</c>, <c>fn:iri-to-uri</c>, and <c>fn:escape-html-uri</c> to <c>Functions/QNames</c> (XP-28, #270; #96), the 3.0
/// and 3.1 additions (the one-argument <c>fn:string-join</c> among them) to <c>Functions/Delta3</c> (XP-71, #334).
/// The collation arguments accept the codepoint and the HTML ASCII case-insensitive collation (DEF-43 (#55)).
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

        builder.Add(new ConcatFunction(sequences: true));
        builder.Add(new ConcatFunction());
        // XPath 4.0 resolves the first registration that matches, and its mask includes XPath 3.1, so an XPath 4.0 registration comes before the ones it replaces.
        builder.Add(new StringJoinFunction(atomic: true, xpath4: true));
        builder.Add(new StringJoinFunction());
        builder.Add(new StringJoinFunction(atomic: true));
        builder.Add(new SubstringFunction(xpath4: true));
        builder.Add(new SubstringFunction());
        builder.Add(new StringLengthFunction(xpath4: true));
        builder.Add(new StringLengthFunction());
        builder.Add(new NormalizeSpaceFunction(xpath4: true));
        builder.Add(new NormalizeSpaceFunction());
        builder.Add(new TranslateFunction());
        builder.Add(new ContainsFunction(xpath4: true));
        builder.Add(new ContainsFunction());
        builder.Add(new StartsWithFunction(xpath4: true));
        builder.Add(new StartsWithFunction());
        builder.Add(new EndsWithFunction(xpath4: true));
        builder.Add(new EndsWithFunction());
        builder.Add(new SubstringBeforeFunction(xpath4: true));
        builder.Add(new SubstringBeforeFunction());
        builder.Add(new SubstringAfterFunction(xpath4: true));
        builder.Add(new SubstringAfterFunction());
        builder.Add(new UpperCaseFunction());
        builder.Add(new LowerCaseFunction());
        builder.Add(new NormalizeUnicodeFunction(xpath4: true));
        builder.Add(new NormalizeUnicodeFunction());
        // XPath 4.0 resolves the first registration that matches, and its mask includes XPath 3.1, so the XPath 4.0 one comes first.
        builder.Add(new CodepointsToStringFunction(XPathVersionMask.V40));
        builder.Add(new CodepointsToStringFunction(XPathVersionMask.V20 | XPathVersionMask.V30 | XPathVersionMask.V31));
        builder.Add(new StringToCodepointsFunction());

        // The functions that Functions and Operators 4.0 adds; each one is visible in XPath 4.0 only (#50, #2773).
        builder.Add(new TrimSpaceFunction());
        builder.Add(new IndexOfSubstringFunction());
        builder.Add(new SubstringBeforeLastFunction());
        builder.Add(new SubstringAfterLastFunction());
        builder.Add(new CharFunction());
        builder.Add(new CharactersFunction());
        builder.Add(new GraphemesFunction());
        builder.Add(new PadStringFunction());
        builder.Add(new CollationFunction());
        builder.Add(new CollationAvailableFunction());
        builder.Add(new HashFunction());

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("concat", "xs:string");
        builder.Declare("string-join", "xs:string");
        builder.Declare("substring", "xs:string");
        builder.Declare("string-length", "xs:integer");
        builder.Declare("normalize-space", "xs:string");
        builder.Declare("normalize-unicode", "xs:string");
        builder.Declare("upper-case", "xs:string");
        builder.Declare("lower-case", "xs:string");
        builder.Declare("translate", "xs:string");
        builder.Declare("contains", "xs:boolean");
        builder.Declare("starts-with", "xs:boolean");
        builder.Declare("ends-with", "xs:boolean");
        builder.Declare("substring-before", "xs:string");
        builder.Declare("substring-after", "xs:string");
        builder.Declare("codepoints-to-string", "xs:string");
        builder.Declare("string-to-codepoints", "xs:integer*");
        builder.Declare("trim-space", "xs:string");
        builder.Declare("index-of-substring", "xs:integer*");
        builder.Declare("substring-before-last", "xs:string");
        builder.Declare("substring-after-last", "xs:string");
        builder.Declare("char", "xs:string");
        builder.Declare("characters", "xs:string*");
        builder.Declare("graphemes", "xs:string*");
        builder.Declare("pad-string", "xs:string");
        builder.Declare("collation", "xs:string");
        builder.Declare("collation-available", "xs:boolean");
        builder.Declare("hash", "xs:hexBinary?");
    }
}
