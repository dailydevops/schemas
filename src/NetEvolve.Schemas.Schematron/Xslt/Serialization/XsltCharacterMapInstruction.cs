namespace NetEvolve.Schemas.Schematron.Xslt.Serialization;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:character-map</c> (XSLT 3.0 section 26.5) with its <c>xsl:output-character</c> children: a top-level declaration with the
/// required QName attribute <c>name</c>, the optional QName list <c>use-character-maps</c>, and children that each carry the required attributes
/// <c>character</c> (one Unicode code point, unique in the map, XTSE1520) and string. The declaration is then ignored (#33).
/// </summary>
/// <remarks>
/// Limitation: the references of <c>use-character-maps</c> to a declared map and the cycles among them (XTSE1590, XTSE1600) are not
/// checked, because nothing uses the maps.
/// </remarks>
internal sealed class XsltCharacterMapInstruction : IXsltInstruction
{
    private const string Display = "xsl:character-map";
    private const string DuplicateConstraint = "XTSE1520";
    private const string EmptyConstraint = "XTSE0260";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "character-map");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Declaration;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        bool ok;
        if (!XsltElementReader.TryGetAttribute(context.Element, "name", out _))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:character-map element has no name attribute.",
                context.Element
            );
            ok = false;
        }
        else
        {
            ok = XsltSerializationReader.CheckQName(context, Display, "name");
        }

        ok &= XsltSerializationReader.CheckQNames(context, Display, "use-character-maps");
        ok &= CheckChildren(context);
        if (!ok)
        {
            return false;
        }

        executable = new XsltSerializationDeclaration();
        return true;
    }

    private static bool CheckChildren(XsltCompileContext context)
    {
        var ok = true;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var child = context.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text)
            {
                if (!XsltElementReader.IsWhitespace(child.StringValue))
                {
                    XsltProblems.Report(
                        context.Problems,
                        SchematronDiagnosticCodes.ElementMisplaced,
                        "The xsl:character-map element has character data as a child; only xsl:output-character is allowed.",
                        context.Element,
                        XsltSerializationReader.ContentConstraint
                    );
                    ok = false;
                }
            }
            else if (child.Kind == XmlNodeKind.Element)
            {
                var node = new XPathNode(child);
                if (XsltElementReader.IsXslt(child, "output-character"))
                {
                    ok &= CheckCharacter(context, node, seen);
                }
                else
                {
                    XsltProblems.Report(
                        context.Problems,
                        SchematronDiagnosticCodes.ElementMisplaced,
                        "The xsl:character-map element has a child other than xsl:output-character.",
                        node,
                        XsltSerializationReader.ContentConstraint
                    );
                    ok = false;
                }
            }
        }

        return ok;
    }

    private static bool CheckCharacter(XsltCompileContext context, XPathNode element, HashSet<string> seen)
    {
        var ok = true;
        foreach (var attribute in new[] { "character", "string" })
        {
            if (!XsltElementReader.TryGetAttribute(element, attribute, out _))
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.AttributeMissing,
                    $"The xsl:output-character element has no {attribute} attribute.",
                    element
                );
                ok = false;
            }
        }

        ok &= CheckEmpty(context, element);
        if (!ok || !XsltElementReader.TryGetAttribute(element, "character", out var character))
        {
            return false;
        }

        // One Unicode code point: one char, or one surrogate pair.
        var single = character.Length == 1 || (character.Length == 2 && char.IsSurrogatePair(character, 0));
        if (!single)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                "The character attribute of xsl:output-character is not a single character.",
                element,
                XsltSerializationReader.InvalidValueConstraint
            );
            return false;
        }

        if (!seen.Add(character))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The xsl:character-map element maps the character '{character}' twice.",
                element,
                DuplicateConstraint
            );
            return false;
        }

        return true;
    }

    // XTSE0260: xsl:output-character is an empty element.
    private static bool CheckEmpty(XsltCompileContext context, XPathNode element)
    {
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (
                child.Kind == XmlNodeKind.Element
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:output-character element must be empty.",
                    element,
                    EmptyConstraint
                );
                return false;
            }
        }

        return true;
    }
}
