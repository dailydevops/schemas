namespace NetEvolve.Schemas.Schematron.Xslt.Modules;

using System;
using System.Collections.Generic;
using System.Globalization;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.AttributeSets;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Globals;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Schematron.Xslt.UsedPackages;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The package half of the linker (DEF-13, XSLT 3.0 section 3.5): <c>xsl:use-package</c> with <c>xsl:accept</c> and
/// <c>xsl:expose</c>, for packages whose components are public, private, or final functions and named templates, without
/// overriding. The package is found through the <see cref="IXsltPackageResolver"/> of the host (the highest version that matches the
/// <c>package-version</c> pattern), fetched through the module loader (so the deny-by-default resolver and the limits apply), and
/// its declarations are placed with the system identifier of the package as their owner. The linker also records what each owner
/// sees of the packages it uses; the compile resolves a name through that view, so a private component is unreachable from outside
/// its package and two packages may declare the same name.
/// </summary>
/// <remarks>
/// <para>
/// The default visibility of a component is <see langword="private"/>. A used component is accepted with the visibility it is exported with
/// (<see langword="public"/> or <c>final</c>) unless an <c>xsl:accept</c> narrows it (<see langword="private"/>, <c>hidden</c>, or <see langword="public"/> to <c>final</c>);
/// accepting with a higher visibility is an error. A package exports its own components with the declared visibility and the
/// components it accepted only when an <c>xsl:expose</c> says so; <c>xsl:expose</c> may also raise a private component of the package.
/// </para>
/// <para>
/// <c>xsl:override</c> replaces a public function or named template of a package, for the package too (#2344). A use with <c>xsl:override</c> or <c>xsl:with-param</c> reads the package again under an owner key of its own, with every package it uses, so two packages may use one package with different overrides (#2597); a plain use shares one instance.
/// A template rule (<c>match</c>, with or without a <c>name</c> that also overrides the named template) in an <c>xsl:override</c> is added to every public mode it names, which must all belong to one package, at a higher precedence than its rules.
/// A function, named template, variable, parameter, or attribute set with <c>visibility="abstract"</c> has no body and must be overridden by every <c>xsl:use-package</c> that
/// uses its package (XTSE3040). <c>xsl:original</c> in an override reaches the replaced body (#2344). xsl:output is accepted and ignored. Not supported, each reported as <see cref="SchematronDiagnosticCodes.XsltUnsupported"/> at the element: an
/// override of anything else, and every declaration of a package other than a function, a named template (with or without a match pattern), a variable, a parameter,
/// an attribute set, a key, a decimal format, xsl:output, xsl:character-map, a matching template, and a mode (the rest). A matching template, an attribute set, a key, and a decimal format of a package are
/// private to it: only the components of the package use them (#2344). A named mode with visibility public or final is a component: a using module that accepts it merges its matching templates into its own mode of that name. A package nesting is
/// bounded by <see cref="MaxPackageDepth"/>; a package that uses itself, directly or through others, is
/// <see cref="SchematronDiagnosticCodes.IncludeCycle"/>.
/// </para>
/// </remarks>
internal sealed partial class XsltModuleLinker
{
    private const int MaxPackageDepth = 32;

    private readonly bool _packageLocations;

    private readonly IXsltPackageResolver? _packageResolver;
    private readonly IReadOnlyList<Model.SchematronNamespace> _namespaces;
    private readonly Dictionary<string, Package?> _packages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _uses = new(StringComparer.Ordinal);
    private readonly HashSet<string> _overridden = new(StringComparer.Ordinal);
    private readonly HashSet<string> _supplied = new(StringComparer.Ordinal);

    // The number of the last package instance that a specialized use got, and whether the next package that is loaded is such an instance (#2597).
    private int _instances;
    private bool _isolateNext;

    // The attribute sets that an xsl:override replaces, as owner and component key: a declaration of the using module that is homonymous with one is XTSE3055.
    private readonly HashSet<string> _overriddenSets = new(StringComparer.Ordinal);
    private readonly HashSet<string> _activePackages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<XsltVisibleComponent>> _views = new(StringComparer.Ordinal);

    // The globals that each owner reads by name: the planner key of each, and the name the owner writes for it (#2344).
    private readonly Dictionary<string, Dictionary<string, string>> _globalViews = new(StringComparer.Ordinal);

    private XsltPackageViews? Views => _views.Count == 0 ? null : new XsltPackageViews(_views, _globalViews);

    private Dictionary<string, string> GlobalViewOf(string owner)
    {
        if (!_globalViews.TryGetValue(owner, out var view))
        {
            view = new Dictionary<string, string>(StringComparer.Ordinal);
            _globalViews.Add(owner, view);
        }

        return view;
    }

    // A used package: the components it declares and accepts, keyed for the lookup of an xsl:accept and an xsl:expose.
    private sealed class Package
    {
        internal Dictionary<string, XsltPackageComponent> Components { get; } = new(StringComparer.Ordinal);

        internal string Id { get; set; } = string.Empty;

        // The system identifier of the package document; Id differs from it for an instance of a specialized use (#2597).
        internal string SystemId { get; set; } = string.Empty;

        // The components that the package declares itself, in all of its modules; registered when every level has its rank.
        internal List<(
            XsltPackageComponent Component,
            Level Level,
            XPathNode Item,
            string SystemId,
            bool IsParameter
        )> Own { get; } = [];

        // The top-level xsl:param declarations of the package itself, by component key (#2900).
        internal Dictionary<string, PackageParameter> Parameters { get; } = new(StringComparer.Ordinal);
    }

    private sealed class PackageParameter
    {
        internal PackageParameter(XPathNode element, string owner)
        {
            Element = element;
            Owner = owner;
        }

        internal XPathNode Element { get; }

        internal string Owner { get; }
    }

    // The keys of the parameters of the package that is being used: under xslt4 they are private, so a name in xsl:accept or xsl:override gets a precise message.
    private HashSet<string> _parameterKeys = [];

