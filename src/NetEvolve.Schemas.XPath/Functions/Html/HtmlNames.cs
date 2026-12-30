namespace NetEvolve.Schemas.XPath.Functions.Html;

using System;
using System.Collections.Generic;

/// <summary>The names, namespaces, and element classes of the HTML parsing algorithm (WHATWG HTML, 13.1 and 13.2.6).</summary>
internal static class HtmlNames
{
    /// <summary>The XHTML namespace.</summary>
    internal const string Html = "http://www.w3.org/1999/xhtml";

    /// <summary>The MathML namespace.</summary>
    internal const string MathMl = "http://www.w3.org/1998/Math/MathML";

    /// <summary>The SVG namespace.</summary>
    internal const string Svg = "http://www.w3.org/2000/svg";

    /// <summary>The XLink namespace.</summary>
    internal const string XLink = "http://www.w3.org/1999/xlink";

    /// <summary>The XML namespace.</summary>
    internal const string Xml = "http://www.w3.org/XML/1998/namespace";

    /// <summary>The void elements, which have no end tag and no content.</summary>
    internal static readonly HashSet<string> Void = new(StringComparer.Ordinal)
    {
        "area",
        "base",
        "basefont",
        "bgsound",
        "br",
        "col",
        "embed",
        "frame",
        "hr",
        "img",
        "input",
        "keygen",
        "link",
        "meta",
        "param",
        "source",
        "track",
        "wbr",
    };

    /// <summary>The elements of the HTML namespace that are special (13.2.4.2).</summary>
    internal static readonly HashSet<string> Special = new(StringComparer.Ordinal)
    {
        "address",
        "applet",
        "area",
        "article",
        "aside",
        "base",
        "basefont",
        "bgsound",
        "blockquote",
        "body",
        "br",
        "button",
        "caption",
        "center",
        "col",
        "colgroup",
        "dd",
        "details",
        "dir",
        "div",
        "dl",
        "dt",
        "embed",
        "fieldset",
        "figcaption",
        "figure",
        "footer",
        "form",
        "frame",
        "frameset",
        "h1",
        "h2",
        "h3",
        "h4",
        "h5",
        "h6",
        "head",
        "header",
        "hgroup",
        "hr",
        "html",
        "iframe",
        "img",
        "input",
        "keygen",
        "li",
        "link",
        "listing",
        "main",
        "marquee",
        "menu",
        "meta",
        "nav",
        "noembed",
        "noframes",
        "noscript",
        "object",
        "ol",
        "p",
        "param",
        "plaintext",
        "pre",
        "script",
        "search",
        "section",
        "select",
        "source",
        "style",
        "summary",
        "table",
        "tbody",
        "td",
        "template",
        "textarea",
        "tfoot",
        "th",
        "thead",
        "title",
        "tr",
        "track",
        "ul",
        "wbr",
        "xmp",
    };

    /// <summary>The formatting elements.</summary>
    internal static readonly HashSet<string> Formatting = new(StringComparer.Ordinal)
    {
        "a",
        "b",
        "big",
        "code",
        "em",
        "font",
        "i",
        "nobr",
        "s",
        "small",
        "strike",
        "strong",
        "tt",
        "u",
    };

    /// <summary>The elements that a start tag in foreign content breaks out of the foreign element for.</summary>
    internal static readonly HashSet<string> Breakout = new(StringComparer.Ordinal)
    {
        "b",
        "big",
        "blockquote",
        "body",
        "br",
        "center",
        "code",
        "dd",
        "div",
        "dl",
        "dt",
        "em",
        "embed",
        "h1",
        "h2",
        "h3",
        "h4",
        "h5",
        "h6",
        "head",
        "hr",
        "i",
        "img",
        "li",
        "listing",
        "menu",
        "meta",
        "nobr",
        "ol",
        "p",
        "pre",
        "ruby",
        "s",
        "small",
        "span",
        "strong",
        "strike",
        "sub",
        "sup",
        "table",
        "tt",
        "u",
        "ul",
        "var",
    };

    private static readonly Dictionary<string, string> SvgElements = Build(
        "altGlyph",
        "altGlyphDef",
        "altGlyphItem",
        "animateColor",
        "animateMotion",
        "animateTransform",
        "clipPath",
        "feBlend",
        "feColorMatrix",
        "feComponentTransfer",
        "feComposite",
        "feConvolveMatrix",
        "feDiffuseLighting",
        "feDisplacementMap",
        "feDistantLight",
        "feDropShadow",
        "feFlood",
        "feFuncA",
        "feFuncB",
        "feFuncG",
        "feFuncR",
        "feGaussianBlur",
        "feImage",
        "feMerge",
        "feMergeNode",
        "feMorphology",
        "feOffset",
        "fePointLight",
        "feSpecularLighting",
        "feSpotLight",
        "feTile",
        "feTurbulence",
        "foreignObject",
        "glyphRef",
        "linearGradient",
        "radialGradient",
        "textPath"
    );

