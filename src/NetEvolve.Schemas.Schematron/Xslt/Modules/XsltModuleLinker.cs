namespace NetEvolve.Schemas.Schematron.Xslt.Modules;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The import-tree linker (XSLT 2.0 section 3.10, design #150 EP-14): it loads the modules that <c>xsl:include</c> and
/// <c>xsl:import</c> name, through the shared <see cref="IModuleLoader"/> and so through the core resolver, and gives every
/// declaration the import precedence of its level. A level is a module with everything it includes; an include is spliced at its
/// position and shares the rank, an import opens a child level, and the rank counts the completed levels of a depth-first walk in
/// document order, so a child ranks below the level that imports it and the principal module ranks highest.
/// </summary>
/// <remarks>
/// <para>
/// One instance per link, not thread-safe. The walk keeps an explicit stack and never recurses, so the depth of a chain of modules
/// is bounded by <c>MaxExternalResources</c> and not by the stack. A module is identified by the system identifier the resolver
/// returns, and also by the resolved URI of the reference (the core <c>UriReference</c>, the helper of the loader): a module that
/// is reached again is neither fetched nor parsed nor counted again and gets one more placement over the same tree. A module that
/// includes or imports itself, directly or through others, is the error XTSE0180 or XTSE0210 at the reference that closes the
/// cycle. The <c>xsl:include</c> and <c>xsl:import</c> elements are consumed here and never reach the declarations.
/// </para>
/// <para>
/// The top-level children of a module root are the declarations: XSLT elements are kept, an element of another namespace is a
/// user-defined data element and is ignored, an element without a namespace (XTSE0130) and character data (XTSE0120) are errors, and
/// an <c>xsl:import</c> after any other element is XTSE0200 (an include counts as another element). A principal module is given as
/// the list of the top-level elements of the schema, so its Schematron elements neither precede nor follow an import.
/// </para>
/// <para>
/// The sum of the sizes of all modules of a build is bounded by <c>MaxInputSize</c>, on top of <c>MaxResourceSize</c> for each
/// module and <c>MaxExternalResources</c> for their number: the loader keeps one running sum per build (the Schematron
/// <c>include</c> counts too) and reports NES0007 at the reference whose module crosses it. A module that is reached again is not
/// loaded again, so a diamond counts it once.
/// </para>
/// <para>
/// Limitations: <c>xml:base</c> is not applied; the version attribute of the module root is not checked.
/// </para>
/// </remarks>
internal sealed partial class XsltModuleLinker
{
    private const string IncludeCycleConstraint = "XTSE0180";
    private const string ImportCycleConstraint = "XTSE0210";
    private const string ImportPlacementConstraint = "XTSE0200";
    private const string NoNamespaceConstraint = "XTSE0130";
    private const string TextConstraint = "XTSE0120";
    private const string StructureConstraint = "XTSE0010";

    // A module that is reached again is placed again for every reference, so the placements multiply per import level without a load.
    private const int MaxPlacements = XsltFrame.DefaultMaxSequenceLength;

    private readonly IModuleLoader _loader;
    private readonly IProblemSink _problems;
    private readonly CancellationToken _cancellationToken;
    private readonly XsltReferenceCondition? _condition;
    private readonly XsltRootShadow? _rootShadow;
    private readonly XsltLocationShadow? _locationShadow;
    private readonly Dictionary<string, Module?> _byUri = new(StringComparer.Ordinal);
    private readonly HashSet<string> _active = new(StringComparer.Ordinal);
    private readonly List<Placement> _placements = [];

    // The owner and the xsl:with-param children of the xsl:use-package that reads each package, by package.
    private readonly Dictionary<string, (string Owner, List<XPathNode>? Supplies)> _suppliers = new(
        StringComparer.Ordinal
    );
    private (string Owner, List<XPathNode>? Supplies) _supplier;
    private readonly bool _xslt4;
    private bool _failed;
    private int _rank;

    /// <summary>Creates a linker.</summary>
    /// <param name="loader">The loader of the build; its counts are shared with the Schematron <c>include</c>.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <param name="cancellationToken">The token that the loads observe.</param>
    /// <param name="condition">
    /// Evaluates the <c>use-when</c> of an <c>xsl:include</c> or <c>xsl:import</c>; an excluded reference is dropped before it is
    /// loaded or counted as a declaration. <see langword="null"/> keeps every reference.
    /// </param>
    /// <param name="packageResolver">The locator of the packages of <c>xsl:use-package</c>, or <see langword="null"/> when the host registered none.</param>
    /// <param name="namespaces">The namespaces of the schema, which bind a prefix in a package name test that the element does not bind.</param>
    /// <param name="packageLocations"><see langword="true"/> under <c>xslt4</c>, where <c>xsl:use-package</c> may have <c>xsl:package-location</c> children.</param>
    /// <param name="xslt4">
    /// <see langword="true"/> under <c>xslt4</c>: a duplicate <c>xsl:include</c> of one level is ignored, a module may be a simplified
    /// stylesheet, and the <c>fixed-namespaces</c> attribute of a module root is read (#2908).
    /// </param>
    /// <param name="rootShadow">Evaluates the shadow attributes of a module root, such as <c>_fixed-namespaces</c> (#3035); <see langword="null"/> reads none.</param>
    /// <param name="locationShadow">Evaluates the shadow attributes of an <c>xsl:package-location</c> (#3078); <see langword="null"/> reads none.</param>
    /// <exception cref="ArgumentNullException"><paramref name="loader"/> or <paramref name="problems"/> is <see langword="null"/>.</exception>
    internal XsltModuleLinker(
        IModuleLoader loader,
        IProblemSink problems,
        CancellationToken cancellationToken,
        XsltReferenceCondition? condition = null,
        IXsltPackageResolver? packageResolver = null,
        IReadOnlyList<SchematronNamespace>? namespaces = null,
        bool packageLocations = false,
        bool xslt4 = false,
        XsltRootShadow? rootShadow = null,
        XsltLocationShadow? locationShadow = null
    )
    {
        ArgumentNullException.ThrowIfNull(loader);
        ArgumentNullException.ThrowIfNull(problems);

        _loader = loader;
        _problems = problems;
        _cancellationToken = cancellationToken;
        _condition = condition;
        _packageResolver = packageResolver;
        _namespaces = namespaces ?? [];
        _packageLocations = packageLocations;
        _xslt4 = xslt4;
        _rootShadow = rootShadow;
        _locationShadow = locationShadow;
    }

    /// <summary>Links the principal module with the modules it includes and imports.</summary>
    /// <param name="principal">The top-level elements of the principal module, in document order.</param>
    /// <param name="principalSystemId">The system identifier of the principal module, or <see langword="null"/>.</param>
    /// <param name="set">The declarations with their precedence, also when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when no problem was reported.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="principal"/> is <see langword="null"/>.</exception>
    internal bool TryLink(IReadOnlyList<XPathNode> principal, string? principalSystemId, out XsltModuleSet set)
    {
        ArgumentNullException.ThrowIfNull(principal);

        var items = new List<XPathNode>();
        for (var i = 0; i < principal.Count; i++)
        {
            Collect(principal[i], principalSystemId, items);
        }

        var root = new Module(principalSystemId, Seal(items, principalSystemId));
        if (principalSystemId is not null)
        {
            _byUri[principalSystemId] = root;
        }

        Walk(root, new Level(), DeclarePrincipal);

        CheckAttributeSetClashes();
        var declarations = new XsltModuleDeclaration[_placements.Count];
        for (var i = 0; i < declarations.Length; i++)
        {
            var placement = _placements[i];
            declarations[i] = new XsltModuleDeclaration(
                placement.Element,
                placement.SystemId,
                placement.Level.Rank,
                placement.Level.First,
                placement.Owner,
                placement.Supply,
                placement.SupplyOwner
            );
        }

        set = new XsltModuleSet(declarations, null, Views);
        return !_failed;
    }

    // Walks a module with everything it includes and imports, depth first in document order; declare gets every other element with
    // its level and returns false to stop. The rank of a level is known only when the level is complete.
    private void Walk(Module root, Level first, Func<XPathNode, string?, Level, bool> declare)
    {
        if (root.SystemId is not null)
        {
            _ = first.Modules.Add(root.SystemId);
        }

        var stack = new List<Frame>();
        Push(stack, root, first, true);
        while (stack.Count > 0)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var frame = stack[stack.Count - 1];
            if (frame.Next == frame.Module.Items.Length)
            {
                stack.RemoveAt(stack.Count - 1);
                Pop(frame);
                continue;
            }

            var element = frame.Module.Items[frame.Next++];
            var isImport = XsltElementReader.IsXslt(element.Node, "import");
            if (isImport || XsltElementReader.IsXslt(element.Node, "include"))
            {
                Enter(element, isImport, frame, stack);
            }
            else if (!declare(element, frame.Module.SystemId, frame.Level))
            {
                // Every placed declaration needs the rank of its level, also after a stop.
                while (stack.Count > 0)
                {
                    Pop(stack[stack.Count - 1]);
                    stack.RemoveAt(stack.Count - 1);
                }
            }
        }
    }

    private bool DeclarePrincipal(XPathNode element, string? systemId, Level level)
    {
        if (XsltElementReader.IsXslt(element.Node, "use-package"))
        {
            UsePackage(element, XsltPackageViews.Principal, systemId, null, 0, false);
        }
        else if (_placements.Count >= MaxPlacements)
        {
            ReportPlacementLimit(element, systemId);
            return false;
        }
        else
        {
            _placements.Add(new Placement(element, systemId, level));
        }

        return true;
    }

    private void Push(List<Frame> stack, Module module, Level level, bool opensLevel)
    {
        if (module.SystemId is not null)
        {
            _ = _active.Add(module.SystemId);
        }

        stack.Add(new Frame(module, level, opensLevel));
    }

    // The rank of a level is the number of levels that completed before it, plus one.
    private void Pop(Frame frame)
    {
        if (frame.Module.SystemId is not null)
        {
            _ = _active.Remove(frame.Module.SystemId);
        }

        if (frame.OpensLevel)
        {
            frame.Level.Rank = ++_rank;
        }
    }

    private void Enter(XPathNode element, bool isImport, Frame parent, List<Frame> stack)
    {
        var systemId = parent.Module.SystemId;
        var kind = isImport ? "xsl:import" : "xsl:include";
        if (!XsltElementReader.TryGetAttribute(element, "href", out var href))
        {
            Report(
                SchematronDiagnosticCodes.AttributeMissing,
                $"The {kind} element has no href attribute.",
                element,
                systemId,
                StructureConstraint
            );
            return;
        }

        var reference = new ModuleReference(
            isImport ? ModuleKind.XsltImport : ModuleKind.XsltInclude,
            href,
            systemId,
            XsltElementResolver.LocationOf(element, systemId)
        );
        if (!TryResolve(in reference, out var module))
        {
            return;
        }

        // XSLT 4.0 (xsl:include): a repeated include in one level, and an include of the module that opens the level, are ignored.
        if (_xslt4 && !isImport && module.SystemId is not null && !parent.Level.Modules.Add(module.SystemId))
        {
            return;
        }

        if (module.SystemId is not null && _active.Contains(module.SystemId))
        {
            Report(
                SchematronDiagnosticCodes.IncludeCycle,
                $"The module '{module.SystemId}' {(isImport ? "imports" : "includes")} itself, directly or through other modules.",
                element,
                systemId,
                isImport ? ImportCycleConstraint : IncludeCycleConstraint
            );
            return;
        }

        var level = parent.Level;
        if (isImport)
        {
            level = new Level { First = _rank + 1 };
            if (module.SystemId is not null)
            {
                _ = level.Modules.Add(module.SystemId);
            }
        }

        Push(stack, module, level, isImport);
    }

    // Finds the module by the resolved URI before asking the loader, so that a module that is reached again costs no load, and by the
    // system identifier after it, because a resolver may return one identifier for several spellings of a reference.
    private bool TryResolve(in ModuleReference reference, out Module module)
    {
        var key = UriReference.Resolve(reference.Href, reference.BaseUri).Uri;
        if (key is not null && _byUri.TryGetValue(key, out var cached))
        {
            module = cached!;
            return cached is not null;
        }

        if (!_loader.TryLoad(in reference, _cancellationToken, out var loaded, out var problem))
        {
            _failed = true;
            // A module that cannot be retrieved or parsed is XTSE0165, whatever the loader reports.
            _problems.Add(
                new SchematronProblem(
                    problem.Code,
                    problem.Message,
                    problem.Location,
                    problem.Constraint ?? "XTSE0165",
                    problem.ErrorNamespace,
                    problem.IsUncatchable
                )
            );
            module = null!;
            return false;
        }

        // A module that is not a stylesheet is cached as null: its error is reported once, and a further reference neither reloads
        // it nor counts it against MaxExternalResources again.
        if (!_byUri.TryGetValue(loaded.SystemId, out var read))
        {
            _ = TryRead(in loaded, in reference, out read);
            _byUri.Add(loaded.SystemId, read);
        }

        if (key is not null)
        {
            _byUri[key] = read;
        }

        module = read!;
        return read is not null;
    }

    private bool TryRead(in LoadedModule loaded, in ModuleReference reference, out Module? module)
    {
        var root = loaded.Root.Node.FirstChild;
        while (!root.IsEmpty && root.Kind != XmlNodeKind.Element)
        {
            root = root.NextSibling;
        }

        // XSLT 4.0 (simplified stylesheet modules): any other element is the one template rule of a stylesheet.
        if (
            _xslt4
            && !root.IsEmpty
            && !(XsltElementReader.IsXslt(root, "stylesheet") || XsltElementReader.IsXslt(root, "transform"))
            && XsltSimplifiedStylesheet.TryWrap(new XPathNode(root), XPathLimits.Default, true, out var wrapped)
        )
        {
            root = wrapped;
        }

        if (
            root.IsEmpty
            || !(XsltElementReader.IsXslt(root, "stylesheet") || XsltElementReader.IsXslt(root, "transform"))
        )
        {
            _failed = true;
            var problem = new SchematronProblem(
                SchematronDiagnosticCodes.ModuleInvalid,
                $"The module '{loaded.SystemId}' is not a stylesheet module: its root element is neither xsl:stylesheet nor xsl:transform.",
                reference.Location
            );
            _problems.Add(in problem);
            module = null;
            return false;
        }

        if (_xslt4 && !CheckRootAttributes(new XPathNode(root), loaded.SystemId))
        {
            module = null;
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
                    "The root element of a stylesheet module must not have character data as a child.",
                    new XPathNode(root),
                    loaded.SystemId,
                    TextConstraint
                );
            }
        }

        module = new Module(loaded.SystemId, Seal(items, loaded.SystemId));
        return true;
    }

    // The fixed-namespaces attribute of the root of a module (XSLT 4.0) is read before any expression of the module is compiled.
    private bool CheckRootAttributes(XPathNode root, string? systemId)
    {
        if (
            (_rootShadow is null || _rootShadow(root, systemId, _problems))
            && XsltFixedNamespaces.TryRegister(root, systemId, _loader, _problems, _cancellationToken)
        )
        {
            return true;
        }

        _failed = true;
        return false;
    }

    // An XSLT element is a declaration or a reference, an element of another namespace is user-defined data, and one without a namespace is an error.
    private void Collect(XPathNode element, string? systemId, List<XPathNode> items)
    {
        ArgumentNullException.ThrowIfNull(element.Tree);

        var name = element.Node.Name;
        if (name.NamespaceUri.IsEmpty)
        {
            Report(
                SchematronDiagnosticCodes.ElementMisplaced,
                "A top-level element of a stylesheet module must be in a namespace.",
                element,
                systemId,
                NoNamespaceConstraint
            );
        }
        else if (
            string.Equals(
                element.Tree.Names.GetString(name.NamespaceUri),
                XsltInstructionRegistry.Namespace,
                StringComparison.Ordinal
            )
        )
        {
            if (_condition is not null && IsReference(element.Node) && IsExcluded(element, systemId))
            {
                return;
            }

            items.Add(element);
        }
    }

    private static bool IsReference(XmlNode node) =>
        XsltElementReader.IsXslt(node, "import") || XsltElementReader.IsXslt(node, "include");

    // An excluded reference is removed before it is loaded and before the placement of the imports is checked (XSLT 2.0 section 3.12).
    private bool IsExcluded(XPathNode element, string? systemId)
    {
        if (_condition!(element, systemId, _problems, out var excluded))
        {
            return excluded;
        }

        // A condition that failed is reported once; the reference is not loaded on top of it.
        _failed = true;
        return true;
    }

    // Every xsl:import precedes all other top-level elements of its module; an xsl:include counts as another element.
    private XPathNode[] Seal(List<XPathNode> items, string? systemId)
    {
        var seenOther = false;
        foreach (var item in items)
        {
            if (!XsltElementReader.IsXslt(item.Node, "import"))
            {
                seenOther = true;
            }
            else if (seenOther)
            {
                Report(
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:import element must precede all other top-level elements of its module.",
                    item,
                    systemId,
                    ImportPlacementConstraint
                );
            }
        }

        return items.ToArray();
    }

    // The walk stops at the first declaration over the limit: every further placement of the same tree would fail the same way.
    private void ReportPlacementLimit(XPathNode element, string? systemId)
    {
        _failed = true;
        var problem = new SchematronProblem(
            CoreDiagnosticCodes.ExternalResourceLimitExceeded,
            $"The modules of the build are placed more than {MaxPlacements} times in total: a module that is included or imported again counts once for every reference.",
            XsltElementResolver.LocationOf(element, systemId)
        );
        _problems.Add(in problem);
    }

    private void Report(
        DiagnosticCode code,
        string message,
        XPathNode element,
        string? systemId,
        string? constraint = null
    )
    {
        _failed = true;
        var problem = new SchematronProblem(
            code,
            message,
            XsltElementResolver.LocationOf(element, systemId),
            constraint
        );
        _problems.Add(in problem);
    }

    private sealed class Module
    {
        internal Module(string? systemId, XPathNode[] items)
        {
            SystemId = systemId;
            Items = items;
        }

        internal string? SystemId { get; }

        internal XPathNode[] Items { get; }
    }

    private sealed class Level
    {
        internal int Rank { get; set; }

        // The modules that the level holds: the one that opens it and every module that it includes (XSLT 4.0, xsl:include).
        internal HashSet<string> Modules { get; } = [];

        // The lowest rank of the levels this level imports, directly or indirectly; those are the ranks First to Rank - 1.
        internal int First { get; set; } = 1;
    }

    private sealed class Frame
    {
        internal Frame(Module module, Level level, bool opensLevel)
        {
            Module = module;
            Level = level;
            OpensLevel = opensLevel;
        }

        internal Module Module { get; }

        internal Level Level { get; }

        internal bool OpensLevel { get; }

        internal int Next { get; set; }
    }

    private readonly struct Placement
    {
        internal Placement(
            XPathNode element,
            string? systemId,
            Level level,
            string owner = XsltPackageViews.Principal,
            XPathNode? supply = null,
            string supplyOwner = XsltPackageViews.Principal
        )
        {
            Supply = supply;
            SupplyOwner = supplyOwner;
            Element = element;
            SystemId = systemId;
            Level = level;
            Owner = owner;
        }

        internal XPathNode Element { get; }

        internal string? SystemId { get; }

        internal Level Level { get; }

        internal string Owner { get; }

        internal XPathNode? Supply { get; }

        internal string SupplyOwner { get; }
    }
}
