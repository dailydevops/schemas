namespace NetEvolve.Schemas.Schematron.Xslt.Transform;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Loading.Inclusion;
using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Phases;
using NetEvolve.Schemas.Schematron.Pipeline;
using NetEvolve.Schemas.Schematron.Results.Mapping;
using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Embedding;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Library.Core;
using NetEvolve.Schemas.Schematron.Xslt.Modules;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Schematron.Xslt.UsedPackages;
using NetEvolve.Schemas.Schematron.Xslt.Whitespace;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Runs a stylesheet without a Schematron schema, for <c>fn:transform</c> (Functions and Operators 3.1, 16.6). It compiles the declarations
/// of the stylesheet with the compile step of the Schematron package, which no longer needs a schema, and runs the initial template or the
/// template rules of the initial mode over the source node into a result document.
/// </summary>
/// <remarks>
/// <para>
/// A stylesheet is loaded only through <see cref="XPathEvaluationContext.ResourceResolver"/> (for <c>stylesheet-location</c>, and for the
/// <c>xsl:include</c> and <c>xsl:import</c> of a stylesheet), which denies every resource until the host configures a resolver; a
/// <c>stylesheet-node</c> needs no resolver. The runner uses the <c>xslt3</c> binding.
/// </para>
/// <para>
/// Supported options: <c>stylesheet-location</c>, <c>stylesheet-node</c>, <c>source-node</c>, <c>initial-mode</c>, <c>initial-template</c>,
/// <c>stylesheet-params</c>, <c>global-context-item</c> (a node; <c>xsl:strip-space</c> applies to a source document node), <c>stylesheet-text</c>, <c>package-location</c>, <c>package-node</c>, <c>package-text</c> (a top-level <c>xsl:package</c>; <c>package-name</c> and <c>package-version</c> go through the <see cref="IXsltPackageResolver"/> of the host, FOXT0003 when none matches), <c>template-params</c>, <c>tunnel-params</c>, <c>initial-function</c>, <c>function-params</c>,
/// <c>delivery-format</c>, <c>requested-properties</c> (each must equal <c>system-property</c>, else FOXT0001), and <c>base-output-uri</c>. The template and tunnel parameters go to the initial template or to the template rules of the initial mode; the
/// initial function is called with the members of <c>function-params</c> and its result is delivered like the result of a template. The result map has the key <c>output</c> (the <c>base-output-uri</c> when that option is given). The value of <c>output</c> is a document node
/// for the delivery format <c>document</c> (the default), a string for <c>serialized</c>, and the result sequence as it is for <c>raw</c>. Each <c>xsl:result-document</c> adds a secondary result to the map, keyed by its
/// <c>href</c> resolved against <c>base-output-uri</c> (an absolute <c>href</c> needs no base; a relative one without a base is FOXT0002, the
/// same URI twice is FOXT0003), delivered as a document node, or as a string for <c>serialized</c>.
/// </para>
/// <para>
/// The delivery format <c>serialized</c> writes the result document with the unnamed <c>xsl:output</c> declarations of the principal
/// stylesheet module (a later declaration overrides the attributes of an earlier one; the default is the xml method with an XML declaration).
/// Of the attributes, <c>method</c> (xml, text, xhtml, html, json, adaptive), <c>indent</c>, <c>omit-xml-declaration</c>, and <c>item-separator</c> take
/// effect, as for <c>fn:serialize</c>; the named declarations, the declarations of imported or included modules, and the character maps are not
/// applied; the entries of the <c>serialization-params</c> map override the declarations. Limitations:
/// <c>initial-match-selection</c> (the items the template rules of the initial mode are applied to, instead of the source node),
/// <c>static-params</c>, <c>stylesheet-base-uri</c> (for <c>stylesheet-text</c>), and <c>cache</c> (validated; no stylesheet is kept) are read, and
/// <c>post-process</c> is applied by <c>fn:transform</c> itself; an
/// unsupported value of a supported option is FOXT0002, and the other options are ignored. The option <c>vendor-options</c>
/// is a no-op, and <c>xslt-version</c> is checked to be a decimal (FOXT0002 otherwise; a higher version is accepted); a version below 3.0 makes <c>global-context-item</c> ignored. The keys of <c>stylesheet-params</c> must be QNames (FOXT0002) and the option a map (XPTY0004).
/// </para>
/// </remarks>
internal sealed class XsltStylesheetRunner : IXPathTransformProvider
{
    private const string XsltNamespace = "http://www.w3.org/1999/XSL/Transform";
    private const string OutputKey = "output";
    private const long EvaluationBudgetUnits = 1_000_000_000;

    private static readonly string[] OutputFlags = ["indent", "omit-xml-declaration"];

    private readonly ValidationLimits _limits;
    private readonly IXsltPackageResolver? _packages;

    /// <summary>Initializes a new instance of the <see cref="XsltStylesheetRunner"/> class.</summary>
    /// <param name="limits">The limits of the compile and the loads, or <see langword="null"/> for the defaults.</param>
    /// <param name="packages">The resolver of <c>package-name</c> and of <c>xsl:use-package</c>, or <see langword="null"/> for none.</param>
    internal XsltStylesheetRunner(ValidationLimits? limits = null, IXsltPackageResolver? packages = null)
    {
        _limits = limits ?? ValidationLimits.Default;
        _packages = packages;
    }

