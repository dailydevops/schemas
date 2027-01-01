namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Accumulators;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:mode</c> (XSLT 3.0 section 6.6.1, #16): a top-level declaration that sets the built-in rule set
/// (<c>on-no-match</c>) and the handling of several equal matches (<c>on-multiple-match</c>) of a mode, with the warning switches of both.
/// Without a <see langword="name"/> it declares the unnamed mode. The xslt2 and xslt3 bindings accept it, so a
/// schema with an xslt2 binding may include a stylesheet of version 3.0 that declares modes (#2262).
/// </summary>
/// <remarks>
/// Under <c>xslt4</c> (XSLT 4.0 draft, #2899) the declaration also holds the template rules of an enclosing mode, declares the
/// <see langword="as"/> type of the results of all rules, and sets <see langword="copy-namespaces"/> for the copies of the built-in rules;
/// <see langword="typed"/> accepts the values that need no type annotation. The value <c>shallow-copy-all</c> of
/// <see langword="on-no-match"/> is the unsupported construct error, because the pinned draft defines no rules for it.
/// Under <c>xslt3</c> and <c>xslt4</c>, <see langword="streamable"/> marks a mode whose templates can run while a document is
/// streamed (#2509). <see langword="use-accumulators"/> is checked and has no further effect: it restricts the accumulators of
/// streamed documents only, and <c>xsl:source-document</c> names its own.
/// Limitations: the attributes <see langword="typed"/> (under <c>xslt3</c>) and <c>visibility="abstract"</c> are the unsupported
/// construct error, and so is <see langword="streamable"/> (yes) under <c>xslt2</c>. The other visibilities are read by the package
/// linker (#2344).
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
        var xslt4 = QueryBindingNames.IsXslt4(context.Binding?.Name);
        var ok = ReadName(context, out var key);
        ok &= ReadChoice(
            context,
            "on-no-match",
            ["text-only-copy", "deep-copy", "shallow-copy", "deep-skip", "shallow-skip", "fail"],
            out var onNoMatch,
            xslt4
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

        XsltSequenceType? resultType = null;
        bool? copyNamespaces = null;
        if (xslt4)
        {
            ok &= ReadResultType(context, out resultType);
            if (XsltElementReader.TryGetAttribute(element, "copy-namespaces", out var copyText))
            {
                ok &= ConstructionCompile.TryAcceptSwitch(
                    context,
                    element,
                    "copy-namespaces",
                    "xsl:mode",
                    copyText,
                    out var copyFlag
                );
                copyNamespaces = copyFlag;
            }
        }

        ok &= ReadStreaming(context, out var streamable);
        ok &= CheckUnsupported(context, xslt4);
        var templates = new List<XsltTemplateDeclaration>();
        ok &= xslt4 ? CompileContent(context, key, templates) : CheckContent(context);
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
                XsltElementResolver.LocationOf(element, null),
                resultType,
                copyNamespaces,
                streamable
            ),
            templates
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

    private static bool ReadChoice(
        XsltCompileContext context,
        string attribute,
        string[] values,
        out string? value,
        bool xslt4 = false
    )
    {
        value = null;
        if (!XsltElementReader.TryGetAttribute(context.Element, attribute, out var text))
        {
            return true;
        }

        value = text.Trim();
        if (xslt4 && attribute == "on-no-match" && value == "shallow-copy-all")
        {
            // The pinned draft lists the value but defines no built-in rules for it, so there is no behavior to implement.
            Report(
                context,
                SchematronDiagnosticCodes.XsltUnsupported,
                "The value 'shallow-copy-all' of the on-no-match attribute of xsl:mode is not supported: the XSLT 4.0 draft names it but does not define its built-in rules.",
                null
            );
            return false;
        }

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

    private static bool CheckUnsupported(XsltCompileContext context, bool xslt4)
    {
        var ok = true;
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

        if (xslt4)
        {
            ok &= CheckTyped(context);
        }

        if (!xslt4 && XsltElementReader.TryGetAttribute(context.Element, "typed", out _))
        {
            Report(
                context,
                SchematronDiagnosticCodes.XsltUnsupported,
                "The typed attribute of xsl:mode is not supported.",
                null
            );
            ok = false;
        }

        return ok;
    }

    // The attributes of streaming. XSLT 2.0 has neither, so its binding keeps the unsupported construct error.
    private static bool ReadStreaming(XsltCompileContext context, out bool? streamable)
    {
        streamable = null;
        var ok = true;
        var xslt3 = QueryBindingNames.IsXslt3OrLater(context.Binding?.Name);
        if (XsltElementReader.TryGetAttribute(context.Element, "streamable", out var written))
        {
            var yes = written.Trim() is "yes" or "true" or "1";
            if (yes && !xslt3)
            {
                Report(
                    context,
                    SchematronDiagnosticCodes.XsltUnsupported,
                    "The streamable attribute of xsl:mode needs the xslt3 query binding.",
                    null
                );
                ok = false;
            }
            else if (!yes && written.Trim() is not ("no" or "false" or "0"))
            {
                Report(
                    context,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The value '{written}' of the streamable attribute of xsl:mode is not one of yes, no, true, false, 1, 0.",
                    "XTSE0020"
                );
                ok = false;
            }

            streamable = yes;
        }

        if (XsltElementReader.TryGetAttribute(context.Element, "use-accumulators", out _))
        {
            if (!xslt3)
            {
                Report(
                    context,
                    SchematronDiagnosticCodes.XsltUnsupported,
                    "The use-accumulators attribute of xsl:mode needs the xslt3 query binding.",
                    null
                );
                return false;
            }

            ok &= XsltUseAccumulators.TryRead(context, out _);
        }

        return ok;
    }

    // The typed attribute (XSLT 4.0 draft, "Declaring the Type of Values Processed by a Mode"): the values that need no type annotation
    // are accepted, because this engine reads documents without a schema; the values that demand typed nodes cannot be met.
    private static bool CheckTyped(XsltCompileContext context)
    {
        if (!XsltElementReader.TryGetAttribute(context.Element, "typed", out var written))
        {
            return true;
        }

        switch (written.Trim())
        {
            case "no" or "false" or "0" or "lax" or "unspecified":
                return true;
            case "yes" or "true" or "1" or "strict":
                Report(
                    context,
                    SchematronDiagnosticCodes.XsltUnsupported,
                    $"The value '{written.Trim()}' of the typed attribute of xsl:mode is not supported: nodes carry no type annotation without a schema.",
                    null
                );
                return false;
            default:
                Report(
                    context,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The value '{written}' of the typed attribute of xsl:mode is not one of yes, no, true, false, 1, 0, strict, lax, or unspecified.",
                    "XTSE0020"
                );
                return false;
        }
    }

    private static bool ReadResultType(XsltCompileContext context, out XsltSequenceType? type)
    {
        type = null;
        var element = context.Element;
        if (!XsltElementReader.TryGetAttribute(element, "as", out var typeText))
        {
            return true;
        }

        if (
            XsltSequenceType.TryParse(
                typeText,
                XsltElementReader.StaticContext(element, context.Binding),
                out type,
                out var diagnostic
            )
        )
        {
            return true;
        }

        Report(
            context,
            SchematronDiagnosticCodes.ExpressionInvalid,
            $"The type '{typeText}' of the as attribute of xsl:mode is not valid: {diagnostic.Message}",
            diagnostic.Code
        );
        return false;
    }

    // XSLT 4.0 enclosing modes: the children are xsl:template declarations that belong to the mode (XTSE4005, XTSE4010, XTSE4015).
    private static bool CompileContent(XsltCompileContext context, string key, List<XsltTemplateDeclaration> templates)
    {
        var ok = true;
        var enclosing = false;
        for (var child = context.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text && XsltElementReader.IsWhitespace(child.StringValue))
            {
                continue;
            }

            if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, "template"))
            {
                enclosing = true;
                continue;
            }

            if (child.Kind == XmlNodeKind.Element || child.Kind == XmlNodeKind.Text)
            {
                Report(
                    context,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:mode element contains only xsl:template elements.",
                    "XTSE0010"
                );
                return false;
            }
        }

        if (!enclosing)
        {
            return true;
        }

        if (!XsltElementReader.TryGetAttribute(context.Element, "name", out _))
        {
            Report(
                context,
                SchematronDiagnosticCodes.AttributeMissing,
                "An xsl:mode element with xsl:template children has no name attribute.",
                "XTSE4005"
            );
            return false;
        }

        ok &= CheckDefaultMode(context, context.Element, key, "The xsl:mode element");
        for (var child = context.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind != XmlNodeKind.Element)
            {
                continue;
            }

            var template = new XPathNode(child);
            if (!CheckTemplate(context, template, key))
            {
                ok = false;
                continue;
            }

            if (context.CompileChild(template) is XsltTemplateDeclaration declaration)
            {
                declaration.Component.EnclosingMode = key;
                templates.Add(declaration);
            }
            else
            {
                ok = false;
            }
        }

        return ok;
    }

    private static bool CheckTemplate(XsltCompileContext context, XPathNode template, string key)
    {
        if (
            XsltElementReader.TryGetAttribute(template, "name", out _)
            || XsltElementReader.TryGetAttribute(template, "mode", out _)
            || !XsltElementReader.TryGetAttribute(template, "match", out _)
        )
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                "An xsl:template in an enclosing xsl:mode has a match attribute and no name or mode attribute.",
                template,
                "XTSE4010"
            );
            return false;
        }

        return CheckDefaultMode(context, template, key, "The xsl:template element");
    }

    private static bool CheckDefaultMode(XsltCompileContext context, XPathNode element, string key, string subject)
    {
        if (
            XsltElementReader.TryGetAttribute(element, "default-mode", out var written)
            && !string.Equals(XsltModes.KeyOfWritten(element, written.Trim()), key, StringComparison.Ordinal)
        )
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"{subject} in an enclosing mode has a default-mode attribute '{written}' that differs from the name of the mode.",
                element,
                "XTSE4015"
            );
            return false;
        }

        return true;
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
