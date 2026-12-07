namespace NetEvolve.Schemas.Schematron.Parsing.Core;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// The <c>include</c> and <c>extends</c> elements and the documents they point at (design #137 AP-4, AP-22; #202).
/// </summary>
/// <remarks>
/// <para>
/// Limitations: <c>include</c> is read in <c>schema</c>, <c>library</c>, <c>pattern</c>, <see langword="group"/>, <c>rule</c>,
/// <c>diagnostics</c>, and <c>phase</c>; in a <c>schema</c> or <c>library</c> the included document may also be a <c>ns</c>
/// (schema only), <c>phase</c> (schema only), <see langword="let"/>, <c>param</c>, <c>p</c>, <c>title</c>, <c>diagnostics</c>, <c>properties</c>, or <c>rules</c>. <c>extends</c> is read in <c>rule</c>, and in <c>schema</c> and <c>library</c> with <c>href</c> only (#389; a rule-extends target is a library or a rule root, see <see cref="FragmentTarget.LibraryOrRule"/>): there
/// it is read as an <c>include</c> that is merged at its position, and with <c>rule</c> it has no rule context and is rejected
/// (<see cref="SchematronDiagnosticCodes.Unsupported"/>). An included document is parsed as a fragment of one of the roots listed at
/// <see cref="FragmentTarget"/>; the other roots the grammar allows at the place report <see cref="FragmentStatus.Unsupported"/>.
/// </para>
/// </remarks>
internal sealed partial class CoreParseRun
{
    /// <summary>Parses an included document as the root element the place allows.</summary>
    internal FragmentStatus RunFragment(
        XmlNode start,
        SchematronEdition edition,
        bool xsltBinding,
        FragmentTarget target,
        string? fragmentBase,
        string? fragmentLanguage,
        out SchematronNode? fragment,
        out string rootName
    )
    {
        fragment = null;
        rootName = string.Empty;
        _edition = edition;
        _rejectXslt = xsltBinding;
        _fragmentBase = fragmentBase;
        _fragmentLanguage = fragmentLanguage;
        if (!TryGetRoot(start, out var root))
        {
            return FragmentStatus.Failed;
        }

        _fragmentNamespaces = SourceNamespaces(root);
        var kind = Classify(root);
        rootName = LocalName(root);
        if (!IsAllowedRoot(target, kind))
        {
            return IsSupportedLater(target, kind) ? FragmentStatus.Unsupported : FragmentStatus.WrongRoot;
        }

        _contextOptional = target == FragmentTarget.LibraryOrRule && kind == CoreElement.Rule;
        fragment = kind switch
        {
            CoreElement.Library => ReadLibrary(root),
            CoreElement.Pattern => ParsePattern(root, isGroup: false),
            CoreElement.Group => Gate2025(root, "group") ? ParsePattern(root, isGroup: true) : null,
            CoreElement.Rule => ParseRule(root),
            CoreElement.Assert => ParseAssert(root),
            CoreElement.Report => ParseReport(root),
            CoreElement.Diagnostic => ParseDiagnostic(root),
            CoreElement.Let => ParseLet(root),
            CoreElement.Active => ParseActive(root),
            CoreElement.Ns => ParseNamespace(root),
            CoreElement.Title => ParseTitle(root),
            CoreElement.Param => Gate2025(root, "param") ? ParseParam(root) : null,
            CoreElement.Phase => ParsePhase(root),
            CoreElement.Rules => Gate2025(root, "rules") ? ParseRules(root) : null,
            CoreElement.Diagnostics => ParseDiagnostics(root),
            CoreElement.Properties => ParseProperties(root),
            _ => ParseParagraph(root),
        };
        return _failed || fragment is null ? FragmentStatus.Failed : FragmentStatus.Parsed;
    }

    // The ns declarations of the schema that holds a fragment selected by id, so the fragment keeps the bindings of its source document
    // (#2260); null when the fragment is the document element itself, which the schema-wide declarations then serve.
    private List<SchematronNamespace>? SourceNamespaces(XmlNode fragment)
    {
        var top = fragment;
        while (!top.Parent.IsEmpty && top.Parent.Kind != XmlNodeKind.Document)
        {
            top = top.Parent;
        }

        if (top == fragment || Classify(top) != CoreElement.Schema)
        {
            return null;
        }

        var namespaces = new List<SchematronNamespace>();
        for (var child = SkipToElement(top.FirstChild); !child.IsEmpty; child = SkipToElement(child.NextSibling))
        {
            if (
                Classify(child) == CoreElement.Ns
                && Attribute(child, "prefix") is { } prefix
                && Attribute(child, "uri") is { } uri
            )
            {
                namespaces.Add(new SchematronNamespace(Location(child), prefix, uri));
            }
        }

        return namespaces;
    }

