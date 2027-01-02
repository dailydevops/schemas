namespace NetEvolve.Schemas.XQuery.Modules;

using System;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Prolog.ContextItem;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Variables;

/// <summary>
/// The XQuery processor behind <c>fn:load-xquery-module</c> (Functions and Operators 3.1, 16.3.1): the provider that the XQuery package sets on the evaluation
/// context. One loader serves one evaluation and every load that the modules it loaded make in turn, so the limits of the module graph add up across them: the
/// nesting of loads is bounded by <see cref="XQueryModuleOptions.MaxImportDepth"/>, the library modules compiled by <see cref="XQueryModuleOptions.MaxModuleCount"/>.
/// The text of a module comes from the resolver of the static context and nowhere else; the engine reads no file and no network resource.
/// </summary>
/// <remarks>
/// A module is compiled once per evaluation, whatever the number of loads of it. Every load runs the global variables of the module in a context of its own, so two
/// loads of one module with different external values stay apart. The variables are computed when the module is loaded, all of them, so a dynamic error of an
/// initializer is the error of the load.
/// </remarks>
internal sealed class XQueryModuleLoader : IXQueryModuleProvider
{
    // The highest level of the language that the processor supports (the XQuery 3.1 level is the one that has the function).
    private static readonly XsdDecimal SupportedVersion = new(31, 1);

    private readonly DynamicModuleSettings _settings;
    private readonly Dictionary<string, LoadedModuleGraph> _graphs = new(StringComparer.Ordinal);
    private int _nextSlot;
    private int _moduleCount;
    private int _depth;
    private readonly UntrustedModuleProvider _untrusted;

    /// <summary>Initializes a new instance of the <see cref="XQueryModuleLoader"/> class.</summary>
    /// <param name="settings">What the compiled program keeps for the function.</param>
    /// <param name="firstFreeSlot">The number of variable slots that the program of the evaluation holds, which the modules it loads start after.</param>
    public XQueryModuleLoader(DynamicModuleSettings settings, int firstFreeSlot)
    {
        _settings = settings;
        _nextSlot = firstFreeSlot;
        _untrusted = new UntrustedModuleProvider(this);
    }

    /// <inheritdoc/>
    public XdmMap Load(XPathEvaluationContext context, in XQueryModuleLoad request)
    {
        if (request.MinimumVersion is { } version && version > SupportedVersion)
        {
            throw Failure(
                DynamicErrorCodes.NoProcessor,
                $"No XQuery processor supporting version {version} is available."
            );
        }

        // Code of an untrusted module names the text of what it loads: the module resolver of the host is not one of its capabilities.
        if (context.Sandboxed && (request.Trusted || request.Content is null))
        {
            throw Failure(
                DynamicErrorCodes.NotTrusted,
                "A module that is not trusted may only load an untrusted module from the 'content' option."
            );
        }

        context.CancellationToken.ThrowIfCancellationRequested();
        if (_depth >= _settings.Options.MaxImportDepth)
        {
            throw Engine(
                ModuleErrorCodes.ImportDepthExceeded,
                $"The loads of modules are nested deeper than the limit of {_settings.Options.MaxImportDepth} (MaxImportDepth)."
            );
        }

        var graph = Graph(context, in request);
        _depth++;
        try
        {
            return Instantiate(context, graph, in request);
        }
        finally
        {
            _depth--;
        }
    }

    private LoadedModuleGraph Graph(XPathEvaluationContext context, in XQueryModuleLoad request)
    {
        var key = Key(in request);
        if (_graphs.TryGetValue(key, out var known))
        {
            return known;
        }

        var options = new XQueryModuleOptions(
            _settings.Options.MaxImportDepth,
            Math.Max(0, _settings.Options.MaxModuleCount - _moduleCount)
        );
        var host = new TextModuleResolver(_settings.Resolver, context.CancellationToken);
        LinkedModules linked;
        try
        {
            linked = ModuleLinker.LinkDynamic(
                request.ModuleUri,
                request.Content is null ? request.LocationHints : Array.Empty<string>(),
                request.Trusted ? _settings.Host : _settings.UntrustedHost,
                _settings.Registry,
                request.Content is { } content ? new ContentModuleResolver(content, host) : host,
                options,
                _depth,
                _nextSlot,
                request.Trusted
            );
        }
        catch (XPathException exception) when (IsStaticError(exception.Diagnostic))
        {
            // The graph has only been compiled so far, so every error that is not an engine limit or an error of the function is a static error of a module.
            throw Failure(
                DynamicErrorCodes.StaticError,
                $"A module of the namespace '{request.ModuleUri}' has a static error: {exception.Diagnostic.Code}, {exception.Diagnostic.Message}"
            );
        }

        var graph = new LoadedModuleGraph(linked, _nextSlot);
        _nextSlot += linked.Globals.Variables.Count;
        _moduleCount += linked.LibraryCount;
        _graphs.Add(key, graph);
        return graph;
    }

