namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:mode</c> (XSLT 3.0 section 6.6.1, #16): a top-level declaration without content that sets the built-in rule set
/// (<c>on-no-match</c>) and the handling of several equal matches (<c>on-multiple-match</c>) of a mode, with the warning switches of both.
/// Without a <see langword="name"/> it declares the unnamed mode. The xslt2 and xslt3 bindings accept it, so a
/// schema with an xslt2 binding may include a stylesheet of version 3.0 that declares modes (#2262).
/// </summary>
/// <remarks>
/// Limitations: the attributes <see langword="streamable"/> (yes), <see langword="typed"/>, <see langword="use-accumulators"/>, and
/// <c>visibility="abstract"</c> are the unsupported construct error. The other visibilities are read by the package linker (#2344).
/// </remarks>
internal sealed class XsltModeInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "mode");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Declaration;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var ok = ReadName(context, out var key);
        ok &= ReadChoice(
            context,
            "on-no-match",
            ["text-only-copy", "deep-copy", "shallow-copy", "deep-skip", "shallow-skip", "fail"],
            out var onNoMatch
        );
        ok &= ReadChoice(context, "on-multiple-match", ["use-last", "fail"], out var onMultipleMatch);
        bool? warnOnNoMatch = null;
        bool? warnOnMultiple = null;
        if (XsltElementReader.TryGetAttribute(element, "warning-on-no-match", out _))
        {
            ok &= XsltTemplateNames.TryReadFlag(context, element, "warning-on-no-match", out var noMatchFlag);
            warnOnNoMatch = noMatchFlag;
        }

        if (XsltElementReader.TryGetAttribute(element, "warning-on-multiple-match", out _))
        {
            ok &= XsltTemplateNames.TryReadFlag(context, element, "warning-on-multiple-match", out var multipleFlag);
            warnOnMultiple = multipleFlag;
        }

        ok &= CheckUnsupported(context);
        ok &= CheckContent(context);
        if (!ok)
        {
            return false;
        }

        executable = new XsltModeDeclaration(
            new XsltModeComponent(
                key,
                onNoMatch is null ? null : ParseOnNoMatch(onNoMatch),
                onMultipleMatch is null ? null : onMultipleMatch == "fail",
                warnOnNoMatch,
                warnOnMultiple,
                XsltElementResolver.LocationOf(element, null)
            )
        );
        return true;
    }

    private static XsltOnNoMatch ParseOnNoMatch(string value) =>
        value switch
        {
            "deep-copy" => XsltOnNoMatch.DeepCopy,
            "shallow-copy" => XsltOnNoMatch.ShallowCopy,
            "deep-skip" => XsltOnNoMatch.DeepSkip,
            "shallow-skip" => XsltOnNoMatch.ShallowSkip,
            "fail" => XsltOnNoMatch.Fail,
            _ => XsltOnNoMatch.TextOnlyCopy,
        };

    private static bool ReadName(XsltCompileContext context, out string key)
    {
        key = XsltModes.Default;
        if (!XsltElementReader.TryGetAttribute(context.Element, "name", out var written))
        {
            return true;
        }

        if (
            XsltTemplateNames.TryExpand(
                context.Element,
                written.Trim(),
                context.Scope.Namespaces,
                out var name,
                out var constraint,
                out var reason
            )
        )
        {
            key = XsltModes.KeyOf(name);
            return true;
        }

        Report(
            context,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The name '{written}' of the mode {reason}.",
            constraint
        );
        return false;
    }

    private static bool ReadChoice(XsltCompileContext context, string attribute, string[] values, out string? value)
    {
        value = null;
        if (!XsltElementReader.TryGetAttribute(context.Element, attribute, out var text))
        {
            return true;
        }

        value = text.Trim();
        if (Array.IndexOf(values, value) >= 0)
        {
            return true;
        }

        Report(
            context,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The value '{text}' of the {attribute} attribute of xsl:mode is not one of {string.Join(", ", values)}.",
            "XTSE0020"
        );
        return false;
    }

    private static bool CheckUnsupported(XsltCompileContext context)
    {
        var ok = true;
        if (
            XsltElementReader.TryGetAttribute(context.Element, "streamable", out var written)
            && written.Trim() is "yes" or "true" or "1"
        )
        {
            Report(
                context,
                SchematronDiagnosticCodes.XsltUnsupported,
                "The streamable attribute of xsl:mode is not supported.",
                null
            );
            ok = false;
        }

        // The visibility makes a mode of a used package public or private (#2344); abstract modes are not supported.
        if (XsltElementReader.TryGetAttribute(context.Element, "visibility", out var visibility))
        {
            switch (visibility.Trim())
            {
                case "public" or "private" or "final":
                    break;
                case "abstract":
                    Report(
                        context,
                        SchematronDiagnosticCodes.XsltUnsupported,
                        "The visibility 'abstract' of xsl:mode is not supported.",
                        null
                    );
                    ok = false;
                    break;
                default:
                    Report(
                        context,
                        SchematronDiagnosticCodes.AttributeInvalid,
                        $"The visibility '{visibility}' of xsl:mode is not public, private, final, or abstract.",
                        "XTSE0020"
                    );
                    ok = false;
                    break;
            }
        }

        foreach (var attribute in new[] { "typed", "use-accumulators" })
        {
            if (XsltElementReader.TryGetAttribute(context.Element, attribute, out _))
            {
                Report(
                    context,
                    SchematronDiagnosticCodes.XsltUnsupported,
                    $"The {attribute} attribute of xsl:mode is not supported.",
                    null
                );
                ok = false;
            }
        }

        return ok;
    }

    // XTSE0010: the element is empty.
    private static bool CheckContent(XsltCompileContext context)
    {
        for (var child = context.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (
                child.Kind == XmlNodeKind.Element
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                Report(
                    context,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:mode element must be empty.",
                    "XTSE0010"
                );
                return false;
            }
        }

        return true;
    }

    private static void Report(XsltCompileContext context, DiagnosticCode code, string message, string? constraint) =>
        XsltProblems.Report(context.Problems, code, message, context.Element, constraint);
}