    // Handles one xsl:use-package of the module of an owner; into holds the components of the package that is being read, or null for the principal module.
    private void UsePackage(XPathNode element, string owner, string? systemId, Package? into, int depth, bool isolated)
    {
        if (!XsltElementReader.TryGetAttribute(element, "name", out var name))
        {
            Report(
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:use-package element has no name attribute.",
                element,
                systemId,
                StructureConstraint
            );
            return;
        }

        var text = XsltElementReader.TryGetAttribute(element, "package-version", out var written) ? written : "*";
        if (!XsltPackageVersionPattern.TryParse(text, out var pattern))
        {
            Report(
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The package-version '{text}' of xsl:use-package is not supported: use an exact version such as '1.2', a prefix such as '1.*' (or '*'), a lower bound such as '1.2+', a range such as '1.2 to 1.5' or 'to 1.5.*', or a comma-separated list of these.",
                element,
                systemId
            );
            return;
        }

        if (
            !TryReadUseChildren(
                element,
                systemId,
                out var accepts,
                out var overrides,
                out var locations,
                out var supplies
            )
        )
        {
            return;
        }

        // A use with xsl:override or xsl:with-param, and every use inside such an instance, gets a package instance of its own (#2597).
        _isolateNext = isolated || overrides.Count > 0 || supplies.Count > 0;
        if (!TryLoadPackage(element, name, text, pattern, systemId, depth, locations, out var package))
        {
            return;
        }

        if (!SupplyParameters(supplies, package, systemId, owner, out var supplied))
        {
            return;
        }

        _parameterKeys = [.. package.Parameters.Keys];
        var accepted = Accept(package, accepts, systemId);
        var overridden =
            overrides.Count > 0 || supplied || accepted?.Exists(c => c.Visibility == XsltVisibility.Abstract) == true;
        if (accepted is null || !TrackUses(accepted, overridden, package.Id, element, systemId))
        {
            return;
        }

        if (supplied)
        {
            foreach (var parameter in package.Parameters.Values)
            {
                _ = _supplied.Add(parameter.Owner);
            }
        }

        if (overridden && !ApplyOverrides(overrides, element, accepted, systemId, into is not null))
        {
            return;
        }

        if (!_views.TryGetValue(owner, out var view))
        {
            view = [];
            _views.Add(owner, view);
        }

        foreach (var component in accepted)
        {
            AddToView(view, component, element, systemId);
            if (component.Kind == XsltComponentKind.Variable)
            {
                GlobalViewOf(owner)[XsltPackageViews.GlobalKey(component.Owner, component.Name)] = VariableKey.Of(
                    component.Name.NamespaceName,
                    component.Name.LocalName
                );
            }

            if (into is not null && !into.Components.ContainsKey(component.Key))
            {
                into.Components.Add(
                    component.Key,
                    new XsltPackageComponent(
                        component.Kind,
                        component.Name,
                        component.Arity,
                        component.Owner,
                        XsltVisibility.Private,
                        component.Visibility
                    )
                );
            }
        }
    }

    // XSLT 4.0 draft, "Supplying Package Parameters": the xsl:with-param children give the value of the stylesheet parameters of the used package.
    // A name that the package does not declare as a parameter is ignored. The value of a static parameter is evaluated with the static values of the build (XsltDeclarations.TryFilter), and so is the value of a sequence constructor.
    private bool SupplyParameters(
        List<XPathNode> supplies,
        Package package,
        string? systemId,
        string owner,
        out bool supplied
    )
    {
        supplied = false;
        var ok = true;
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var with in supplies)
        {
            if (!XsltElementReader.TryGetAttribute(with, "name", out var written))
            {
                Report(
                    SchematronDiagnosticCodes.AttributeMissing,
                    "The xsl:with-param element of xsl:use-package has no name attribute.",
                    with,
                    systemId
                );
                ok = false;
                continue;
            }

            if (!XsltTemplateNames.TryExpand(with, written, _namespaces, out var name, out _, out _))
            {
                Report(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The name '{written}' of the xsl:with-param element of xsl:use-package is not a valid name.",
                    with,
                    systemId
                );
                ok = false;
                continue;
            }

            var key = XsltPackageComponent.KeyOf(XsltComponentKind.Variable, name, 0);
            if (!names.Add(key))
            {
                Report(
                    SchematronDiagnosticCodes.LetDuplicate,
                    $"The parameter '{written}' is supplied more than once by the xsl:use-package.",
                    with,
                    systemId
                );
                ok = false;
                continue;
            }

            if (!package.Parameters.TryGetValue(key, out var parameter))
            {
                continue;
            }

            // A static parameter is settled before any body compiles, so its value comes from the select attribute.
            if (HasBody(with) && XsltGlobalCompile.IsStaticGlobal(parameter.Element))
            {
                ok = ReportUnsupported(
                    with,
                    systemId,
                    $"The xsl:with-param '{written}' of xsl:use-package with a sequence constructor is not supported for a static parameter: use the select attribute (#2900)."
                );
                continue;
            }

            for (var i = 0; i < _placements.Count; i++)
            {
                var placement = _placements[i];
                if (placement.Element.Equals(parameter.Element) && placement.Owner == parameter.Owner)
                {
                    _placements[i] = new Placement(
                        placement.Element,
                        placement.SystemId,
                        placement.Level,
                        placement.Owner,
                        with,
                        owner
                    );
                    supplied = true;
                }
            }
        }