    private XdmMap Instantiate(XPathEvaluationContext context, LoadedModuleGraph graph, in XQueryModuleLoad request)
    {
        var linked = graph.Linked;
        var child = ChildContext(context, request.Trusted);
        BindExternals(child, linked.Globals, in request);
        if (request.ContextItem is { } item)
        {
            child.SetContextItem(in item);
        }

        var run = new GlobalVariableRun(linked.Globals, child, graph.SlotStart);
        using var scope = run.Enter(DynamicErrorCodes.ValueMismatch);
        // A context item declaration is carried as a variable but is none: the run computes it when it is entered.
        foreach (var variable in linked.Globals.Variables)
        {
            if (variable.Declaration is not ContextItemDeclaration)
            {
                _ = run.TryResolve(variable.Slot, out _);
            }
        }

        var variables = XdmMap.Empty;
        var functions = XdmMap.Empty;
        foreach (var root in linked.Roots)
        {
            foreach (var variable in root.Variables)
            {
                if (variable.Declaration is ContextItemDeclaration || variable.IsPrivate)
                {
                    continue;
                }

                _ = run.TryResolve(variable.Slot, out var value);
                variables = variables.Put(NameKey(variable.Name), value);
            }

            if (root.Functions is null)
            {
                continue;
            }

            foreach (var function in root.Functions.Functions)
            {
                if (function.Declaration.IsExternal || function.IsPrivate)
                {
                    continue;
                }

                var key = NameKey(function.Name);
                var arities =
                    functions.TryGet(key, out var known) && XdmMap.TryRead(in known, out var existing)
                        ? existing!
                        : XdmMap.Empty;
                var callable = XdmItem.FromFunction(
                    new LoadedModuleFunction(request.Trusted ? this : _untrusted, run, function, request.Trusted)
                );
                functions = functions.Put(
                    key,
                    arities.Put(XdmItem.FromInteger(function.MinArity), XdmSequence.Create(callable)).ToSequence()
                );
            }
        }

        return XdmMap
            .Empty.Put(XdmItem.FromString("variables"), variables.ToSequence())
            .Put(XdmItem.FromString("functions"), functions.ToSequence());
    }

    // The supplied value of an external variable must conform to its declared type without conversion (FOQM0005); a value for a name that is no external
    // variable of the loaded modules is ignored.
    private static void BindExternals(
        XPathEvaluationContext child,
        GlobalVariables globals,
        in XQueryModuleLoad request
    )
    {
        if (request.Variables.Count == 0)
        {
            return;
        }

        foreach (var variable in globals.Variables)
        {
            if (!variable.Declaration.IsExternal || !request.Variables.TryGet(NameKey(variable.Name), out var value))
            {
                continue;
            }

            if (variable.Type is { } type && !type.Matches(value, child.Annotations))
            {
                throw Failure(
                    DynamicErrorCodes.ValueMismatch,
                    $"The value of the external variable '{variable.Name.LocalName}' does not match its declared type."
                );
            }

            child.Variables.Set(variable.Name, value);
        }
    }

    // The globals of a module are computed in a context of their own, which has the limits, the budget, the token, and the resources of the call, and the depth
    // of the calls that it runs in; it has none of the variables and none of the focus of the caller.
    private XPathEvaluationContext ChildContext(XPathEvaluationContext parent, bool trusted)
    {
        var now = parent.CurrentDateTime;
        var child = new XPathEvaluationContext
        {
            ResourceResolver = trusted ? parent.ResourceResolver : null,
            AllowExternalEntities = trusted && parent.AllowExternalEntities,
            MaxExternalResources = parent.MaxExternalResources,
            DefaultCollection = parent.DefaultCollection,
            DefaultLanguage = parent.DefaultLanguage,
            WorkBudget = parent.WorkBudget,
            CancellationToken = parent.CancellationToken,
            TypedDocument = parent.TypedDocument,
            Limits = parent.Limits,
            Annotations = parent.UnvalidatedAnnotations,
            ImplicitTimezoneMinutes = parent.ImplicitTimezoneMinutes,
            Clock = () => now,
            CallDepth = parent.CallDepth,
            FrameDepth = parent.FrameDepth,
            ModuleProvider = trusted ? this : _untrusted,
            SchemaImportRejected = parent.SchemaImportRejected,
        };

        // The modules and the caller read from one pool, so a resource counts once against the limit of the evaluation and a document is one node everywhere.
        child.Host.Documents = DocumentPool.For(parent);
        foreach (var collection in parent.AvailableCollections)
        {
            child.AvailableCollections[collection.Key] = collection.Value;
        }

        // Last, so that the slots and collections above are those of the evaluation, which function items of the caller still see.
        child.SandboxedCall = !trusted;
        child.Sandboxed = !trusted;
        return child;
    }

    private static string Key(in XQueryModuleLoad request)
    {
        var key = new StringBuilder(request.ModuleUri);
        foreach (var hint in request.LocationHints)
        {
            _ = key.Append('\u0000').Append(hint);
        }

        // The text of a module and the trust level are part of what was compiled, so a load with another text or another trust is another graph.
        _ = key.Append('\u0001').Append(request.Trusted ? 'T' : 'U');
        if (request.Content is { } content)
        {
            _ = key.Append('\u0001').Append(content);
        }

        return key.ToString();
    }

    private static XdmItem NameKey(XPathQName name) =>
        XdmItem.FromQName(
            new XdmQName(new XsdQName(name.NamespaceName.Length == 0 ? null : name.NamespaceName, name.LocalName), null)
        );

    private static bool IsStaticError(XPathDiagnostic diagnostic) =>
        diagnostic.Kind != XPathErrorKind.Engine
        && !diagnostic.Code.ToString().StartsWith("FOQM", StringComparison.Ordinal)
        && !string.Equals(diagnostic.Code, "FODC0016", StringComparison.Ordinal);

    private static XPathException Failure(XPathErrorCode code, string message) =>
        new(new XPathDiagnostic(code, XPathErrorKind.Function, message, -1, 0));

    private static XPathException Engine(XPathErrorCode code, string message) =>
        new(new XPathDiagnostic(code, XPathErrorKind.Engine, message, -1, 0));
}