    private static bool IsAllowedRoot(FragmentTarget target, CoreElement kind) =>
        target switch
        {
            FragmentTarget.Container => kind is CoreElement.Ns or CoreElement.Phase || IsLibraryContent(kind),
            FragmentTarget.LibraryContainer => IsLibraryContent(kind),
            FragmentTarget.Pattern => kind
                is CoreElement.Rule
                    or CoreElement.Title
                    or CoreElement.Paragraph
                    or CoreElement.Param
                    or CoreElement.Let,
            FragmentTarget.Rule => kind
                is CoreElement.Assert
                    or CoreElement.Report
                    or CoreElement.Paragraph
                    or CoreElement.Title
                    or CoreElement.Let,
            FragmentTarget.Diagnostics => kind == CoreElement.Diagnostic,
            FragmentTarget.Phase => kind is CoreElement.Paragraph or CoreElement.Let or CoreElement.Active,
            _ => kind is CoreElement.Library or CoreElement.Rule,
        };

    private static bool IsLibraryContent(CoreElement kind) =>
        kind
            is CoreElement.Library
                or CoreElement.Pattern
                or CoreElement.Group
                or CoreElement.Let
                or CoreElement.Param
                or CoreElement.Paragraph
                or CoreElement.Title
                or CoreElement.Diagnostics
                or CoreElement.Properties
                or CoreElement.Rules;

    // The roots the grammar allows at the place, which no release-1 work package reads as an included document.
    private static bool IsSupportedLater(FragmentTarget target, CoreElement kind) =>
        target switch
        {
            FragmentTarget.Container or FragmentTarget.LibraryContainer => kind == CoreElement.Extends,
            FragmentTarget.Rule => kind == CoreElement.Extends,
            _ => false,
        };

    private SchematronInclude ParseInclude(
        XmlNode element,
        int index = 0,
        int letIndex = 0,
        int parameterIndex = 0,
        int foreignIndex = 0,
        int paragraphIndex = 0,
        int namespaceIndex = 0,
        int phaseIndex = 0
    )
    {
        var href = Required(element, "href");
        RejectChildren(element, "include");
        return new SchematronInclude(
            Location(element),
            href,
            index,
            letIndex,
            parameterIndex,
            foreignIndex,
            paragraphIndex,
            namespaceIndex,
            phaseIndex
        )
        {
            Language = InheritedLanguage(element),
        };
    }

    // An extends with href at the top level of a schema or library is an include of a library: the resolver merges it at the
    // position of the element, in document order (#389). With rule there is no rule context to extend.
    private SchematronInclude? ParseTopLevelExtends(
        XmlNode element,
        string parent,
        int index,
        int letIndex,
        int parameterIndex,
        int foreignIndex,
        int paragraphIndex,
        int namespaceIndex,
        int phaseIndex
    )
    {
        var rule = Attribute(element, "rule");
        var href = Attribute(element, "href");
        var valid = CheckExtendsAttributes(element, rule, href);
        RejectChildren(element, "extends");
        if (valid && href is null)
        {
            Report(
                SchematronDiagnosticCodes.Unsupported,
                $"The element 'extends' with the attribute 'rule' has no rule context in '{parent}'; use 'href' to merge a library.",
                Location(element)
            );
            return null;
        }

        return valid
            ? new SchematronInclude(
                Location(element),
                href!,
                index,
                letIndex,
                parameterIndex,
                foreignIndex,
                paragraphIndex,
                namespaceIndex,
                phaseIndex
            )
            {
                Language = InheritedLanguage(element),
                FromExtends = true,
            }
            : null;
    }

    private bool CheckExtendsAttributes(XmlNode element, string? rule, string? href)
    {
        if (rule is null != href is null)
        {
            return true;
        }

        Report(
            rule is null ? SchematronDiagnosticCodes.AttributeMissing : SchematronDiagnosticCodes.AttributeInvalid,
            "The element 'extends' requires exactly one of the attributes 'rule' and 'href'.",
            Location(element)
        );
        return false;
    }

    private SchematronExtends ParseExtends(XmlNode element)
    {
        var rule = Attribute(element, "rule");
        var href = Attribute(element, "href");
        _ = CheckExtendsAttributes(element, rule, href);
        RejectChildren(element, "extends");
        return new SchematronExtends(Location(element), rule, href) { Language = InheritedLanguage(element) };
    }
}
