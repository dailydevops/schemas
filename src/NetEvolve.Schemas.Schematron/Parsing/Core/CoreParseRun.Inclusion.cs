namespace NetEvolve.Schemas.Schematron.Parsing.Core;

using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// The <c>include</c> and <c>extends</c> elements and the documents they point at (design #137 AP-4, AP-22; #202).
/// </summary>
/// <remarks>
/// <para>
/// Limitations: <c>include</c> is read in <c>schema</c>, <c>library</c>, <c>pattern</c>, <see langword="group"/>, <c>rule</c>,
/// <c>diagnostics</c>, and <c>phase</c>; in a <c>schema</c> or <c>library</c> the included document may also be a <c>ns</c>
/// (schema only), <c>phase</c> (schema only), <see langword="let"/>, <c>param</c>, <c>p</c>, <c>title</c>, <c>diagnostics</c>, <c>properties</c>, or <c>rules</c>. <c>extends</c> is read in <c>rule</c> only (top-level
/// <c>extends</c> is #389). An included document is parsed as a fragment of one of the roots listed at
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

        var kind = Classify(root);
        rootName = LocalName(root);
        if (!IsAllowedRoot(target, kind))
        {
            return IsSupportedLater(target, kind) ? FragmentStatus.Unsupported : FragmentStatus.WrongRoot;
        }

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

    private static bool IsAllowedRoot(FragmentTarget target, CoreElement kind) =>
        target switch
        {
            FragmentTarget.Container => kind is CoreElement.Ns or CoreElement.Phase || IsLibraryContent(kind),
            FragmentTarget.LibraryContainer => IsLibraryContent(kind),
            FragmentTarget.Pattern => kind == CoreElement.Rule,
            FragmentTarget.Rule => kind is CoreElement.Assert or CoreElement.Report or CoreElement.Paragraph,
            FragmentTarget.Diagnostics => kind == CoreElement.Diagnostic,
            FragmentTarget.Phase => kind is CoreElement.Paragraph or CoreElement.Let or CoreElement.Active,
            FragmentTarget.LibraryOrRule => kind is CoreElement.Library or CoreElement.Rule,
            _ => kind == CoreElement.Library,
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
            FragmentTarget.Pattern => kind
                is CoreElement.Title
                    or CoreElement.Paragraph
                    or CoreElement.Param
                    or CoreElement.Let,
            FragmentTarget.Rule => kind is CoreElement.Title or CoreElement.Let or CoreElement.Extends,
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

    private SchematronExtends ParseExtends(XmlNode element)
    {
        var rule = Attribute(element, "rule");
        var href = Attribute(element, "href");
        if (rule is null == href is null)
        {
            Report(
                rule is null ? SchematronDiagnosticCodes.AttributeMissing : SchematronDiagnosticCodes.AttributeInvalid,
                "The element 'extends' requires exactly one of the attributes 'rule' and 'href'.",
                Location(element)
            );
        }

        RejectChildren(element, "extends");
        return new SchematronExtends(Location(element), rule, href) { Language = InheritedLanguage(element) };
    }
}