        return ok;
    }

    // A package that is used without xsl:override and xsl:with-param has one instance per build, so it must not be reached through an instance that another use overrides or supplies.
    private bool TrackUses(
        List<AcceptedComponent> accepted,
        bool overrides,
        string direct,
        XPathNode element,
        string? systemId
    )
    {
        var owners = new HashSet<string>(StringComparer.Ordinal);
        foreach (var component in accepted)
        {
            _ = owners.Add(component.Owner);
        }

        foreach (var owner in owners)
        {
            // An owner that reaches this use through a re-export of the used package is the same instance, not a further use.
            _ = _uses.TryGetValue(owner, out var count);
            if (string.Equals(owner, direct, StringComparison.Ordinal))
            {
                _uses[owner] = ++count;
            }

            if (_overridden.Contains(owner) || _supplied.Contains(owner) || (overrides && count > 1))
            {
                return ReportUnsupported(
                    element,
                    systemId,
                    "A package that is overridden by an xsl:override or given a value by an xsl:with-param must be used by exactly one xsl:use-package: a second use of the package is not supported."
                );
            }
        }

        return true;
    }

    // Each override is placed under the owner of the component it replaces, one import level above the package, so the tables and the views find it.
    private bool ApplyOverrides(
        List<XPathNode> overrides,
        XPathNode use,
        List<AcceptedComponent> accepted,
        string? systemId,
        bool insidePackage
    )
    {
        var level = new Level { First = _rank + 1, Rank = _rank + 1 };
        _rank++;
        var done = new HashSet<string>(StringComparer.Ordinal);
        var before = new HashSet<string>(_overridden, StringComparer.Ordinal);
        var ok = true;
        foreach (var node in overrides)
        {
            for (var child = node.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
            {
                if (child.Kind != XmlNodeKind.Element)
                {
                    continue;
                }

                var item = new XPathNode(child);
                ok &= ApplyOverride(item, accepted, systemId, level, done);
            }
        }

        foreach (var component in accepted)
        {
            // Inside a package an abstract component may stay open when the package exposes it as abstract (checked after its xsl:expose elements).
            if (component.Visibility == XsltVisibility.Abstract && !insidePackage)
            {
                Report(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"XTSE3040: the abstract {KindName(component.Kind)} '{component.Name.LocalName}' is not overridden by the xsl:use-package.",
                    use,
                    systemId
                );
                ok = false;
            }
        }

        if (ok)
        {
            var owners = new HashSet<string>(_overridden, StringComparer.Ordinal);
            owners.ExceptWith(before);
            ViewOriginals(owners);
        }

        return ok;
    }

    private bool ApplyOverride(
        XPathNode item,
        List<AcceptedComponent> accepted,
        string? systemId,
        Level level,
        HashSet<string> done
    )
    {
        if (IsMatchTemplate(item))
        {
            return ApplyRuleOverride(item, accepted, systemId, level);
        }

        if (KindOf(item) is not { } kind)
        {
            return ReportUnsupported(
                item,
                systemId,
                "An xsl:override may only hold xsl:function, named xsl:template, xsl:variable, xsl:param, and xsl:attribute-set declarations in this version."
            );
        }

        // A named template with a match pattern is the component and a rule of its mode at once: the mode must be a public mode of the same package.
        string? ruleOwner = null;
        if (IsNamedMatchTemplate(item) && !TryResolveRuleMode(item, accepted, systemId, out ruleOwner))
        {
            return false;
        }

        if (!TryReadComponent(item, kind, out var signature))
        {
            Report(
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The signature of the overriding {Describe(item)} is not valid.",
                item,
                systemId
            );
            return false;
        }

        var key = XsltPackageComponent.KeyOf(kind, signature.Name, signature.Arity);
        AcceptedComponent? target = null;
        foreach (var component in accepted)
        {
            if (component.Key == key)
            {
                target = component;
                break;
            }
        }

        if (target is null || target.Visibility is not (XsltVisibility.Public or XsltVisibility.Abstract))
        {
            Report(
                SchematronDiagnosticCodes.AttributeInvalid,
                target is null && _parameterKeys.Contains(key)
                        ? $"The overriding {Describe(item)} names the parameter '{signature.Name.LocalName}': a stylesheet parameter is always private and cannot be overridden under xslt4."
                    : target is null
                        ? $"The overriding {Describe(item)} '{signature.Name.LocalName}' matches no component that the package makes visible."
                    : $"The component '{signature.Name.LocalName}' is final and cannot be overridden.",
                item,
                systemId
            );
            return false;
        }

        if (
            kind == XsltComponentKind.AttributeSet
            && target.Visibility == XsltVisibility.Abstract
            && UsesOriginalSet(item)
        )
        {
            // The override counts as given, so the completeness check does not add an XTSE3040 for the same set.
            target.Visibility = XsltVisibility.Public;
            Report(
                SchematronDiagnosticCodes.AttributeInvalid,
                $"XTSE3075: xsl:original cannot be used in the override of the abstract attribute set '{signature.Name.LocalName}'.",
                item,
                systemId
            );
            return false;
        }

        if (ruleOwner is not null && ruleOwner != target.Owner)
        {
            return ReportUnsupported(
                item,
                systemId,
                "A named template with a match pattern in an xsl:override whose mode comes from another package than the template is not supported."
            );
        }

        if (!done.Add(key))
        {
            Report(
                SchematronDiagnosticCodes.LetDuplicate,
                $"The component '{signature.Name.LocalName}' is overridden more than once.",
                item,
                systemId
            );
            return false;
        }

        if (_placements.Count >= MaxPlacements)
        {
            ReportPlacementLimit(item, systemId);
            return false;
        }

        target.Visibility = XsltVisibility.Public;
        _ = _overridden.Add(target.Owner);
        if (kind == XsltComponentKind.AttributeSet)
        {
            _ = _overriddenSets.Add(target.Owner + "\n" + key);
        }

        // A variable has no xsl:original: the replaced declaration stays in place and loses to the override on the import precedence.
        if (kind != XsltComponentKind.Variable)
        {
            MoveOriginal(target.Owner, kind, key);
        }

        _placements.Add(new Placement(item, systemId, level, target.Owner));
        return true;
    }

    // A template rule in an xsl:override is no component: it is added to a public mode of the package at the precedence of the override level,
    // so it wins over the rules of the package, and xsl:next-match reaches them (XSLT 3.0 3.5.4, #2344).
    private bool ApplyRuleOverride(XPathNode item, List<AcceptedComponent> accepted, string? systemId, Level level)
    {
        if (!TryResolveRuleMode(item, accepted, systemId, out var owner) || owner is null)
        {
            return false;
        }

        if (_placements.Count >= MaxPlacements)
        {
            ReportPlacementLimit(item, systemId);
            return false;
        }

        _ = _overridden.Add(owner);
        _placements.Add(new Placement(item, systemId, level, owner));
        return true;
    }

    private bool TryResolveRuleMode(
        XPathNode item,
        List<AcceptedComponent> accepted,
        string? systemId,
        out string? owner
    )
    {
        owner = null;
        var tokens = XsltElementReader.TryGetAttribute(item, "mode", out var written)
            ? written.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            : [];
        if (tokens.Length == 0 || Array.Exists(tokens, t => t[0] == '#'))
        {
            Report(
                SchematronDiagnosticCodes.AttributeInvalid,
                "XTSE3440: a template rule in an xsl:override must name its mode, which cannot be #all, #unnamed or #default.",
                item,
                systemId
            );
            return false;
        }

        if (ContainsApplyImports(item))
        {
            Report(
                SchematronDiagnosticCodes.AttributeInvalid,
                "XTSE3460: xsl:apply-imports cannot appear in a template rule of an xsl:override; use xsl:next-match.",
                item,
                systemId
            );
            return false;
        }

        // Every named mode must be a public mode of the package; the rule is placed once, so all of them must belong to one owner.
        foreach (var token in tokens)
        {
            AcceptedComponent? target = null;
            if (XsltTemplateNames.TryExpand(item, token, _namespaces, out var name, out _, out _))
            {
                var key = XsltPackageComponent.KeyOf(XsltComponentKind.Mode, name, 0);
                target = accepted.Find(c => c.Key == key);
            }

            if (target is null || target.Visibility != XsltVisibility.Public)
            {
                Report(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The mode '{token}' of the overriding template rule is not a public mode that the package makes visible.",
                    item,
                    systemId
                );
                return false;
            }

            if (owner is not null && !string.Equals(owner, target.Owner, StringComparison.Ordinal))
            {
                return ReportUnsupported(
                    item,
                    systemId,
                    "A template rule in an xsl:override that names modes of different packages is not supported."
                );
            }

            owner = target.Owner;
        }

        return true;
    }

    private static bool ContainsApplyImports(XPathNode item)
    {
        var pending = new Stack<XPathNode>();
        pending.Push(item);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            for (var child = current.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
            {
                if (child.Kind != XmlNodeKind.Element)
                {
                    continue;
                }

                var node = new XPathNode(child);
                if (XsltElementReader.IsXslt(child, "apply-imports"))
                {
                    return true;
                }

                pending.Push(node);
            }
        }

        return false;
    }

    // The declaration that an override replaces moves to the owner of the originals of its package, where only xsl:original reaches it (#2344).
    private void MoveOriginal(string owner, XsltComponentKind kind, string key)
    {
        var highest = -1;
        for (var i = 0; i < _placements.Count; i++)
        {
            var placement = _placements[i];
            if (
                string.Equals(placement.Owner, owner, StringComparison.Ordinal)
                && KindOf(placement.Element) == kind
                && TryReadComponent(placement.Element, kind, out var found)
                && XsltPackageComponent.KeyOf(kind, found.Name, found.Arity) == key
            )
            {
                // An attribute set may be declared several times in a package; the override replaces all of them (3.5.3.3).
                if (kind == XsltComponentKind.AttributeSet)
                {
                    MoveTo(i, XsltPackageViews.OriginalOf(owner));
                }
                else if (highest < 0 || placement.Level.Rank > _placements[highest].Level.Rank)
                {
                    highest = i;
                }
            }
        }

        // xsl:original reaches the declaration of the highest import precedence.
        if (highest >= 0)
        {
            MoveTo(highest, XsltPackageViews.OriginalOf(owner));
        }
    }

    private void MoveTo(int index, string owner)
    {
        var placement = _placements[index];
        _placements[index] = new Placement(placement.Element, placement.SystemId, placement.Level, owner);
    }

    // The original of a package sees what the package sees: the components of its used packages and its own components, by name.
    private void ViewOriginals(HashSet<string> owners)
    {
        foreach (var owner in owners)
        {
            var view = new List<XsltVisibleComponent>();
            if (_views.TryGetValue(owner, out var own))
            {
                view.AddRange(own);
            }

            foreach (var placement in _placements)
            {
                if (!string.Equals(placement.Owner, owner, StringComparison.Ordinal))
                {
                    continue;
                }

                if (
                    KindOf(placement.Element) is { } kind
                    && kind is not (XsltComponentKind.Variable or XsltComponentKind.AttributeSet)
                    && TryReadComponent(placement.Element, kind, out var found)
                )
                {
                    view.Add(new XsltVisibleComponent(kind, found.Name, found.Arity, owner));
                }
            }

            _views[XsltPackageViews.OriginalOf(owner)] = view;
        }
    }

    private void AddToView(
        List<XsltVisibleComponent> view,
        AcceptedComponent component,
        XPathNode element,
        string? systemId
    )
    {
        foreach (var known in view)
        {
            if (
                known.Kind == component.Kind
                && known.Name == component.Name
                && (!known.IsFunction || known.Arity == component.Arity)
            )
            {
                if (!string.Equals(known.Owner, component.Owner, StringComparison.Ordinal))
                {
                    Report(
                        SchematronDiagnosticCodes.LetDuplicate,
                        $"The {KindName(component.Kind)} '{component.Name.LocalName}' is accepted from two packages.",
                        element,
                        systemId
                    );
                }

                return;
            }
        }

        view.Add(new XsltVisibleComponent(component.Kind, component.Name, component.Arity, component.Owner));
    }

    private bool TryReadUseChildren(
        XPathNode element,
        string? systemId,
        out List<XPathNode> accepts,
        out List<XPathNode> overrides,
        out List<PackageLocation> locations,
        out List<XPathNode> supplies
    )
    {
        accepts = [];
        overrides = [];
        locations = [];
        supplies = [];
        var ok = true;
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind != XmlNodeKind.Element)
            {
                continue;
            }

            if (XsltElementReader.IsXslt(child, "accept"))
            {
                accepts.Add(new XPathNode(child));
            }
            else if (XsltElementReader.IsXslt(child, "override"))
            {
                overrides.Add(new XPathNode(child));
            }
            else if (_xslt4 && XsltElementReader.IsXslt(child, "with-param"))
            {
                supplies.Add(new XPathNode(child));
            }
            else if (_packageLocations && XsltElementReader.IsXslt(child, "package-location"))
            {
                if (!TryReadLocation(new XPathNode(child), systemId, out var location))
                {
                    ok = false;
                }
                else if (location is not null)
                {
                    locations.Add(location);
                }
            }
            else
            {
                ok = false;
                Report(
                    SchematronDiagnosticCodes.ElementMisplaced,
                    _xslt4
                            ? "The xsl:use-package element may only have xsl:package-location, xsl:with-param, xsl:accept, and xsl:override children."
                        : _packageLocations
                            ? "The xsl:use-package element may only have xsl:package-location, xsl:accept, and xsl:override children."
                        : "The xsl:use-package element may only have xsl:accept and xsl:override children.",
                    new XPathNode(child),
                    systemId,
                    StructureConstraint
                );
            }
        }

        return ok;
    }

    private bool TryLoadPackage(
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
        if (depth >= MaxPackageDepth)
        {
            Report(
                SchematronDiagnosticCodes.IncludeCycle,
                $"The packages are nested more than {MaxPackageDepth} levels deep at '{name}'.",
                element,
                systemId
            );
            return false;
        }

        if (locations.Count > 0)
        {
            return TryLoadFromLocations(element, name, versionText, pattern, systemId, depth, locations, out package);
        }

        if (!TrySelect(element, name, versionText, pattern, systemId, out var candidate))
        {
            return false;
        }

        return TryLoadAt(element, name, candidate.Location, systemId, depth, null, null, null, out package)
            == Fetch.Found;
    }

    private enum Fetch
    {
        Found,
        NotFound,
        Failed,
    }

    // Loads and reads the package at a location. With skipped, a resource that is missing or refused is not an error: it is added to
    // skipped and the result is NotFound. With pattern, the version of the package is checked against it (a located package declares
    // its own version).
    private Fetch TryLoadAt(
        XPathNode element,
        string name,
        string href,
        string? systemId,
        int depth,
        List<SchematronProblem>? skipped,
        XsltPackageVersionPattern? pattern,
        string? versionText,
        out Package package,
        string? archiveEntry = null
    )
    {
        package = null!;
        var isolate = _isolateNext;
        var location = XsltElementResolver.LocationOf(element, systemId);

        var reference = new ModuleReference(ModuleKind.XsltPackage, href, systemId, location, archiveEntry);

        // The cache is keyed by the system identifier; an entry of an archive has its own, known only after the load.
        var key = archiveEntry is null ? UriReference.Resolve(reference.Href, reference.BaseUri).Uri : null;
        if (!isolate && pattern is null && key is not null && _packages.TryGetValue(key, out var cached))
        {
            package = cached!;
            return cached is not null ? Fetch.Found : Fetch.Failed;
        }

        if (!_loader.TryLoad(in reference, _cancellationToken, out var loaded, out var problem))
        {
            if (
                skipped is not null
                && (
                    problem.Code == CoreDiagnosticCodes.ResourceNotFound
                    || problem.Code == CoreDiagnosticCodes.ResourceDenied
                )
            )
            {
                skipped.Add(problem);
                return Fetch.NotFound;
            }

            _failed = true;
            _problems.Add(in problem);
            return Fetch.Failed;
        }

        if (pattern is not null && !HasMatchingVersion(in loaded, element, name, pattern, versionText!, systemId))
        {
            return Fetch.Failed;
        }

        if (_activePackages.Contains(loaded.SystemId))
        {
            Report(
                SchematronDiagnosticCodes.IncludeCycle,
                $"The package '{name}' uses itself, directly or through other packages.",
                element,
                systemId
            );
            return Fetch.Failed;
        }

        // An instance of a specialized use is read again outside the cache, under an owner key of its own; the system identifier stays the base URI of its declarations.
        Package? read;
        if (isolate)
        {
            _ = _activePackages.Add(loaded.SystemId);
            read = TryReadPackage(
                in loaded,
                name,
                in reference,
                depth,
                InstanceOwner(loaded.SystemId),
                out var instance
            )
                ? instance
                : null;
            _ = _activePackages.Remove(loaded.SystemId);
        }
        else if (!_packages.TryGetValue(loaded.SystemId, out read))
        {
            _ = _activePackages.Add(loaded.SystemId);
            read = TryReadPackage(in loaded, name, in reference, depth, loaded.SystemId, out var result)
                ? result
                : null;
            _ = _activePackages.Remove(loaded.SystemId);
            _packages.Add(loaded.SystemId, read);
        }

        // The packages that were read above set the flag for their own uses: the next location of this use starts from its own value.
        _isolateNext = isolate;
        if (key is not null && !isolate)
        {
            _packages[key] = read;
        }

        package = read!;
        return read is not null ? Fetch.Found : Fetch.Failed;
    }

    // The candidates come from the host; the highest version that matches the pattern wins.
    private bool TrySelect(
        XPathNode element,
        string name,
        string versionText,
        XsltPackageVersionPattern pattern,
        string? systemId,
        out XsltPackageCandidate best,
        bool quiet = false
    )
    {
        best = null!;
        var location = XsltElementResolver.LocationOf(element, systemId);
        if (_packageResolver is null)
        {
            if (quiet)
            {
                return false;
            }

            _failed = true;
            var missing = new SchematronProblem(
                CoreDiagnosticCodes.ResourceNotFound,
                $"The package '{name}' is not resolved: no IXsltPackageResolver is registered for the validator.",
                location
            );
            _problems.Add(in missing);
            return false;
        }

        XsltPackageVersion bestVersion = default;
        foreach (var candidate in _packageResolver.GetCandidates(name, _cancellationToken) ?? [])
        {
            if (candidate is null)
            {
                continue;
            }

            if (!XsltPackageVersion.TryParse(candidate.Version, out var version))
            {
                Report(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The version '{candidate.Version}' that the package resolver gives for '{name}' is not a numeric version such as '1.2.3'.",
                    element,
                    systemId
                );
                return false;
            }

            if (pattern.IsMatch(version) && (best is null || version.CompareTo(bestVersion) > 0))
            {
                best = candidate;
                bestVersion = version;
            }
        }

        if (best is not null || quiet)
        {
            return best is not null;
        }

        _failed = true;
        var problem = new SchematronProblem(
            CoreDiagnosticCodes.ResourceNotFound,
            $"No package '{name}' with a version that matches '{versionText}' is available from the package resolver.",
            location
        );
        _problems.Add(in problem);
        return false;
    }

    // The owner of the declarations of the package is the system identifier of the document, or a key of its own for an instance of a specialized use (#2597).
    private string InstanceOwner(string systemId) =>
        string.Concat(systemId, "\u0002", (++_instances).ToString(CultureInfo.InvariantCulture));

    private bool TryReadPackage(
        in LoadedModule loaded,
        string name,
        in ModuleReference reference,
        int depth,
        string owner,
        out Package package
    )
    {
        package = new Package { Id = owner, SystemId = loaded.SystemId };
        var root = loaded.Root.Node.FirstChild;
        while (!root.IsEmpty && root.Kind != XmlNodeKind.Element)
        {
            root = root.NextSibling;
        }

        if (root.IsEmpty || !XsltElementReader.IsXslt(root, "package"))
        {
            _failed = true;
            var problem = new SchematronProblem(
                SchematronDiagnosticCodes.ModuleInvalid,
                $"The module '{loaded.SystemId}' is not a package: its root element is not xsl:package.",
                reference.Location
            );
            _problems.Add(in problem);
            return false;
        }

        var rootNode = new XPathNode(root);
        if (_xslt4 && !CheckRootAttributes(rootNode, loaded.SystemId))
        {
            return false;
        }

        if (
            !XsltElementReader.TryGetAttribute(rootNode, "name", out var declared)
            || !string.Equals(declared, name, StringComparison.Ordinal)
        )
        {
            Report(
                SchematronDiagnosticCodes.ModuleInvalid,
                $"The module '{loaded.SystemId}' is the package '{(declared ?? string.Empty)}', not the package '{name}' that the package resolver gave.",
                rootNode,
                loaded.SystemId
            );
            return false;
        }

        var items = new List<XPathNode>();
        for (var child = root.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element)
            {
                Collect(new XPathNode(child), loaded.SystemId, items);
            }
            else if (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            {
                Report(
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The root element of a package must not have character data as a child.",
                    rootNode,
                    loaded.SystemId,
                    TextConstraint
                );
            }
        }

        var exposes = new List<XPathNode>();
        var ok = !_failed;
        var id = loaded.SystemId;
        var read = package;
        Walk(new Module(id, Seal(items, id)), new Level { First = _rank + 1 }, (item, systemId, level) =>
        {
            if (_placements.Count >= MaxPlacements)
            {
                ReportPlacementLimit(item, systemId);
                ok = false;
                return false;
            }

            ok &= ReadDeclaration(item, systemId!, read, level, exposes, depth);
            return true;
        });
        ok &= !_failed;
        ok &= RegisterOwn(read);

        foreach (var expose in exposes)
        {
            ok &= Expose(expose, package, loaded.SystemId);
        }

        foreach (var component in package.Components.Values)
        {
            if (
                component.Ceiling == XsltVisibility.Abstract
                && component.Exported != XsltVisibility.Abstract
                && !string.Equals(component.Owner, owner, StringComparison.Ordinal)
            )
            {
                Report(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"XTSE3040: the abstract component '{component.Name.LocalName}' is neither overridden nor exposed as abstract by the package.",
                    rootNode,
                    loaded.SystemId
                );
                ok = false;
            }
        }

        return ok;
    }

    private bool ReadDeclaration(
        XPathNode item,
        string systemId,
        Package package,
        Level level,
        List<XPathNode> exposes,
        int depth
    )
    {
        if (XsltElementReader.IsXslt(item.Node, "use-package"))
        {
            UsePackage(
                item,
                package.Id,
                systemId,
                package,
                depth + 1,
                !string.Equals(package.Id, package.SystemId, StringComparison.Ordinal)
            );
            return !_failed;
        }

        if (XsltElementReader.IsXslt(item.Node, "expose"))
        {
            if (!string.Equals(systemId, package.SystemId, StringComparison.Ordinal))
            {
                Report(
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:expose element is only allowed as a child of xsl:package, not in an included or imported module.",
                    item,
                    systemId,
                    StructureConstraint
                );
                return false;
            }

            exposes.Add(item);
            return true;
        }

        // A named mode is a component; the declaration is placed below like every other mode.
        if (XsltElementReader.IsXslt(item.Node, "mode") && !ReadMode(item, systemId, package, level))
        {
            return false;
        }

        // xsl:output is no component; the serialization declarations are parsed and ignored (#33), so a package may declare it.
        // A key, a decimal format, and a whitespace declaration are private to the package: no component, no view.
        if (
            XsltElementReader.IsXslt(item.Node, "output")
            || XsltElementReader.IsXslt(item.Node, "character-map")
            || XsltElementReader.IsXslt(item.Node, "key")
            || XsltElementReader.IsXslt(item.Node, "decimal-format")
            || XsltElementReader.IsXslt(item.Node, "strip-space")
            || XsltElementReader.IsXslt(item.Node, "preserve-space")
            || XsltElementReader.IsXslt(item.Node, "accumulator")
            || XsltElementReader.IsXslt(item.Node, "mode")
            || IsMatchTemplate(item)
        )
        {
            if (_placements.Count >= MaxPlacements)
            {
                ReportPlacementLimit(item, systemId);
                return false;
            }

            _placements.Add(new Placement(item, systemId, level, package.Id));
            return true;
        }

        if (KindOf(item) is not { } kind)
        {
            return ReportUnsupported(
                item,
                systemId,
                $"The XSLT declaration '{Describe(item)}' in a used package is not supported: a package may only declare functions, named templates, matching templates, modes, variables, parameters, attribute sets, keys, accumulators, and decimal formats."
            );
        }

        var isVariable = kind == XsltComponentKind.Variable;

        var ok = TryReadVisibility(item, systemId, out var visibility);
        // XSLT 4.0 draft, "Visibility of Components": a stylesheet parameter is always private, whatever its visibility attribute says.
        var isParameter = _xslt4 && XsltElementReader.IsXslt(item.Node, "param");
        if (isParameter)
        {
            visibility = XsltVisibility.Private;
        }

        var isAbstract = visibility == XsltVisibility.Abstract;
        // XSLT 3.0 10.2.2: an abstract attribute set has no xsl:attribute children and no use-attribute-sets attribute.
        if (isAbstract && kind == XsltComponentKind.AttributeSet && HasAttributeSetBody(item))
        {
            Report(
                SchematronDiagnosticCodes.ElementMisplaced,
                "An abstract xsl:attribute-set has no xsl:attribute children and no use-attribute-sets attribute (XSLT 3.0 10.2.2).",
                item,
                systemId,
                StructureConstraint
            );
            ok = false;
        }

        if (
            isAbstract
            && kind != XsltComponentKind.AttributeSet
            && (HasBody(item) || (isVariable && XsltElementReader.TryGetAttribute(item, "select", out _)))
        )
        {
            Report(
                SchematronDiagnosticCodes.ElementMisplaced,
                isVariable
                    ? $"An abstract {Describe(item)} has neither a select attribute nor content."
                    : $"An abstract {Describe(item)} may only have xsl:param children.",
                item,
                systemId,
                StructureConstraint
            );
            ok = false;
        }

        if (TryReadComponent(item, kind, out var component))
        {
            if (isVariable)
            {
                GlobalViewOf(package.Id)[XsltPackageViews.GlobalKey(package.Id, component.Name)] = VariableKey.Of(
                    component.Name.NamespaceName,
                    component.Name.LocalName
                );
            }

            package.Own.Add(
                (
                    new XsltPackageComponent(
                        kind,
                        component.Name,
                        component.Arity,
                        package.Id,
                        visibility,
                        isParameter ? XsltVisibility.Private
                            : visibility is XsltVisibility.Final or XsltVisibility.Abstract ? visibility
                            : XsltVisibility.Public
                    ),
                    level,
                    item,
                    systemId,
                    isParameter
                )
            );
        }

        if (_placements.Count >= MaxPlacements)
        {
            ReportPlacementLimit(item, systemId);
            return false;
        }

        // An abstract component has no body: the override of the using package is the only declaration.
        if (!isAbstract)
        {
            _placements.Add(new Placement(item, systemId, level, package.Id));
        }

        return ok;
    }

    // Of the declarations of one component the one of the highest import precedence counts, also over an accepted component of
    // that name; within one level the first one counts.
    private bool RegisterOwn(Package package)
    {
        var ok = true;
        var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (component, level, item, systemId, isParameter) in package.Own)
        {
            var key = component.Key;
            var known = ranks.TryGetValue(key, out var rank);

            // XSLT 3.0 10.2.2: every declaration that makes up one attribute set of a package carries the same visibility.
            // An absent attribute counts as private; an explicit private is not told apart from it (the lenient reading).
            if (
                known
                && component.Kind == XsltComponentKind.AttributeSet
                && package.Components[key].Exported != component.Exported
            )
            {
                Report(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The attribute set '{component.Name.LocalName}' is declared with different visibility values in one package (XSLT 3.0 10.2.2).",
                    item,
                    systemId
                );
                ok = false;
            }

            if (known && rank >= level.Rank)
            {
                continue;
            }

            ranks[key] = level.Rank;
            package.Components[key] = component;
            if (isParameter)
            {
                package.Parameters[key] = new PackageParameter(item, package.Id);
            }
            else
            {
                _ = package.Parameters.Remove(key);
            }
        }

        return ok;
    }

    private static bool HasAttributeSetBody(XPathNode item)
    {
        if (XsltElementReader.TryGetAttribute(item, "use-attribute-sets", out _))
        {
            return true;
        }

        for (var child = item.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (XsltElementReader.IsXslt(child, "attribute"))
            {
                return true;
            }
        }

        return false;
    }

    // XTSE3075: xsl:original names the overridden set in the use-attribute-sets of the set or of any element inside it.
    private static bool UsesOriginalSet(XPathNode item)
    {
        var pending = new Stack<XPathNode>();
        pending.Push(item);
        var names = item.Tree!.Names;
        var original = VariableKey.Of(XsltInstructionRegistry.Namespace, "original");
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            for (var a = current.Node.FirstAttribute; !a.IsEmpty; a = a.NextAttribute)
            {
                if (
                    string.Equals(names.GetString(a.Name.Local), "use-attribute-sets", StringComparison.Ordinal)
                    && Array.Exists(
                        a.StringValue.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries),
                        token => XsltAttributeSetTable.TryKey(current, token, out var key) && key == original
                    )
                )
                {
                    return true;
                }
            }

            for (var child = current.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
            {
                if (child.Kind == XmlNodeKind.Element)
                {
                    pending.Push(new XPathNode(child));
                }
            }
        }

        return false;
    }

    private static bool HasBody(XPathNode item)
    {
        for (var child = item.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (
                (child.Kind == XmlNodeKind.Element && !XsltElementReader.IsXslt(child, "param"))
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                return true;
            }
        }

        return false;
    }

    private bool TryReadComponent(XPathNode item, XsltComponentKind kind, out (XPathQName Name, int Arity) component)
    {
        component = default;
        if (kind == XsltComponentKind.Function)
        {
            if (
                !XsltFunctionInstruction.TryReadSignature(item, _namespaces, out var functionName, out var arity, out _)
            )
            {
                return false;
            }

            component = (functionName, arity);
            return true;
        }

        if (
            !XsltElementReader.TryGetAttribute(item, "name", out var written)
            || !XsltTemplateNames.TryExpand(item, written, _namespaces, out var name, out _, out _)
        )
        {
            return false;
        }

        component = (name, 0);
        return true;
    }

    private bool TryReadVisibility(XPathNode item, string systemId, out XsltVisibility visibility)
    {
        visibility = XsltVisibility.Private;
        if (!XsltElementReader.TryGetAttribute(item, "visibility", out var text))
        {
            return true;
        }

        switch (text.Trim())
        {
            case "public":
                visibility = XsltVisibility.Public;
                return true;
            case "private":
                return true;
            case "final":
                visibility = XsltVisibility.Final;
                return true;
            case "abstract":
                visibility = XsltVisibility.Abstract;
                return true;
            default:
                Report(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The visibility '{text}' of a component is not public, private, final, or abstract.",
                    item,
                    systemId
                );
                return false;
        }
    }

    private bool ReportUnsupported(XPathNode element, string? systemId, string message)
    {
        Report(SchematronDiagnosticCodes.XsltUnsupported, message, element, systemId);
        return false;
    }

    private static string Describe(XPathNode element)
    {
        ArgumentNullException.ThrowIfNull(element.Tree);

        return $"xsl:{element.Tree.Names.GetString(element.Node.Name.Local)}";
    }

    private sealed class AcceptedComponent
    {
        internal AcceptedComponent(XsltPackageComponent component, XsltVisibility visibility)
        {
            Kind = component.Kind;
            Name = component.Name;
            Arity = component.Arity;
            Owner = component.Owner;
            Visibility = visibility;
        }

        internal XsltComponentKind Kind { get; }

        internal bool IsFunction => Kind == XsltComponentKind.Function;

        internal XPathQName Name { get; }

        internal int Arity { get; }

        internal string Owner { get; }

        internal XsltVisibility Visibility { get; set; }

        internal string Key => XsltPackageComponent.KeyOf(Kind, Name, Arity);
    }

    // The components of the package that the using module can reach: the exported ones, narrowed by the xsl:accept elements in document order.
    private List<AcceptedComponent>? Accept(Package package, List<XPathNode> accepts, string? systemId)
    {
        var effective = new Dictionary<string, AcceptedComponent>(StringComparer.Ordinal);
        foreach (var component in package.Components.Values)
        {
            if (component.Exported is XsltVisibility.Public or XsltVisibility.Final or XsltVisibility.Abstract)
            {
                effective.Add(component.Key, new AcceptedComponent(component, component.Exported));
            }
        }

        var ok = true;
        foreach (var accept in accepts)
        {
            ok &= ApplyAccept(accept, package, effective, systemId);
        }

        if (!ok)
        {
            return null;
        }

        var result = new List<AcceptedComponent>();
        foreach (var component in effective.Values)
        {
            if (component.Visibility != XsltVisibility.Hidden)
            {
                result.Add(component);
            }
        }

        return result;
    }

    private bool ApplyAccept(
        XPathNode accept,
        Package package,
        Dictionary<string, AcceptedComponent> effective,
        string? systemId
    )
    {
        if (
            !TryReadVisibilityChange(accept, systemId, allowHidden: true, out var target)
            || !TryReadSelection(accept, systemId, out var kind, out var tests)
        )
        {
            return false;
        }

        var matched = new bool[tests.Count];
        // A name of a parameter in xsl:accept is an error under xslt4; a wildcard skips the parameters (they are private anyway).
        var named = new bool[tests.Count];
        foreach (var parameter in package.Parameters.Keys)
        {
            var declared = package.Components[parameter];
            _ = Selects(kind, declared) && tests.Matches(declared, named);
        }

        for (var i = 0; i < named.Length; i++)
        {
            named[i] = !named[i];
        }

        if (tests.FirstUnmatched(named) is { } parameterName)
        {
            Report(
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The name '{parameterName}' of the xsl:accept element is a parameter: a stylesheet parameter is always private and cannot be accepted or hidden under xslt4.",
                accept,
                systemId
            );
            return false;
        }

        foreach (var component in package.Components.Values)
        {
            if (
                component.Exported is not (XsltVisibility.Public or XsltVisibility.Final or XsltVisibility.Abstract)
                || !Selects(kind, component)
                || !tests.Matches(component, matched)
            )
            {
                continue;
            }

            var current = effective[component.Key];
            if (current.Visibility == XsltVisibility.Abstract && target != XsltVisibility.Abstract)
            {
                Report(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"XTSE3040: the abstract component '{component.Name.LocalName}' cannot be hidden or narrowed by xsl:accept; the xsl:use-package must override it.",
                    accept,
                    systemId
                );
                return false;
            }

            if (
                !(
                    target is XsltVisibility.Hidden or XsltVisibility.Private
                    || target == current.Visibility
                    || (current.Visibility == XsltVisibility.Public && target == XsltVisibility.Final)
                )
            )
            {
                Report(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The xsl:accept raises the visibility of '{component.Name.LocalName}' from {current.Visibility.ToString()} to {target.ToString()}; an accepted component can only be made less visible.",
                    accept,
                    systemId
                );
                return false;
            }

            current.Visibility = target;
        }

        return CheckExplicit(accept, tests, matched, systemId);
    }

    private bool Expose(XPathNode expose, Package package, string systemId)
    {
        if (
            !TryReadVisibilityChange(expose, systemId, allowHidden: false, out var target)
            || !TryReadSelection(expose, systemId, out var kind, out var tests)
        )
        {
            return false;
        }

        var matched = new bool[tests.Count];
        foreach (var component in package.Components.Values)
        {
            if (!Selects(kind, component) || !tests.Matches(component, matched))
            {
                continue;
            }

            var ceiling = component.Ceiling;
            if (
                (ceiling == XsltVisibility.Abstract) != (target == XsltVisibility.Abstract)
                || !(
                    target is XsltVisibility.Private or XsltVisibility.Abstract
                    || ceiling == XsltVisibility.Public
                    || (ceiling == XsltVisibility.Final && target == XsltVisibility.Final)
                )
            )
            {
                Report(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The xsl:expose gives '{component.Name.LocalName}' the visibility {target.ToString()}, which is higher than the component allows.",
                    expose,
                    systemId
                );
                return false;
            }

            component.Exported = target;
        }

        return CheckExplicit(expose, tests, matched, systemId);
    }

    private bool CheckExplicit(XPathNode element, XsltNameTests tests, bool[] matched, string? systemId)
    {
        if (tests.FirstUnmatched(matched) is not { } token)
        {
            return true;
        }

        Report(
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The name '{token}' of the {Describe(element)} element matches no component.",
            element,
            systemId
        );
        return false;
    }

    private bool TryReadVisibilityChange(
        XPathNode element,
        string? systemId,
        bool allowHidden,
        out XsltVisibility visibility
    )
    {
        visibility = XsltVisibility.Private;
        if (!XsltElementReader.TryGetAttribute(element, "visibility", out var text))
        {
            Report(
                SchematronDiagnosticCodes.AttributeMissing,
                $"The {Describe(element)} element has no visibility attribute.",
                element,
                systemId,
                StructureConstraint
            );
            return false;
        }

        switch (text.Trim())
        {
            case "public":
                visibility = XsltVisibility.Public;
                return true;
            case "private":
                return true;
            case "final":
                visibility = XsltVisibility.Final;
                return true;
            case "hidden" when allowHidden:
                visibility = XsltVisibility.Hidden;
                return true;
            case "abstract":
                visibility = XsltVisibility.Abstract;
                return true;
            default:
                Report(
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The visibility '{text}' of the {Describe(element)} element is not valid here.",
                    element,
                    systemId
                );
                return false;
        }
    }

    private bool TryReadSelection(XPathNode element, string? systemId, out string kind, out XsltNameTests tests)
    {
        tests = null!;
        kind = "*";
        if (XsltElementReader.TryGetAttribute(element, "component", out var component))
        {
            kind = component.Trim();
        }

        if (kind is not ("*" or "function" or "template" or "variable" or "attribute-set" or "mode"))
        {
            Report(
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The component '{kind}' of the {Describe(element)} element is not template, function, variable, attribute-set, mode, or *.",
                element,
                systemId
            );
            return false;
        }

        var names = XsltElementReader.TryGetAttribute(element, "names", out var written) ? written : "*";
        if (XsltNameTests.TryParse(element, names, _namespaces, out tests, out var reason))
        {
            return true;
        }

        Report(
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The names attribute of the {Describe(element)} element {reason}.",
            element,
            systemId
        );
        return false;
    }

    private static bool Selects(string kind, XsltPackageComponent component) =>
        kind == "*"
        || (kind == "function" && component.Kind == XsltComponentKind.Function)
        || (kind == "template" && component.Kind == XsltComponentKind.Template)
        || (kind == "variable" && component.Kind == XsltComponentKind.Variable)
        || (kind == "mode" && component.Kind == XsltComponentKind.Mode)
        || (kind == "attribute-set" && component.Kind == XsltComponentKind.AttributeSet);

    // A named mode of a package is a component whose visibility decides whether a using module merges its matching templates into its own mode of that name (#2344).
    // The unnamed mode and an abstract mode are not supported.
    private bool ReadMode(XPathNode item, string systemId, Package package, Level level)
    {
        if (!TryReadVisibility(item, systemId, out var visibility))
        {
            return false;
        }

        if (visibility == XsltVisibility.Abstract)
        {
            return ReportUnsupported(item, systemId, "The visibility 'abstract' of xsl:mode is not supported.");
        }

        if (!XsltElementReader.TryGetAttribute(item, "name", out var written))
        {
            return visibility is XsltVisibility.Private
                || ReportUnsupported(
                    item,
                    systemId,
                    "The unnamed mode of a used package cannot be public or final: only a named mode can be a component."
                );
        }

        if (!XsltTemplateNames.TryExpand(item, written.Trim(), _namespaces, out var name, out _, out _))
        {
            return true; // The declaration reports the invalid name when it compiles.
        }

        package.Own.Add(
            (
                new XsltPackageComponent(
                    XsltComponentKind.Mode,
                    name,
                    0,
                    package.Id,
                    visibility,
                    visibility == XsltVisibility.Final ? XsltVisibility.Final : XsltVisibility.Public
                ),
                level,
                item,
                systemId,
                false
            )
        );

        return true;
    }

    // XTSE3050: an attribute set that a module or package declares itself and an attribute set that it accepted from a used package must not be homonymous.
    // XTSE3055: the same for a declaration that is homonymous with an attribute set that an xsl:override of the module or package replaced.
    private void CheckAttributeSetClashes()
    {
        foreach (var placement in _placements)
        {
            if (
                KindOf(placement.Element) != XsltComponentKind.AttributeSet
                || !_views.TryGetValue(placement.Owner, out var view)
                || !TryReadComponent(placement.Element, XsltComponentKind.AttributeSet, out var declared)
            )
            {
                continue;
            }

            foreach (var component in view)
            {
                if (component.Kind == XsltComponentKind.AttributeSet && component.Name == declared.Name)
                {
                    var code = _overriddenSets.Contains(
                        component.Owner
                            + "\n"
                            + XsltPackageComponent.KeyOf(component.Kind, component.Name, component.Arity)
                    )
                        ? "XTSE3055"
                        : "XTSE3050";
                    Report(
                        SchematronDiagnosticCodes.LetDuplicate,
                        $"{code}: the attribute set '{declared.Name.LocalName}' is declared here and accepted from a used package.",
                        placement.Element,
                        placement.SystemId
                    );
                }
            }
        }
    }

    private static string KindName(XsltComponentKind kind) =>
        kind switch
        {
            XsltComponentKind.Function => "function",
            XsltComponentKind.Template => "template",
            XsltComponentKind.Mode => "mode",
            XsltComponentKind.AttributeSet => "attribute-set",
            _ => "variable",
        };

    // The kind of a declaration that a package or an xsl:override may hold, or null for any other declaration.
    // A matching template without a name is no component: it is private to its package, as its modes are.
    private static bool IsMatchTemplate(XPathNode item) =>
        XsltElementReader.IsXslt(item.Node, "template")
        && XsltElementReader.TryGetAttribute(item, "match", out _)
        && !XsltElementReader.TryGetAttribute(item, "name", out _);

    private static XsltComponentKind? KindOf(XPathNode item)
    {
        if (XsltElementReader.IsXslt(item.Node, "function"))
        {
            return XsltComponentKind.Function;
        }

        if (XsltElementReader.IsXslt(item.Node, "variable") || XsltElementReader.IsXslt(item.Node, "param"))
        {
            return XsltComponentKind.Variable;
        }

        if (XsltElementReader.IsXslt(item.Node, "attribute-set"))
        {
            return XsltComponentKind.AttributeSet;
        }

        // A template with a name is a component; its match pattern, if any, makes it a package-local matching template as well.
        return XsltElementReader.IsXslt(item.Node, "template") && XsltElementReader.TryGetAttribute(item, "name", out _)
            ? XsltComponentKind.Template
            : null;
    }

    private static bool IsNamedMatchTemplate(XPathNode item) =>
        XsltElementReader.IsXslt(item.Node, "template") && XsltElementReader.TryGetAttribute(item, "match", out _);
}
