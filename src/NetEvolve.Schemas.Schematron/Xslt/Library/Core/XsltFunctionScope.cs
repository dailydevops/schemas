namespace NetEvolve.Schemas.Schematron.Xslt.Library.Core;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Documents;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Grouping;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Merge;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Regex;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The functions in scope for the expressions of one binding: the XPath catalog under the host flags of the binding, the core library
/// of this folder (<c>current</c>, <c>system-property</c>, <c>function-available</c>, <c>element-available</c>, <c>type-available</c>, the two XSLT 3.0 functions <c>snapshot</c> and <c>copy-of</c>, the two grouping functions <c>current-group</c> and <c>current-grouping-key</c>, and the two merge functions <c>current-merge-group</c> and <c>current-merge-key</c> of the <c>xslt3</c> binding), the document functions of
/// <see cref="XsltDocumentFunctions"/> (<c>document</c>, <c>doc</c>, <c>doc-available</c>, <c>unparsed-text</c>,
/// <c>unparsed-text-available</c>, bound to the base URI of the expressions), and the stylesheet functions. An XSLT binding sets the
/// XSLT 2.0 host flag of the XPath package, which makes <c>generate-id</c> visible there; this folder holds no second implementation
/// of it (design #150 ownership table, rule: a host function is added only if the catalog does not define it). An XPath binding sets
/// no flag and adds no function, so none of the XSLT functions is found. Immutable and thread-safe.
/// </summary>
/// <remarks>
/// Limitations: the one-argument form of <c>function-available</c> probes the arities 0 to <see cref="MaxProbedArity"/>, because the
/// static context does not enumerate its functions (#587); a function whose smallest arity is higher is not found. The stylesheet functions are host functions of a binding that is derived per schema (#628), not of this scope.
/// </remarks>
internal sealed class XsltFunctionScope
{
    /// <summary>The highest arity that the one-argument form of <c>function-available</c> probes.</summary>
    internal const int MaxProbedArity = 255;

    private readonly XsltFunctionTable? _user;

    /// <summary>Initializes a new instance of the <see cref="XsltFunctionScope"/> class.</summary>
    /// <param name="binding">The binding; one that allows XSLT instructions gets the core library and the XSLT 2.0 host flag.</param>
    /// <param name="statics">The static context of the expressions: version, namespaces, and the layers below the core library.</param>
    /// <param name="userFunctions">The stylesheet functions, or <see langword="null"/> for none.</param>
    /// <param name="instructions">The instruction registry that <c>element-available</c> asks, or <see langword="null"/> for the default registry; read at the first call, so the registry is not built early.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="binding"/> or <paramref name="statics"/> is <see langword="null"/>.</exception>
    internal XsltFunctionScope(
        IQueryBinding binding,
        XPathStaticContext statics,
        XsltFunctionTable? userFunctions = null,
        Func<IXsltInstructionRegistry>? instructions = null
    )
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(statics);

        _user = userFunctions;
        if (!binding.AllowsXsltInstructions)
        {
            ActiveHost = XPathHostRequirements.None;
            CoreFunctions = [];
            StaticContext = statics;
            return;
        }

        // The slot the run of an XSLT binding provides, and the flag that opens the functions XSLT 2.0 adds to XPath 2.0.
        ActiveHost = XPathHostRequirements.Xslt20Host | XPathHostRequirements.CurrentItem;
        CoreFunctions =
        [
            new CurrentFunction(),
            new SystemPropertyFunction(statics),
            new FunctionAvailableFunction(this),
            new ElementAvailableFunction(statics, instructions ?? (() => XsltRegistryCatalog.Shared.Default)),
            new TypeAvailableFunction(statics),
            .. XsltGroupingFunctions.Create(binding),
            .. XsltMergeFunctions.Create(binding),
            new RegexGroupFunction(),
        ];
        if (QueryBindingNames.IsXslt3OrLater(binding.Name))
        {
            // The XSLT 3.0 host flag: format-number follows the 3.1 picture rules and reads the exponent separator of a decimal format.
            ActiveHost |= XPathHostRequirements.Xslt30Host;
            // The two streaming functions of XSLT 3.0 exist for this binding only (SCH-21).
            CoreFunctions =
            [
                .. CoreFunctions,
                new SnapshotFunction("snapshot", true),
                new SnapshotFunction("copy-of", false),
            ];
        }

        // The document functions are a layer of their own: a relative reference resolves against the base URI of the expressions (#312).
        StaticContext = statics
            .ToBuilder()
            .WithLibrary(new XPathFunctionLibrary("xslt-core", CoreFunctions))
            .WithLibrary(
                new XPathFunctionLibrary(
                    "xslt-documents",
                    XsltDocumentFunctions.Create(statics.StaticBase, QueryBindingNames.IsXslt4(binding.Name))
                )
            )
            .Build();
    }

    /// <summary>Gets the static context with the core library as its top layer.</summary>
    internal XPathStaticContext StaticContext { get; }

    /// <summary>Gets the host slots and flags that the host of this binding provides.</summary>
    internal XPathHostRequirements ActiveHost { get; }

    /// <summary>Gets the functions that this folder adds to the catalog of the XPath package.</summary>
    internal XPathHostFunction[] CoreFunctions { get; }

    /// <summary>Gets the expanded name of a function of the default function namespace.</summary>
    /// <param name="localName">The local name.</param>
    /// <returns>The name.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="localName"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.ArgumentException"><paramref name="localName"/> is empty.</exception>
    internal static XPathQName Name(string localName)
    {
        ArgumentNullException.ThrowIfNullOrEmpty(localName);

        return new(XPathStaticContext.Default.DefaultFunctionNamespace, localName);
    }

    /// <summary>Finds a function of the XPath catalog or of the core library.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <param name="function">The function when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when a function matches the name and arity under the host flags.</returns>
    internal bool TryResolve(XPathQName name, int arity, out XPathHostFunction? function)
    {
        function = null;
        if (
            arity < 0
            || !FunctionCatalog.Default.Registry.TryResolve(StaticContext, name, arity, ActiveHost, out var found)
        )
        {
            return false;
        }

        function = found;
        return true;
    }

    /// <summary>Asks whether a function of a name and arity is in scope, stylesheet functions included.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <returns><see langword="true"/> when the function is in scope.</returns>
    internal bool IsAvailable(XPathQName name, int arity) =>
        TryResolve(name, arity, out _) || (arity >= 0 && _user is not null && _user.TryGet(in name, arity, out _));

    /// <summary>Asks whether a function of a name and some arity is in scope.</summary>
    /// <param name="name">The expanded name.</param>
    /// <returns><see langword="true"/> when the function is in scope with an arity up to <see cref="MaxProbedArity"/>.</returns>
    internal bool IsAvailable(XPathQName name)
    {
        for (var arity = 0; arity <= MaxProbedArity; arity++)
        {
            if (IsAvailable(name, arity))
            {
                return true;
            }
        }

        return false;
    }
}