    private static readonly Dictionary<string, string> SvgAttributes = Build(
        "attributeName",
        "attributeType",
        "baseFrequency",
        "baseProfile",
        "calcMode",
        "clipPathUnits",
        "diffuseConstant",
        "edgeMode",
        "filterUnits",
        "glyphRef",
        "gradientTransform",
        "gradientUnits",
        "kernelMatrix",
        "kernelUnitLength",
        "keyPoints",
        "keySplines",
        "keyTimes",
        "lengthAdjust",
        "limitingConeAngle",
        "markerHeight",
        "markerUnits",
        "markerWidth",
        "maskContentUnits",
        "maskUnits",
        "numOctaves",
        "pathLength",
        "patternContentUnits",
        "patternTransform",
        "patternUnits",
        "pointsAtX",
        "pointsAtY",
        "pointsAtZ",
        "preserveAlpha",
        "preserveAspectRatio",
        "primitiveUnits",
        "refX",
        "refY",
        "repeatCount",
        "repeatDur",
        "requiredExtensions",
        "requiredFeatures",
        "specularConstant",
        "specularExponent",
        "spreadMethod",
        "startOffset",
        "stdDeviation",
        "stitchTiles",
        "surfaceScale",
        "systemLanguage",
        "tableValues",
        "targetX",
        "targetY",
        "textLength",
        "viewBox",
        "viewTarget",
        "xChannelSelector",
        "yChannelSelector",
        "zoomAndPan"
    );

    private static readonly Dictionary<string, (string Prefix, string Namespace)> ForeignAttributes = new(
        StringComparer.Ordinal
    )
    {
        ["xlink:actuate"] = ("xlink", XLink),
        ["xlink:arcrole"] = ("xlink", XLink),
        ["xlink:href"] = ("xlink", XLink),
        ["xlink:role"] = ("xlink", XLink),
        ["xlink:show"] = ("xlink", XLink),
        ["xlink:title"] = ("xlink", XLink),
        ["xlink:type"] = ("xlink", XLink),
        ["xml:lang"] = ("xml", Xml),
        ["xml:space"] = ("xml", Xml),
    };

    /// <summary>Gets the case-sensitive name of an SVG element.</summary>
    /// <param name="lower">The lower-case tag name.</param>
    /// <returns>The adjusted name, or the name itself.</returns>
    internal static string AdjustSvgElement(string lower) =>
        SvgElements.TryGetValue(lower, out var name) ? name : lower;

    /// <summary>Adjusts the attributes of a start tag in foreign content: the case of the SVG or MathML names, and the prefixed attributes of XLink and XML.</summary>
    /// <param name="attributes">The attributes as tokenized.</param>
    /// <param name="namespaceUri">The namespace of the element.</param>
    /// <returns>The adjusted attributes; the declarations of namespaces are not among them.</returns>
    internal static List<HtmlAttribute> AdjustForeignAttributes(List<HtmlAttribute> attributes, string namespaceUri)
    {
        var result = new List<HtmlAttribute>(attributes.Count);
        foreach (var attribute in attributes)
        {
            var name = attribute.Name;
            if (namespaceUri == Svg && SvgAttributes.TryGetValue(name, out var svg))
            {
                name = svg;
            }
            else if (namespaceUri == MathMl && name == "definitionurl")
            {
                name = "definitionURL";
            }

            if (ForeignAttributes.TryGetValue(name, out var qualified))
            {
                result.Add(
                    new HtmlAttribute(
                        name.Substring(qualified.Prefix.Length + 1),
                        qualified.Prefix,
                        qualified.Namespace,
                        attribute.Value
                    )
                );
            }
            else
            {
                result.Add(new HtmlAttribute(name, string.Empty, string.Empty, attribute.Value));
            }
        }

        return result;
    }

    /// <summary>Converts the ASCII upper-case letters of a string to lower case.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text in lower case.</returns>
    internal static string AsciiLower(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] is >= 'A' and <= 'Z')
            {
                chars[i] = (char)(chars[i] + 32);
            }
        }

        return new string(chars);
    }

    private static Dictionary<string, string> Build(params string[] names)
    {
        var map = new Dictionary<string, string>(names.Length, StringComparer.Ordinal);
        foreach (var name in names)
        {
            map[AsciiLower(name)] = name;
        }

        return map;
    }
}
