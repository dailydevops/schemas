namespace NetEvolve.Schemas.Schematron.Xslt.Modules;

using System;
using System.Collections.Generic;
using System.Globalization;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Schematron.Loading.Inclusion;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Globals;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Schematron.Xslt.UsedPackages;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:package-location</c> in <c>xsl:use-package</c> (XSLT 4.0 draft, "Locating Packages", #2889), read under <c>xslt4</c> only.
/// </summary>
/// <remarks>
/// <para>
/// The locations are tried in this order: the high priority ones (no <c>is-priority</c>, or <see langword="true"/>) in document order, the
/// <see cref="IXsltPackageResolver"/> of the host, the low priority ones (<c>is-priority="false"</c>) in document order. The first
/// resource that is found is the optimal location and no other one is tried; its package is then checked against the name and the
/// version of the <c>xsl:use-package</c>. A resource is fetched through the module loader, so the deny-by-default resolver and the
/// limits of the build apply; a resource that the resolver does not find or refuses counts as not found, and when no location is
/// found every one of those problems is reported.
/// </para>
/// <para>
/// With <c>path-in-archive</c> the resource is a ZIP archive and the package is that one entry (see <see cref="ArchiveEntryReader"/>);
/// a missing entry counts as not found.
/// </para>
/// <para>
/// A relative <c>xsl:package-location</c>, <c>xsl:include</c>, or <c>xsl:import</c> inside an archived package is resolved inside the
/// archive by the module loader.
/// </para>
/// <para>
/// Limitations: an archive inside an archive fails; a <c>format</c> other than <c>xslt</c> is reported as
/// <see cref="SchematronDiagnosticCodes.XsltUnsupported"/> naming the attribute. A shadow attribute (<c>_href</c>) reads the static
/// parameters and variables declared before it in its package. <c>use-when</c> is evaluated without static parameters, like the one of
/// <c>xsl:include</c>.
/// </para>
/// </remarks>
internal sealed partial class XsltModuleLinker
{
    private const string LocationElement = "xsl:package-location";

    // One xsl:package-location that is not excluded and that passed the attribute checks.
    private sealed class PackageLocation(XPathNode element, string href, bool isPriority, string? archiveEntry)
    {
        internal XPathNode Element { get; } = element;

        internal string Href { get; } = href;

        internal bool IsPriority { get; } = isPriority;

        internal string? ArchiveEntry { get; } = archiveEntry;
    }

    private bool TryReadLocation(XPathNode child, string owner, string? systemId, out PackageLocation? location)
    {
        location = null;
        if (_condition is not null && IsExcluded(child, systemId))
        {
            // A failed condition was reported by IsExcluded and also stops the build; an excluded element is just dropped.
            return !_failed;
        }

        if (!TryApplyLocationShadows(child, owner, systemId))
        {
            return false;
        }

        var names = child.Tree!.Names;
        string? href = null;
        string? path = null;
        string? archiveType = null;
        var priority = true;
        var ok = true;
        for (var attribute = child.Node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var name = attribute.Name;
            if (!name.NamespaceUri.IsEmpty && names.GetString(name.NamespaceUri).Length > 0)
            {
                continue;
            }

            var local = names.GetString(name.Local);
            var value = attribute.StringValue;
            if (
                local is "_href" or "_format" or "_is-priority" or "_path-in-archive" or "_archive-type"
                && XsltShadowAttributes.TryGetValue(attribute, out var shadow)
            )
            {
                local = local.Substring(1);
                value = shadow;
            }

            switch (local)
            {
                case "href":
                    href = value;
                    break;
                case "is-priority":
                    if (TryParseBoolean(value, out var parsed))
                    {
                        priority = parsed;
                    }
                    else
                    {
                        ok = false;
                        Report(
                            SchematronDiagnosticCodes.AttributeInvalid,
                            $"The is-priority attribute of {LocationElement} must be yes, no, true, false, 1, or 0, not '{value}'.",
                            child,
                            systemId
                        );
                    }

                    break;
                case "format":
                    if (!string.Equals(value.Trim(), "xslt", StringComparison.Ordinal))
                    {
                        ok = false;
                        ReportLocationUnsupported(
                            child,
                            systemId,
                            $"the format '{value}' of {LocationElement} is not supported; only the format 'xslt' is read."
                        );
                    }

                    break;
                case "path-in-archive":
                    path = value;
                    break;
                case "archive-type":
                    archiveType = value;
                    break;
                case "use-when":
                    break;
                default:
                    ok = false;
                    if (local.Length > 1 && local[0] == '_')
                    {
                        ReportLocationUnsupported(
                            child,
                            systemId,
                            $"the shadow attribute {local} of {LocationElement} is not supported."
                        );
                    }
                    else
                    {
                        Report(
                            SchematronDiagnosticCodes.AttributeInvalid,
                            $"The attribute {local} is not allowed on {LocationElement}.",
                            child,
                            systemId
                        );
                    }

                    break;
            }
        }

        if (ok && href is null)
        {
            ok = false;
            Report(
                SchematronDiagnosticCodes.AttributeMissing,
                $"The {LocationElement} element has no href attribute.",
                child,
                systemId,
                StructureConstraint
            );
        }

        if (
            archiveType is not null
            && (path is null || !string.Equals(archiveType.Trim(), "zip", StringComparison.Ordinal))
        )
        {
            ok = false;
            Report(
                SchematronDiagnosticCodes.AttributeInvalid,
                $"XTSE3004: the archive-type of {LocationElement} needs path-in-archive and only 'zip' is supported, not '{archiveType}'.",
                child,
                systemId
            );
        }

        if (path is not null && ok)
        {
            // replace(., "^(!/)?(.+)", "!/$2") of the draft, without the leading "!/".
            path = path.Length > 2 && path.StartsWith("!/", StringComparison.Ordinal) ? path.Substring(2) : path;
            if (!ArchiveEntryReader.IsSafeName(path))
            {
                ok = false;
                Report(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The path-in-archive '{path}' of {LocationElement} is not a safe entry name.",
                    child,
                    systemId
                );
            }

            href = href is null ? null : ArchiveHref(href);
        }

        for (var content = child.Node.FirstChild; ok && !content.IsEmpty; content = content.NextSibling)
        {
            if (
                content.Kind == XmlNodeKind.Element
                || (content.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(content.StringValue))
            )
            {
                ok = false;
                Report(
                    SchematronDiagnosticCodes.ElementMisplaced,
                    $"The {LocationElement} element must be empty.",
                    child,
                    systemId,
                    StructureConstraint
                );
            }
        }

        if (ok)
        {
            location = new PackageLocation(child, href!, priority, path);
        }

        return ok;
    }

    // The href of an archive without a leading "zip:" or "jar:" and without everything from "!/" on.
    private static string ArchiveHref(string href)
    {
        if (href.StartsWith("zip:", StringComparison.Ordinal) || href.StartsWith("jar:", StringComparison.Ordinal))
        {
            href = href.Substring(4);
        }

        var separator = href.IndexOf("!/", StringComparison.Ordinal);
        return separator < 0 ? href : href.Substring(0, separator);
    }

    // The static values of a shadow attribute are those of the declarations placed so far in the same package (XSLT 3.0 section 3.13).
    private bool TryApplyLocationShadows(XPathNode location, string owner, string? systemId)
    {
        var shadowed = false;
        for (var attribute = location.Node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var name = attribute.Name;
            shadowed |=
                name.NamespaceUri.IsEmpty
                && location.Tree!.Names.GetString(name.Local) is { Length: > 0 } local
                && local[0] == '_';
        }

        if (!shadowed || _locationShadow is null)
        {
            return true;
        }

        if (_locationShadow(location, PrecedingDeclarations(owner), systemId, _problems))
        {
            return true;
        }

        _failed = true;
        return false;
    }

    // The declarations of a package placed so far. A static parameter that gets its value from an xsl:with-param of the using
    // xsl:use-package (#2900) carries it, and then the declarations of the using package come first: the select attribute reads them.
    private List<XsltModuleDeclaration> PrecedingDeclarations(string owner)
    {
        var preceding = new List<XsltModuleDeclaration>();
        var supplied = false;
        _ = _suppliers.TryGetValue(owner, out var supplier);
        foreach (var placement in _placements)
        {
            if (!string.Equals(placement.Owner, owner, StringComparison.Ordinal))
            {
                continue;
            }

            var supply = supplier.Supplies is null ? null : SupplyOf(placement.Element, supplier.Supplies);
            supplied |= supply is not null;
            preceding.Add(
                new XsltModuleDeclaration(
                    placement.Element,
                    placement.SystemId,
                    1,
                    1,
                    owner,
                    supply,
                    supply is null ? XsltPackageViews.Principal : supplier.Owner
                )
            );
        }

        if (supplied)
        {
            preceding.InsertRange(0, PrecedingDeclarations(supplier.Owner));
        }

        return preceding;
    }

    // The xsl:with-param that gives a static xsl:param its value, or null.
    private XPathNode? SupplyOf(XPathNode declaration, List<XPathNode> supplies)
    {
        if (
            !XsltElementReader.IsXslt(declaration.Node, "param")
            || !XsltGlobalCompile.IsStaticGlobal(declaration)
            || !TryExpandName(declaration, out var name)
        )
        {
            return null;
        }

        foreach (var with in supplies)
        {
            if (TryExpandName(with, out var other) && string.Equals(name, other, StringComparison.Ordinal))
            {
                return with;
            }
        }

        return null;
    }

    // The key of the name attribute; a bad name is reported where the declaration or the xsl:with-param is read.
    private bool TryExpandName(XPathNode element, out string key)
    {
        key = string.Empty;
        if (
            !XsltElementReader.TryGetAttribute(element, "name", out var written)
            || !XsltTemplateNames.TryExpand(element, written, _namespaces, out var name, out _, out _)
        )
        {
            return false;
        }

        key = XsltPackageComponent.KeyOf(XsltComponentKind.Variable, name, 0);
        return true;
    }

    private void ReportLocationUnsupported(XPathNode element, string? systemId, string detail) =>
        Report(SchematronDiagnosticCodes.XsltUnsupported, "XSLT 4.0: " + detail, element, systemId);

    private static bool TryParseBoolean(string text, out bool value)
    {
        switch (text.Trim())
        {
            case "yes" or "true" or "1":
                value = true;
                return true;
            case "no" or "false" or "0":
                value = false;
                return true;
            default:
                value = false;
                return false;
        }
    }

    // Tries the locations in the order of the draft; the first resource that is found is the package, which is checked once.
    private bool TryLoadFromLocations(
        XPathNode element,
        string name,
        string versionText,
        XsltPackageVersionPattern pattern,
        string? systemId,
        int depth,
        List<PackageLocation> locations,
        out Package package
    )
    {
        package = null!;
        var skipped = new List<SchematronProblem>();
        foreach (var location in locations)
        {
            if (location.IsPriority)
            {
                var result = TryLoadAt(
                    element,
                    name,
                    location.Href,
                    systemId,
                    depth,
                    skipped,
                    pattern,
                    versionText,
                    out package,
                    location.ArchiveEntry
                );
                if (result != Fetch.NotFound)
                {
                    return result == Fetch.Found;
                }
            }
        }

        if (TrySelect(element, name, versionText, pattern, systemId, out var candidate, quiet: true))
        {
            var result = TryLoadAt(
                element,
                name,
                candidate.Location,
                systemId,
                depth,
                skipped,
                null,
                null,
                out package
            );
            if (result != Fetch.NotFound)
            {
                return result == Fetch.Found;
            }
        }
        else if (_failed)
        {
            return false;
        }

        foreach (var location in locations)
        {
            if (!location.IsPriority)
            {
                var result = TryLoadAt(
                    element,
                    name,
                    location.Href,
                    systemId,
                    depth,
                    skipped,
                    pattern,
                    versionText,
                    out package,
                    location.ArchiveEntry
                );
                if (result != Fetch.NotFound)
                {
                    return result == Fetch.Found;
                }
            }
        }

        _failed = true;
        var places = string.Join(
            ", ",
            locations.ConvertAll(l => l.ArchiveEntry is null ? $"'{l.Href}'" : $"'{l.Href}!/{l.ArchiveEntry}'")
        );
        var summary = new SchematronProblem(
            CoreDiagnosticCodes.ResourceNotFound,
            $"No package '{name}' with a version that matches '{versionText}' was found at the {LocationElement} elements ({places}) or through the package resolver.",
            XsltElementResolver.LocationOf(element, systemId)
        );
        _problems.Add(in summary);
        foreach (var problem in skipped)
        {
            _problems.Add(problem);
        }

        return false;
    }

    // A package that is found at a location declares its version itself; one without a version matches the pattern '*' only.
    private bool HasMatchingVersion(
        in LoadedModule loaded,
        XPathNode element,
        string name,
        XsltPackageVersionPattern pattern,
        string versionText,
        string? systemId
    )
    {
        var root = loaded.Root.Node.FirstChild;
        while (!root.IsEmpty && root.Kind != XmlNodeKind.Element)
        {
            root = root.NextSibling;
        }

        // A root that is no package is reported by the read of the package.
        if (root.IsEmpty || !XsltElementReader.IsXslt(root, "package"))
        {
            return true;
        }

        var rootNode = new XPathNode(root);
        if (!XsltElementReader.TryGetAttribute(rootNode, "package-version", out var written))
        {
            if (string.Equals(versionText.Trim(), "*", StringComparison.Ordinal))
            {
                return true;
            }

            Report(
                SchematronDiagnosticCodes.ModuleInvalid,
                $"The package '{name}' at '{loaded.SystemId}' declares no package-version, which the package-version of the xsl:use-package requires.",
                element,
                systemId
            );
            return false;
        }

        if (XsltPackageVersion.TryParse(written, out var version) && pattern.IsMatch(version))
        {
            return true;
        }

        Report(
            SchematronDiagnosticCodes.ModuleInvalid,
            $"The package '{name}' at '{loaded.SystemId}' has the package-version '{written}', which does not match the package-version of the xsl:use-package.",
            element,
            systemId
        );
        return false;
    }
}