    /// <inheritdoc />
    public XdmSequence Transform(in XdmSequence options, XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.CancellationToken.ThrowIfCancellationRequested();
        if (!XdmMap.TryRead(in options, out var map))
        {
            throw TransformErrors.InvalidOptions("The argument of fn:transform must be a map.");
        }

        var request = Request.Read(map!);
        if (request.PackageName is not null)
        {
            request.StylesheetLocation = SelectPackage(request, context.CancellationToken);
        }

        var resolver = (IResourceResolver?)context.ResourceResolver ?? DenyAllResourceResolver.Instance;
        var problems = new Problems();
        var compiled = Compile(request, resolver, problems, context.Limits, context.CancellationToken)
            ?? throw problems.Fail("The stylesheet did not compile");
        var secondary = new ResultDocuments();
        var output = Run(request, compiled, resolver, context, problems, secondary)
            ?? throw problems.Fail("The transformation failed");
        var merged = compiled.OutputParameters;
        if (request.SerializationParams is { } overrides)
        {
            foreach (var entry in overrides.Entries())
            {
                merged = merged.Put(entry.Key, MergeParameter(merged, entry.Key, entry.Value));
            }
        }

        var parameters = SerializationParameters.Read(merged.ToSequence());
        // With base-output-uri the principal result is keyed by that URI, otherwise by "output" (F&O 3.1, 16.6).
        // An empty principal result is left out when the stylesheet delivers through xsl:result-document (F&O 3.1, 16.6; QT3 bug 30209).
        var result =
            secondary.Items.Count > 0 && IsEmpty(output)
                ? XdmMap.Empty
                : XdmMap.Empty.Put(
                    XdmItem.FromString(request.BaseOutputUri ?? OutputKey),
                    Deliver(request, output, parameters, context)
                );
        foreach (var (href, document, serialization) in secondary.Items)
        {
            var documentParameters = parameters;
            if (serialization is not null && request.Delivery == DeliveryFormat.Serialized)
            {
                // The attributes of xsl:result-document override the xsl:output declarations; serialization-params override both.
                var own = compiled.OutputParameters;
                foreach (var entry in serialization.Entries())
                {
                    own = own.Put(entry.Key, entry.Value);
                }

                if (request.SerializationParams is { } extra)
                {
                    foreach (var entry in extra.Entries())
                    {
                        own = own.Put(entry.Key, entry.Value);
                    }
                }

                documentParameters = SerializationParameters.Read(own.ToSequence());
            }

            var key = ResolveOutputUri(href, request.BaseOutputUri);
            if (key == OutputKey || result.TryGet(XdmItem.FromString(key), out _))
            {
                throw TransformErrors.Failed($"Two result documents have the output URI '{key}' (XTDE1490).");
            }

            result = result.Put(
                XdmItem.FromString(key),
                Deliver(request, XdmSequence.Create(document), documentParameters, context)
            );
        }

        return result.ToSequence();
    }

    // package-name: the highest candidate of the resolver that matches package-version (default '*'); the document is then loaded like package-location.
    private string SelectPackage(Request request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var name = request.PackageName!;
        if (_packages is null)
        {
            throw TransformErrors.Failed(
                $"The package '{name}' is not available: no IXsltPackageResolver is registered."
            );
        }

        _ = XsltPackageVersionPattern.TryParse(request.PackageVersion ?? "*", out var pattern);
        XsltPackageCandidate? best = null;
        XsltPackageVersion bestVersion = default;
        foreach (var candidate in _packages.GetCandidates(name, cancellationToken) ?? [])
        {
            if (candidate is null)
            {
                continue;
            }

            if (!XsltPackageVersion.TryParse(candidate.Version, out var version))
            {
                throw TransformErrors.Failed(
                    $"The version '{candidate.Version}' that the package resolver gives for '{name}' is not a numeric version."
                );
            }

            if (pattern.IsMatch(version) && (best is null || version.CompareTo(bestVersion) > 0))
            {
                best = candidate;
                bestVersion = version;
            }
        }

        return best?.Location
            ?? throw TransformErrors.Failed(
                $"No package '{name}' with a version that matches '{request.PackageVersion ?? "*"}' is available (XTSE3000)."
            );
    }

    // No items, or one document node without children.
    private static bool IsEmpty(XdmSequence output) =>
        output.Count == 0
        || (
            output.Count == 1
            && output[0].TryGetNode(out var node)
            && node.Node.Kind == XmlNodeKind.Document
            && node.Node.FirstChild.IsEmpty
        );

    private static XdmSequence Deliver(
        Request request,
        XdmSequence output,
        SerializationParameters parameters,
        XPathEvaluationContext context
    ) =>
        request.Delivery == DeliveryFormat.Serialized
            ? XdmSequence.Create(
                XdmItem.FromString(SerializeFunction.SerializeItems(in output, parameters, context.Limits))
            )
            : output;

    // The key of a secondary result document: href against base-output-uri; a relative href without a base is FOXT0002.
    private static string ResolveOutputUri(string href, string? baseOutputUri) =>
        href.Length > 0 && UriReference.Resolve(href, baseOutputUri).Uri is { } absolute
            ? absolute
            : throw TransformErrors.InvalidOptions(
                $"The result document '{href}' has no output URI; give 'base-output-uri' or an absolute href."
            );

    private Compiled? Compile(
        Request request,
        IResourceResolver resolver,
        Problems problems,
        XPathLimits limits,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var settings = new BuildSettings(
            string.Empty,
            request.StaticParams,
            _limits,
            resolver,
            cancellationToken: cancellationToken
        );
        var resolved = PipelineBindings.Transform;

        var loader = new ModuleLoader(resolver, _limits);
        if (
            !TryLoadPrincipal(request, loader, problems, limits, out var principal, out var systemId, cancellationToken)
        )
        {
            return null;
        }

        var origin = new XsltStylesheetOrigin(systemId);
        var linker = new XsltModuleLinker(loader, problems, cancellationToken, packageResolver: _packages);
        if (!linker.TryLink(principal, systemId, out var modules))
        {
            return null;
        }

        if (!XsltDeclarations.TryFilter(origin, modules, resolved, settings, problems, out modules))
        {
            return null;
        }

        var registry = Instructions.ResultDocument.Registration.Wrap(
            new XsltEvaluateRegistry(XsltRegistryCatalog.Shared.Default, settings.CompileOptions)
        );
        var compiling = new CompilingBinding(XsltDeclarations.WithSignatures(resolved, origin, modules));
        var ok = XsltDeclarations.TryCompileGlobals(origin, modules, compiling, problems, out var globals, registry);
        ok &= ScopePlanner.TryPlan(
            origin,
            new PhaseSelection("#ALL", [], []),
            globals.Globals.Declarations,
            compiling,
            problems,
            out var planned
        );
        if (!ok)
        {
            return null;
        }

        ok &= XsltDeclarations.TryCompileFunctions(
            origin,
            modules,
            compiling,
            planned,
            globals,
            problems,
            out var withFunctions,
            registry
        );
        ok &= XsltDeclarations.TryCompileGlobalContents(
            origin,
            modules,
            compiling,
            planned,
            withFunctions,
            problems,
            out var withContents,
            registry
        );
        if (!ok || problems.HasProblems)
        {
            return null;
        }

        // The initial mode defaults to the default mode of the principal module (XSLT 3.0, 6.6.1); every top-level element shares it.
        var defaultMode = principal.Count > 0 ? XsltModes.DefaultOf(principal[0]) : XsltModes.Default;
        return new Compiled(withContents, planned, compiling, ReadOutputParameters(principal), defaultMode);
    }

