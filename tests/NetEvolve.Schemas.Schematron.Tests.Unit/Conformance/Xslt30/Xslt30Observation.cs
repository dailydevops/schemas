namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>What a run produced: the principal result document, or the error with every code that can be recovered from it.</summary>
internal sealed partial class Xslt30Observation
{
    private Xslt30Observation(XdmItem? document, IReadOnlyList<string> codes, string? message)
    {
        Document = document;
        Codes = codes;
        Message = message;
    }

    /// <summary>The codes of the harness and the wrapper of <c>fn:transform</c>; none of them is an error of the specifications.</summary>
    private static readonly string[] NotSpecified =
    [
        "NOTRUN",
        "UNEXPECTED",
        "CANCELLED",
        "NORESULT",
        "FOXT0001",
        "FOXT0002",
        "FOXT0003",
    ];

    public bool Succeeded => Document is not null;

    /// <summary>
    /// Gets a value indicating whether the run failed with a code of the specifications (<c>XTSE</c>, <c>XTDE</c>, <c>XPST</c>, <c>FORG</c>, and so on). A failure
    /// that only the harness or the library names (a case that did not run, a limit, an unexpected exception, a not-supported diagnostic) is not one,
    /// so an <c>error code="*"</c> assertion never accepts it.
    /// </summary>
    public bool IsSpecifiedError =>
        !Succeeded
        && Codes.Any(code => code.Length == 8 && !NotSpecified.Contains(code, StringComparer.Ordinal))
        && !(Message?.Contains("not supported", StringComparison.Ordinal) ?? false);

    public XdmItem? Document { get; }

    /// <summary>Gets the error codes: the code of the exception and each code the message of the runner names (<c>; XTSE3430: ...</c>).</summary>
    public IReadOnlyList<string> Codes { get; }

    public string? Message { get; }

    public static Xslt30Observation Result(XdmItem document) => new(document, [], null);

    public static Xslt30Observation Result(string xml) =>
        Result(XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(xml.AsSpan()).Document)));

    public static Xslt30Observation Failure(string code, string message)
    {
        var codes = new List<string> { code };
        foreach (Match match in NamedCode().Matches(message))
        {
            var named = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
            if (!codes.Contains(named))
            {
                codes.Add(named);
            }
        }

        return new Xslt30Observation(null, codes, message);
    }

    // The runner names the code of a problem as "; XTSE3430: text", and some messages end in "(XTDE0040)".
    [GeneratedRegex("(?:^|; )([A-Z]{4}[0-9]{4}): |\\(([A-Z]{4}[0-9]{4})\\)")]
    private static partial Regex NamedCode();
}
