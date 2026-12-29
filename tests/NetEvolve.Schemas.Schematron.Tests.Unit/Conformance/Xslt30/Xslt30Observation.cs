namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System;
using System.Collections.Generic;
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

    public bool Succeeded => Document is not null;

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
            if (!codes.Contains(match.Groups[1].Value))
            {
                codes.Add(match.Groups[1].Value);
            }
        }

        return new Xslt30Observation(null, codes, message);
    }

    [GeneratedRegex("(?:^|; )([A-Z]{4}[0-9]{4}): ")]
    private static partial Regex NamedCode();
}