    // The lists of element names and the character maps of the serialization-params are added to those of the xsl:output declarations
    // (F&O 3.1, 16.6); any other parameter replaces the declared one.
    private static XdmSequence MergeParameter(XdmMap declared, XdmItem key, XdmSequence value)
    {
        if (
            !key.TryGetString(out var name)
            || name is not ("cdata-section-elements" or "suppress-indentation" or "use-character-maps")
            || !declared.TryGet(in key, out var current)
        )
        {
            return value;
        }

        if (name != "use-character-maps")
        {
            var items = new List<XdmItem>();
            for (var i = 0; i < current.Count; i++)
            {
                items.Add(current[i]);
            }

            for (var i = 0; i < value.Count; i++)
            {
                items.Add(value[i]);
            }

            return XdmSequence.Create(items.ToArray());
        }

        if (!XdmMap.TryRead(in current, out var currentMap) || !XdmMap.TryRead(in value, out var valueMap))
        {
            return value;
        }

        var characters = currentMap!;
        foreach (var entry in valueMap!.Entries())
        {
            characters = characters.Put(entry.Key, entry.Value);
        }

        return characters.ToSequence();
    }

    private sealed class SingleNamespace(string uri) : INamespaceContext
    {
        public bool TryResolvePrefix(ReadOnlySpan<char> name, out string? resolved)
        {
            resolved = name.SequenceEqual("p".AsSpan()) ? uri : null;
            return resolved is not null;
        }
    }

    // The xs:QName items of a whitespace-separated list of QNames on an xsl:output declaration; an unprefixed name is in no namespace.
    private static void AddNames(List<XdmItem> names, XPathNode element, string list)
    {
        foreach (var token in list.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!XsltElementReader.TryParseQName(token, out var prefix, out var local))
            {
                continue;
            }

            var uri = string.Empty;
            if (prefix is not null && !XsltElementReader.TryResolvePrefix(element, prefix, out uri))
            {
                continue;
            }

            var parsed = XsdQName.Parse((uri.Length == 0 ? local : "p:" + local).AsSpan(), new SingleNamespace(uri));
            names.Add(XdmItem.FromQName(new XdmQName(parsed.Value, prefix)));
        }
    }

    // The expanded name Q{uri}local of a QName attribute value, or null when the prefix is unbound.
    private static string? ExpandedName(XPathNode element, string token)
    {
        if (!XsltElementReader.TryParseQName(token.Trim(), out var prefix, out var local))
        {
            return null;
        }

        var uri = string.Empty;
        return prefix is not null && !XsltElementReader.TryResolvePrefix(element, prefix, out uri)
            ? null
            : "Q{" + uri + "}" + local;
    }

    // The map of a character map and the maps it uses (XSLT 3.0, 20.1); the characters of the map itself win, a cycle is not followed.
    private static void CollectCharacters(
        string name,
        Dictionary<string, XPathNode> declared,
        HashSet<string> visited,
        XdmMap[] characters
    )
    {
        if (!visited.Add(name) || !declared.TryGetValue(name, out var element))
        {
            return;
        }

        if (XsltElementReader.TryGetAttribute(element, "use-character-maps", out var used))
        {
            foreach (var token in used.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                if (ExpandedName(element, token) is { } expanded)
                {
                    CollectCharacters(expanded, declared, visited, characters);
                }
            }
        }

        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (
                XsltElementReader.IsXslt(child, "output-character")
                && XsltElementReader.TryGetAttribute(new XPathNode(child), "character", out var character)
                && XsltElementReader.TryGetAttribute(new XPathNode(child), "string", out var replacement)
            )
            {
                characters[0] = Put(characters[0], character, XdmItem.FromString(replacement));
            }
        }
    }

    // The serialization parameters of the unnamed xsl:output declarations of the principal module, as the map that fn:serialize reads.
    private static XdmMap ReadOutputParameters(List<XPathNode> principal)
    {
        var map = Put(XdmMap.Empty, "omit-xml-declaration", XdmItem.FromBoolean(false));
        var cdata = new List<XdmItem>();
        var suppressed = new List<XdmItem>();
        var characterMaps = new Dictionary<string, XPathNode>(StringComparer.Ordinal);
        foreach (var element in principal)
        {
            if (
                XsltElementReader.IsXslt(element.Node, "character-map")
                && XsltElementReader.TryGetAttribute(element, "name", out var mapName)
                && ExpandedName(element, mapName) is { } key
            )
            {
                characterMaps[key] = element;
            }
        }

        var characters = new[] { XdmMap.Empty };
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in principal)
        {
            if (
                !XsltElementReader.IsXslt(element.Node, "output")
                || XsltElementReader.TryGetAttribute(element, "name", out _)
            )
            {
                continue;
            }

            if (XsltElementReader.TryGetAttribute(element, "method", out var method))
            {
                map = Put(map, "method", XdmItem.FromString(method.Trim()));
            }

            if (XsltElementReader.TryGetAttribute(element, "item-separator", out var separator))
            {
                map = Put(map, "item-separator", XdmItem.FromString(separator));
            }

            foreach (var flag in OutputFlags)
            {
                if (XsltElementReader.TryGetAttribute(element, flag, out var value))
                {
                    map = Put(map, flag, XdmItem.FromBoolean(value.Trim() is "yes" or "true" or "1"));
                }
            }

            if (XsltElementReader.TryGetAttribute(element, "cdata-section-elements", out var cdataList))
            {
                AddNames(cdata, element, cdataList);
            }

            if (XsltElementReader.TryGetAttribute(element, "suppress-indentation", out var suppressList))
            {
                AddNames(suppressed, element, suppressList);
            }

            if (XsltElementReader.TryGetAttribute(element, "use-character-maps", out var mapList))
            {
                foreach (var token in mapList.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
                {
                    if (ExpandedName(element, token) is { } expanded)
                    {
                        CollectCharacters(expanded, characterMaps, used, characters);
                    }
                }
            }
        }

        if (cdata.Count > 0)
        {
            map = map.Put(XdmItem.FromString("cdata-section-elements"), XdmSequence.Create(cdata.ToArray()));
        }

        if (suppressed.Count > 0)
        {
            map = map.Put(XdmItem.FromString("suppress-indentation"), XdmSequence.Create(suppressed.ToArray()));
        }

        if (characters[0].Entries().Length > 0)
        {
            map = map.Put(XdmItem.FromString("use-character-maps"), characters[0].ToSequence());
        }

        return map;
    }

    private static XdmMap Put(XdmMap map, string key, XdmItem value) =>
        map.Put(XdmItem.FromString(key), XdmSequence.Create(value));

    private static bool TryLoadPrincipal(
        Request request,
        ModuleLoader loader,
        Problems problems,
        XPathLimits limits,
        out List<XPathNode> principal,
        out string? systemId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        principal = [];
        systemId = null;
        XPathNode root;
        if (request.StylesheetNode is { } node)
        {
            root = node;
            systemId = node.BaseUri()?.OriginalString;
        }
        else
        {
            var reference = new ModuleReference(ModuleKind.XsltInclude, request.StylesheetLocation!, null, default);
            if (!loader.TryLoad(in reference, cancellationToken, out var loaded, out var problem))
            {
                problems.Add(in problem);
                return false;
            }

            root = loaded.Root;
            systemId = loaded.SystemId;
        }

        var element = root.Node.Kind == XmlNodeKind.Element ? root.Node : root.Node.FirstChild;
        while (!element.IsEmpty && element.Kind != XmlNodeKind.Element)
        {
            element = element.NextSibling;
        }

        if (!element.IsEmpty && TryWrapSimplified(new XPathNode(element), limits, out var wrapped))
        {
            element = wrapped;
        }

        if (
            element.IsEmpty
            || !(
                XsltElementReader.IsXslt(element, "stylesheet")
                || XsltElementReader.IsXslt(element, "transform")
                || XsltElementReader.IsXslt(element, "package")
            )
        )
        {
            problems.Add(
                new SchematronProblem(
                    SchematronDiagnosticCodes.ModuleInvalid,
                    "The stylesheet root element is neither xsl:stylesheet, xsl:transform, nor xsl:package.",
                    new DocumentLocation(systemId, 1, 1)
                )
            );
            return false;
        }

        if (
            request.PackageName is not null
            && !(
                XsltElementReader.IsXslt(element, "package")
                && XsltElementReader.TryGetAttribute(new XPathNode(element), "name", out var declared)
                && declared.Trim() == request.PackageName
            )
        )
        {
            problems.Add(
                new SchematronProblem(
                    SchematronDiagnosticCodes.ModuleInvalid,
                    $"The document is not an xsl:package named '{request.PackageName}'.",
                    new DocumentLocation(systemId, 1, 1)
                )
            );
            return false;
        }

        // An xsl:expose of the principal package only describes what a using package would see; nothing uses this package (XSLT 3.0, 3.5.4).
        var isPackage = XsltElementReader.IsXslt(element, "package");
        for (var child = element.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element && !(isPackage && XsltElementReader.IsXslt(child, "expose")))
            {
                principal.Add(new XPathNode(child));
            }
        }

        return true;
    }

    // xsl:strip-space and xsl:preserve-space of the stylesheet apply to the source document (XSLT 3.0, 4.4).
    // ponytail: only a document node is stripped; the tree of a source element is used as it is.
    private static void StripSource(Request request, XsltWhitespaceTable whitespace)
    {
        if (
            whitespace.HasStrip
            && request.SourceNode is { } node
            && node.Node is { Index: 0 } root
            && root.Kind == XmlNodeKind.Document
            && root.Tree is XmlDocumentTree tree
        )
        {
            request.SourceNode = new XPathNode(XsltWhitespaceStripper.Strip(tree, whitespace).Document);
        }
    }

    // A simplified stylesheet, a literal result element with xsl:version, stands for an xsl:stylesheet whose one template matches "/"
    // (XSLT 3.0, 3.9). The element is serialized into that wrapper, which declares the namespaces in scope on the element.
    private static bool TryWrapSimplified(XPathNode element, XPathLimits limits, out XmlNode wrapped)
    {
        wrapped = default;
        if (element.Tree is not { } tree)
        {
            return false;
        }

        var names = tree.Names;
        string? version = null;
        for (var attribute = element.Node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var name = attribute.Name;
            if (
                string.Equals(names.GetString(name.NamespaceUri), XsltNamespace, StringComparison.Ordinal)
                && string.Equals(names.GetString(name.Local), "version", StringComparison.Ordinal)
            )
            {
                version = attribute.StringValue;
            }
        }

        if (
            version is null
            || XsltElementReader.IsXslt(element.Node, "stylesheet")
            || XsltElementReader.IsXslt(element.Node, "transform")
        )
        {
            return false;
        }

        var text = new StringBuilder("<xsl:stylesheet xmlns:xsl=\"" + XsltNamespace + "\" version=\"")
            .Append(System.Security.SecurityElement.Escape(version))
            .Append('"');
        for (var ns = element.Node.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
        {
            var prefix = ns.Name.Local.IsEmpty ? string.Empty : names.GetString(ns.Name.Local);
            if (prefix is not ("xsl" or "xml"))
            {
                _ = text.Append(" xmlns")
                    .Append(prefix.Length == 0 ? "" : ":" + prefix)
                    .Append("=\"")
                    .Append(System.Security.SecurityElement.Escape(ns.StringValue))
                    .Append('"');
            }
        }

        var literal = SerializeFunction.SerializeItems(
            XdmSequence.Create(XdmItem.FromNode(element)),
            SerializationParameters.Default,
            limits
        );
        _ = text.Append("><xsl:template match=\"/\">").Append(literal).Append("</xsl:template></xsl:stylesheet>");
        wrapped = XmlDocumentLoader.Load(text.ToString().AsSpan(), null, element.Node.BaseUri).Document.FirstChild;
        return true;
    }

    private XdmSequence? Run(
        Request request,
        Compiled compiled,
        IResourceResolver resolver,
        XPathEvaluationContext context,
        Problems problems,
        ResultDocuments secondary
    )
    {
        var tables = compiled.Tables;
        StripSource(request, compiled.Tables.Whitespace);
        var plan = compiled.Plan;
        var binding = compiled.Binding;
        var cancellationToken = context.CancellationToken;
        var collector = new ValidationIssueCollector(_limits);
        var events = new IssueMapper(collector, null);
        using var run = binding.BeginRun(new QueryResources(resolver, _limits), cancellationToken);
        // The global context item defaults to the root of the tree of the source node (F&O 3.1, 16.6; QT3 fn-transform-82b).
        var source = (request.IgnoresGlobalContextItem ? null : request.GlobalContextItem)
            ?? (
                request.SourceNode is { Tree: XmlDocumentTree sourceTree }
                    ? new XPathNode(sourceTree.Document)
                    : request.SourceNode
            );
        var focus = source is { } sourceNode ? new QueryFocus(sourceNode, 1, 1) : default;
        var document = source is { } documentNode ? documentNode : default;
        var names = new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames);
        var embedded = new EmbeddedContent(names)
        {
            GlobalContents = tables.GlobalContents,
            CancellationToken = cancellationToken,
        };
        var binder = new SlotBinder(plan, run, focus, problems, embedded);
        foreach (var parameter in request.Parameters)
        {
            // The stylesheet writes the name of a parameter with a prefix, so the expanded name finds the written form.
            if (tables.Globals.TryGet(parameter.Key, out var declaration))
            {
                _ = binder.SetParameterValue(declaration!.Name, parameter.Value);
            }
        }

        if (run is XPathQueryRun xpathRun)
        {
            xpathRun.WorkBudget = context.WorkBudget ?? new EvaluationBudget(EvaluationBudgetUnits).Work;
        }

        XsltRunWiring.Attach(
            tables,
            run,
            binder,
            new PatternMatcher(binding),
            binding,
            assertions: false,
            new EvaluationMessages(collector),
            warn: null,
            cancellationToken
        );
        _ = events;
        _ = document;
        if (run is not IXsltFunctionRun { FunctionCalls: XsltFunctionHost { Templates: { } caller } host })
        {
            problems.Add(
                new SchematronProblem(
                    SchematronDiagnosticCodes.XsltUnsupported,
                    "The run cannot apply templates.",
                    default
                )
            );
            return null;
        }

        if (
            tables.GlobalContextItem is { } contextItem
            && source is { } item
            && !contextItem.TryMatch(in item, out var mismatch)
        )
        {
            problems.Add(
                new SchematronProblem(mismatch.Code, mismatch.Message, mismatch.Location, mismatch.Constraint)
            );
            return null;
        }

        var frame = new XsltFrame(run, cancellationToken) { Focus = focus, ResultDocuments = secondary };
        var items = new ItemSequenceSink(names);
        var entry = new EntryExecutable(request, caller, tables.Templates, host, compiled.DefaultMode);
        var status =
            request.Delivery == DeliveryFormat.Raw
                ? entry.TryExecute(frame, items)
                : ElementConstruction.ConstructDocument(frame, items, default, entry);
        if (status == QueryStatus.Problem)
        {
            problems.Add(frame.TakeProblem());
            return null;
        }

        foreach (var issue in collector.ToResult().Issues)
        {
            problems.Add(new SchematronProblem(issue.Code, issue.Message, issue.Location, issue.Constraint));
        }

        return problems.HasProblems ? null : items.Result;
    }

    // The sequence constructor that stands for the stylesheet: the initial template, or the template rules of the initial mode over the source node.
    private sealed class EntryExecutable : XsltExecutable
    {
        private readonly Request _request;
        private readonly XsltTemplateCaller _caller;
        private readonly XsltTemplateTable _table;
        private readonly XsltFunctionHost _host;
        private readonly string _defaultMode;

        internal EntryExecutable(
            Request request,
            XsltTemplateCaller caller,
            XsltTemplateTable table,
            XsltFunctionHost host,
            string defaultMode
        )
        {
            _defaultMode = defaultMode;
            _request = request;
            _caller = caller;
            _table = table;
            _host = host;
        }

        internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
        {
            var location = default(DocumentLocation);
            if (_request.InitialFunction is { } functionName)
            {
                return CallFunction(functionName, frame, sink);
            }

            var arguments = _request.TemplateArguments();
            if (_request.InitialTemplate is { } name)
            {
                if (!_table.TryGet(in name, out var template))
                {
                    return frame.Fail(
                        new SchematronProblem(
                            SchematronDiagnosticCodes.EvaluationFailed,
                            $"The stylesheet has no named template '{name.LocalName}' (XTDE0040).",
                            location,
                            "XTDE0040"
                        )
                    );
                }

                return _caller.TryCall(template, frame, sink, arguments);
            }

            var selection = _request.InitialMatchSelection;
            using var items = new ItemBuffer(Math.Max(selection?.Count ?? 1, 1));
            if (selection is { } chosen)
            {
                for (var i = 0; i < chosen.Count; i++)
                {
                    items.Item(chosen[i]);
                }
            }
            else
            {
                var node = _request.SourceNode!.Value;
                items.Item(XdmItem.FromNode(in node));
            }

            return _caller.TryApply(
                frame,
                sink,
                items,
                null,
                arguments,
                location,
                _request.HasInitialMode ? _request.InitialMode : _defaultMode
            );
        }

        private QueryStatus CallFunction(XPathQName name, XsltFrame frame, ISequenceSink sink)
        {
            var members = _request.FunctionParams!;
            if (!_host.Table.TryGet(in name, members.Length, out var function))
            {
                return frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.EvaluationFailed,
                        $"The stylesheet has no function '{name.LocalName}' with {members.Length} parameters (XTDE0041).",
                        default,
                        "XTDE0041"
                    )
                );
            }

            if (_host.Caller.TryCall(function, members, out var result) == QueryStatus.Problem)
            {
                return frame.Fail(_host.Caller.GetProblem());
            }

            for (var i = 0; i < result.Count; i++)
            {
                var item = result[i];
                sink.Item(in item);
            }

            return QueryStatus.Ok;
        }
    }

    private sealed class Compiled
    {
        internal Compiled(
            XsltModuleTables tables,
            ScopePlan plan,
            IQueryBinding binding,
            XdmMap outputParameters,
            string defaultMode
        )
        {
            DefaultMode = defaultMode;
            Tables = tables;
            Plan = plan;
            Binding = binding;
            OutputParameters = outputParameters;
        }

        internal XdmMap OutputParameters { get; }

        internal string DefaultMode { get; }

        internal XsltModuleTables Tables { get; }

        internal ScopePlan Plan { get; }

        internal IQueryBinding Binding { get; }
    }

    private sealed class Request
    {
        private Request() { }

        internal string? StylesheetLocation { get; set; }

        internal XPathNode? StylesheetNode { get; private set; }

        internal XPathNode? SourceNode { get; set; }

        internal bool IgnoresGlobalContextItem { get; set; }

        internal XPathNode? GlobalContextItem { get; private set; }

        internal string InitialMode { get; private set; } = XsltModes.Default;

        internal XPathQName? InitialTemplate { get; private set; }

        internal DeliveryFormat Delivery { get; private set; }

        internal string? BaseOutputUri { get; private set; }

        internal bool HasInitialMode { get; private set; }

        internal XdmMap? SerializationParams { get; private set; }

        internal XPathQName? InitialFunction { get; private set; }

        internal XdmSequence? InitialMatchSelection { get; private set; }

        internal XdmSequence[]? FunctionParams { get; private set; }

        internal List<XsltTemplateArgument> TemplateParams { get; } = [];

        internal List<XsltTemplateArgument> TunnelParams { get; } = [];

        internal XsltTemplateArgument[] TemplateArguments() => [.. TemplateParams, .. TunnelParams];

        internal List<KeyValuePair<XPathQName, XdmSequence>> Parameters { get; } = [];

        internal static Request Read(XdmMap map)
        {
            var request = new Request();
            foreach (var entry in map.Entries())
            {
                if (!entry.Key.TryGetString(out var key) || key is null)
                {
                    continue;
                }

                var value = entry.Value;
                switch (key)
                {
                    case "stylesheet-location":
                    case "package-location":
                        request.StylesheetLocation = ReadUriString(key, in value);
                        request._sources++;
                        break;
                    case "stylesheet-node":
                    case "package-node":
                        request.StylesheetNode = ReadNode(key, in value);
                        request._sources++;
                        break;
                    case "package-name":
                        request.PackageName = ReadString(key, in value);
                        request._sources++;
                        break;
                    case "package-version":
                        request.PackageVersion = ReadString(key, in value);
                        break;
                    case "source-node":
                        request.SourceNode = ReadNode(key, in value);
                        break;
                    case "global-context-item":
                        request.GlobalContextItem = ReadNode(key, in value);
                        break;
                    case "initial-mode":
                        request.InitialMode = XsltModes.KeyOf(ReadName(key, in value));
                        request.HasInitialMode = true;
                        break;
                    case "initial-template":
                        request.InitialTemplate = ReadName(key, in value);
                        break;
                    case "delivery-format":
                        request.Delivery = ReadString(key, in value) switch
                        {
                            "document" => DeliveryFormat.Document,
                            "serialized" => DeliveryFormat.Serialized,
                            "raw" => DeliveryFormat.Raw,
                            _ => throw TransformErrors.InvalidOptions(
                                "The delivery format must be 'document', 'serialized', or 'raw'."
                            ),
                        };
                        break;
                    case "base-output-uri":
                        request.BaseOutputUri = ReadUriString(key, in value);
                        break;
                    case "serialization-params":
                        request.SerializationParams = XdmMap.TryRead(in value, out var parameters)
                            ? parameters
                            : throw TransformErrors.InvalidOptions("The option 'serialization-params' must be a map.");
                        break;
                    case "stylesheet-text":
                    case "package-text":
                        request._text = ReadString(key, in value);
                        request._sources++;
                        break;
                    case "stylesheet-base-uri":
                        request._baseUri = ReadBaseUri(ReadUriString(key, in value));
                        break;
                    case "static-params":
                        request.ReadStaticParams(in value);
                        break;
                    case "cache":
                        // The cache is optional (F&O 3.1, 16.6): a processor may keep no stylesheet, so only the value is checked.
                        _ = ReadBoolean(key, in value);
                        break;
                    case "xslt-version":
                        // The version is a decimal (F&O 3.1, 16.6); the runner always processes as XSLT 3.0, so only the type is checked (FOXT0002); a higher version runs with forwards-compatible behavior.
                        if (value.Count != 1 || !(value[0].TryGetDecimal(out _) || value[0].TryGetInteger(out _)))
                        {
                            throw TransformErrors.InvalidOptions("The option 'xslt-version' must be a decimal.");
                        }

                        // An XSLT 2.0 processor ignores global-context-item (F&O 3.1, 16.6; QT3 fn-transform-82e).
                        request.IgnoresGlobalContextItem = value[0].TryGetDecimal(out var version)
                            ? version < XsdDecimal.Parse("3.0").Value
                            // Non-short-circuit: the item is an integer here (checked above), so no unreachable branch is left.
                            : value[0].TryGetInteger(out var whole) & whole < 3;

                        break;
                    case "requested-properties":
                        ReadRequestedProperties(in value);
                        break;
                    case "initial-match-selection":
                        request.InitialMatchSelection = value;
                        break;
                    case "initial-function":
                        request.InitialFunction = ReadName(key, in value);
                        break;
                    case "function-params":
                        request.FunctionParams = ReadArray(key, in value);
                        break;
                    case "template-params":
                        request.ReadTemplateParams(key, in value, tunnel: false);
                        break;
                    case "tunnel-params":
                        request.ReadTemplateParams(key, in value, tunnel: true);
                        break;
                    case "stylesheet-params":
                        request.ReadParameters(in value);
                        break;
                    default:
                        break;
                }
            }

            request.Check();
            return request;
        }

        private string? _text;
        internal string? PackageName { get; private set; }

        internal string? PackageVersion { get; private set; }

        private int _sources;
        private Uri? _baseUri;

        internal Dictionary<string, string> StaticParams { get; } = [];

        private void Check()
        {
            if (_text is not null)
            {
                StylesheetNode = ParseText(_text, _baseUri);
            }

            if (_sources != 1)
            {
                throw TransformErrors.InvalidOptions(
                    "Exactly one of the options 'stylesheet-location', 'stylesheet-node', 'stylesheet-text', "
                        + "'package-name', 'package-location', 'package-node', and 'package-text' is required."
                );
            }

            if (PackageVersion is not null && PackageName is null)
            {
                throw TransformErrors.InvalidOptions("The option 'package-version' needs 'package-name'.");
            }

            if (PackageVersion is not null && !XsltPackageVersionPattern.TryParse(PackageVersion, out _))
            {
                throw TransformErrors.InvalidOptions(
                    $"The option 'package-version' has the unsupported pattern '{PackageVersion}'."
                );
            }

            if (InitialMatchSelection is not null && InitialTemplate is not null)
            {
                throw TransformErrors.InvalidOptions(
                    "The options 'initial-match-selection' and 'initial-template' are mutually exclusive."
                );
            }

            if (InitialMatchSelection is not null && SourceNode is not null)
            {
                throw TransformErrors.InvalidOptions(
                    "The options 'initial-match-selection' and 'source-node' are mutually exclusive."
                );
            }

            if (HasInitialMode && InitialTemplate is not null)
            {
                throw TransformErrors.InvalidOptions(
                    "The options 'initial-mode' and 'initial-template' are mutually exclusive."
                );
            }

            if (InitialFunction is not null)
            {
                if (InitialTemplate is not null || InitialMatchSelection is not null || FunctionParams is null)
                {
                    throw TransformErrors.InvalidOptions(
                        "The option 'initial-function' needs 'function-params' and excludes 'initial-template'."
                    );
                }
            }
            else if (InitialTemplate is null && SourceNode is null && InitialMatchSelection is null)
            {
                throw TransformErrors.InvalidOptions(
                    "One of the options 'source-node', 'initial-template', and 'initial-function' is required."
                );
            }
        }

        private static Uri ReadBaseUri(string text) =>
            Uri.TryCreate(text, UriKind.Absolute, out var uri)
                ? uri
                : throw TransformErrors.InvalidOptions("The option 'stylesheet-base-uri' must be an absolute URI.");

        private static bool ReadBoolean(string key, in XdmSequence value) =>
            value.Count == 1 && value[0].TryGetBoolean(out var flag)
                ? flag
                : throw TransformErrors.InvalidOptions($"The option '{key}' must be a boolean.");

        // F&O 3.1, 16.6: every requested property must equal the system-property() value of this processor, else FOXT0001.
        private static void ReadRequestedProperties(in XdmSequence value)
        {
            if (!XdmMap.TryRead(in value, out var map))
            {
                throw TransformErrors.InvalidOptions("The option 'requested-properties' must be a map.");
            }

            foreach (var entry in map!.Entries())
            {
                var name = ReadName("requested-properties", XdmSequence.Create(entry.Key));
                var wanted = entry.Value;
                var text =
                    wanted.Count == 1 && wanted[0].TryGetString(out var s) && s is not null ? s
                    : wanted.Count == 1 && wanted[0].TryGetBoolean(out var flag) ? (flag ? "true" : "false")
                    : wanted.Count == 1 && wanted[0].TryGetInteger(out var number)
                        ? number.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : null;
                if (!string.Equals(text, SystemPropertyFunction.Value(name), StringComparison.Ordinal))
                {
                    throw TransformErrors.NoProcessor(name.LocalName);
                }
            }
        }

        // ponytail: static parameters are matched by their local name and take a string, boolean, or integer value.
        private void ReadStaticParams(in XdmSequence value)
        {
            if (!XdmMap.TryRead(in value, out var map))
            {
                throw TransformErrors.InvalidOptions("The option 'static-params' must be a map.");
            }

            foreach (var entry in map!.Entries())
            {
                var name = ReadName("static-params", XdmSequence.Create(entry.Key));
                var item = entry.Value;
                // The value also binds the declaration at run time, so a select or a dependent static parameter reads it.
                Parameters.Add(new KeyValuePair<XPathQName, XdmSequence>(name, item));
                StaticParams[name.LocalName] =
                    item.Count == 1 && item[0].TryGetString(out var text) && text is not null ? text
                    : item.Count == 1 && item[0].TryGetBoolean(out var flag) ? (flag ? "true" : "false")
                    : item.Count == 1 && item[0].TryGetInteger(out var number)
                        ? number.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : throw TransformErrors.InvalidOptions(
                        "A value of 'static-params' must be a string, a boolean, or an integer."
                    );
            }
        }

        private static XPathNode ParseText(string text, Uri? baseUri)
        {
            try
            {
                return new XPathNode(XmlDocumentLoader.Load(text.AsSpan(), null, baseUri).Document);
            }
            catch (XmlParseException failure)
            {
                throw TransformErrors.InvalidOptions(
                    $"The option 'stylesheet-text' is not well-formed: {failure.Message}"
                );
            }
        }

        private static XdmSequence[] ReadArray(string key, in XdmSequence value) =>
            XdmArrayMembers.TryRead(in value, out var members)
                ? members
                : throw TransformErrors.InvalidOptions($"The option '{key}' must be an array.");

        private void ReadTemplateParams(string key, in XdmSequence value, bool tunnel)
        {
            if (!XdmMap.TryRead(in value, out var map))
            {
                throw TransformErrors.InvalidOptions($"The option '{key}' must be a map.");
            }

            var target = tunnel ? TunnelParams : TemplateParams;
            foreach (var entry in map!.Entries())
            {
                var name = ReadName(key, XdmSequence.Create(entry.Key));
                target.Add(
                    new XsltTemplateArgument(VariableKey.Of(name.NamespaceName, name.LocalName), tunnel, entry.Value)
                );
            }
        }

        private void ReadParameters(in XdmSequence value)
        {
            if (!XdmMap.TryRead(in value, out var map))
            {
                throw TransformErrors.WrongType("The option 'stylesheet-params' must be a map.");
            }

            foreach (var entry in map!.Entries())
            {
                // The keys are xs:QName (F&O 3.1, 16.6); a string key is an invalid option value.
                if (!entry.Key.TryGetQName(out _))
                {
                    throw TransformErrors.InvalidOptions("The keys of 'stylesheet-params' must be of type xs:QName.");
                }

                var name = ReadName("stylesheet-params", XdmSequence.Create(entry.Key));
                Parameters.Add(new KeyValuePair<XPathQName, XdmSequence>(name, entry.Value));
            }
        }

        private static string ReadString(string key, in XdmSequence value) =>
            value.Count == 1 && value[0].TryGetString(out var text) && text is not null
                ? text
                : throw TransformErrors.InvalidOptions($"The option '{key}' must be a string.");

        // base-output-uri and stylesheet-base-uri are xs:anyURI (F&O 3.1, 16.6); an xs:string is accepted as well.
        private static string ReadUriString(string key, in XdmSequence value) =>
            value.Count == 1 && value[0].TryGetAnyUri(out var uri) && uri is not null ? uri : ReadString(key, in value);

        private static XPathNode ReadNode(string key, in XdmSequence value) =>
            value.Count == 1 && value[0].TryGetNode(out var node)
                ? node
                : throw TransformErrors.InvalidOptions($"The option '{key}' must be one node.");

        private static XPathQName ReadName(string key, in XdmSequence value)
        {
            if (value.Count == 1 && value[0].TryGetQName(out var qname) && qname is not null)
            {
                return new XPathQName(qname.Name.NamespaceName ?? string.Empty, qname.Name.LocalName);
            }

            var text = ReadString(key, in value);
            if (text.StartsWith("Q{", StringComparison.Ordinal))
            {
                var end = text.AsSpan().IndexOf('}');
                if (end > 1 && end < text.Length - 1)
                {
                    return new XPathQName(text.Substring(2, end - 2), text.Substring(end + 1));
                }
            }

            return text.AsSpan().IndexOf(':') >= 0
                ? throw TransformErrors.InvalidOptions(
                    $"The option '{key}' needs a name without a prefix or an EQName."
                )
                : new XPathQName(string.Empty, text);
        }
    }

    private sealed class ResultDocuments : IXsltResultDocuments
    {
        internal List<(string Href, XdmItem Document, XdmMap? Serialization)> Items { get; } = [];

        public void Add(string href, XdmItem document, XdmMap? serialization = null) =>
            Items.Add((href, document, serialization));
    }

    private enum DeliveryFormat
    {
        Document,
        Serialized,
        Raw,
    }

    private sealed class Problems : IProblemSink
    {
        private readonly List<SchematronProblem> _items = [];

        internal bool HasProblems => _items.Count > 0;

        public void Add(in SchematronProblem problem) => _items.Add(problem);

        // A module that cannot be retrieved (XTSE0165) or a required parameter of the initial template left out (XTDE0700) is raised under its own code, every other failure is FOXT0003.
        internal NetEvolve.Schemas.XPath.Errors.XPathException Fail(string headline)
        {
            var message = Describe(headline);
            foreach (var item in _items)
            {
                if (item.ErrorNamespace is null && item.Constraint is "XTSE0165" or "XTDE0700")
                {
                    return TransformErrors.Failed(item.Constraint, message);
                }
            }

            return TransformErrors.Failed(message);
        }

        internal string Describe(string headline)
        {
            var text = new StringBuilder(headline);
            for (var i = 0; i < _items.Count && i < 5; i++)
            {
                _ = text.Append("; ").Append(_items[i].Code).Append(": ").Append(_items[i].Message);
            }

            return text.Append('.').ToString();
        }
    }
}
