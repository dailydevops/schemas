namespace NetEvolve.Schemas.XPath.Compilation;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// The state of one lowering pass: the static context, the lowerings, and the variables in scope. Name resolution and
/// the static errors XPST0008, XPST0017, and XPST0081 live here, so a lowering reports them with the node location.
/// Not thread-safe; one instance per compilation.
/// </summary>
/// <remarks>
/// Limitation: function lookup covers host functions of the static context; the built-in library and the conversion
/// rules arrive with XP-53. Static typing is a separate, optional pass (see StaticTypeInferrer). The lowering recurses once per syntax level, so it counts
/// the levels and stops at <see cref="XPathLimits.MaxRecursionDepth"/>; the parser does not bound the depth of a left-deep chain
/// such as <c>1+1+1</c>.
/// </remarks>
internal sealed class LoweringContext
{
    // Engine error for a syntax node kind without a lowering; the engine range is XP0xxx.
    internal static readonly XPathErrorCode NoLowering = new(XPathLimitErrors.EngineNamespace, "XP0002");

    private LoweringRegistry _registry;
    private XPathLimits _limits;

    // Created on the first variable or inline function: most expressions have neither.
    private List<XPathQName>? _scope;

    // The innermost index of each name in _scope, and per entry the index it shadows (-1 for none): the lookups are hashed, not linear.
    private Dictionary<XPathQName, int>? _innermost;
    private List<int>? _shadowed;
    private XPathOptimizations _optimizations;
    private List<CaptureFrame>? _captures;
    private int _depth;
    private int _peak;

    // The context of the last compilation of this thread that needed no variable scope, kept for the next one: a compilation takes it out of
    // the slot and puts it back when it ends, so a compilation inside a compilation, or on another thread, gets an instance of its own.
    [ThreadStatic]
    private static LoweringContext? s_spare;

    internal LoweringContext(
        XPathStaticContext staticContext,
        LoweringRegistry registry,
        XPathLimits? limits = null,
        XPathOptimizations optimizations = XPathOptimizations.None
    )
    {
        _optimizations = optimizations;
        StaticContext = staticContext;
        _registry = registry;
        _limits = limits ?? XPathLimits.Default;
    }

    /// <summary>Takes the context of this thread that an earlier compilation returned, or creates one.</summary>
    /// <param name="staticContext">The static context.</param>
    /// <param name="registry">The lowerings.</param>
    /// <param name="limits">The limits the lowering recurses under; <see langword="null"/> for <see cref="XPathLimits.Default"/>.</param>
    /// <param name="optimizations">The rewrites applied to each lowered node.</param>
    /// <returns>A context in the state of a new one; give it to <see cref="Return"/> when the compilation ends, whether it succeeded or not.</returns>
    internal static LoweringContext Rent(
        XPathStaticContext staticContext,
        LoweringRegistry registry,
        XPathLimits? limits,
        XPathOptimizations optimizations
    )
    {
        var spare = s_spare;
        if (spare is null)
        {
            return new LoweringContext(staticContext, registry, limits, optimizations);
        }

        s_spare = null;
        spare._optimizations = optimizations;
        spare.StaticContext = staticContext;
        spare._registry = registry;
        spare._limits = limits ?? XPathLimits.Default;
        return spare;
    }

    /// <summary>Ends a compilation: the context is kept for the next one when no variable scope was needed.</summary>
    /// <param name="context">The context that <see cref="Rent"/> returned.</param>
    /// <remarks>
    /// A lowering does not restore its state when it fails, so a context that has seen a variable scope or a capture is dropped, and the one that
    /// is kept holds no reference to the static context of the compilation, which is theirs to free.
    /// </remarks>
    internal static void Return(LoweringContext context)
    {
        if (
            context._scope is not null
            || context._innermost is not null
            || context._shadowed is not null
            || context._captures is not null
        )
        {
            return;
        }

        context.References = null;
        context._depth = 0;
        context._peak = 0;
        context.MaxDepth = 0;
        context.StaticContext = null!;
        context._registry = null!;
        context._limits = null!;
        s_spare = context;
    }

    /// <summary>
    /// Gets or sets the collector of what the lowered tree reads: the slot of every host variable and every called function; <see langword="null"/>
    /// when the host does not ask.
    /// </summary>
    internal ICollection<object>? References { get; set; }

    /// <summary>Gets the deepest level the lowering reached, the root being one.</summary>
    public int MaxDepth { get; private set; }

    /// <summary>Gets a value indicating whether a positional predicate at the front of a step becomes a cutoff while the step is lowered.</summary>
    internal bool CutsPositions => (_optimizations & XPathOptimizations.PositionalCutoff) != 0;

    /// <summary>Gets the recursion depth limit of this compilation.</summary>
    internal int MaxRecursionDepth => _limits.MaxRecursionDepth;

    /// <summary>Gets the static context.</summary>
    public XPathStaticContext StaticContext { get; private set; }

    /// <summary>Replaces the static context for the lowering of a nested scope, such as the content of a direct element constructor with namespace declarations.</summary>
    /// <param name="staticContext">The static context of the scope.</param>
    /// <returns>The static context to restore when the scope ends.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="staticContext"/> is <see langword="null"/>.</exception>
    internal XPathStaticContext EnterStaticContext(XPathStaticContext staticContext)
    {
        ArgumentNullException.ThrowIfNull(staticContext);

        var previous = StaticContext;
        StaticContext = staticContext;
        return previous;
    }

    /// <summary>Lowers a node through the lowering registered for its kind.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The executable node.</returns>
    /// <exception cref="XPathException">No lowering is registered for the node kind, a static error is found, or the nesting is deeper than the recursion depth limit.</exception>
    public ExecutableNode Lower(SyntaxNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        // A failure ends the compilation, so the level is not restored on the way out.
        _limits.ThrowIfTooDeep(++_depth, node.Location);
        if (_depth > MaxDepth)
        {
            MaxDepth = _depth;
        }

        if (_depth > _peak)
        {
            _peak = _depth;
        }

        if (!_registry.TryGet(node.GetType(), out var lowering))
        {
            throw new XPathException(
                new XPathDiagnostic(
                    NoLowering,
                    XPathErrorKind.Engine,
                    $"No lowering is registered for the syntax node kind '{node.GetType().Name}'.",
                    node.Location.Offset,
                    node.Location.Length
                )
            );
        }

        var lowered = ExpressionOptimizer.Rewrite(lowering!(node, this), _optimizations, StaticContext.Version);
        _depth--;
        return lowered;
    }

    /// <summary>Lowers a node and measures the depth of the tree below it.</summary>
    /// <param name="node">The node.</param>
    /// <param name="height">The levels of the lowered tree, the node itself being one.</param>
    /// <returns>The executable node.</returns>
    /// <exception cref="XPathException">As <see cref="Lower(SyntaxNode)"/>.</exception>
    public ExecutableNode LowerMeasured(SyntaxNode node, out int height)
    {
        var outer = _peak;
        var start = _depth;
        _peak = start;
        var lowered = Lower(node);
        height = _peak - start;
        _peak = Math.Max(outer, _peak);
        return lowered;
    }

    /// <summary>Resolves a variable name to an expanded name; it must be declared in the static context or in scope.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The expanded name.</returns>
    /// <exception cref="XPathException">The prefix is undeclared (XPST0081) or the variable is not defined (XPST0008).</exception>
    public XPathQName ResolveVariable(QualifiedName name) => ResolveVariable(name, out _);

    /// <summary>Resolves a variable name to an expanded name and, when the variable is a host variable, its slot.</summary>
    /// <param name="name">The name.</param>
    /// <param name="hostSlot">The slot of the host variable the name stands for at this position, or -1 when a range variable in scope or a variable without a slot does.</param>
    /// <returns>The expanded name.</returns>
    /// <exception cref="XPathException">The prefix is undeclared (XPST0081) or the variable is not defined (XPST0008).</exception>
    public XPathQName ResolveVariable(QualifiedName name, out int hostSlot)
    {
        ArgumentNullException.ThrowIfNull(name);

        var qname = Expand(name, string.Empty);
        hostSlot = -1;
        if (_innermost is not null && _innermost.ContainsKey(qname))
        {
            NoteReference(qname, hostSlot);
            return qname;
        }

        if (StaticContext.TryGetVariableType(qname, out _))
        {
            if (!StaticContext.TryGetHostSlot(qname, out hostSlot))
            {
                // A variable without a slot (a parameter of a declared function, for one) is recorded by its name.
                hostSlot = -1;
                References?.Add(qname);
            }
            else
            {
                References?.Add(hostSlot);
            }

            NoteReference(qname, hostSlot);
            return qname;
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPST0008, name.Location.Offset, name.Location.Length);
    }

    /// <summary>Resolves a function name and arity against the host functions of the static context.</summary>
    /// <param name="name">The function name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <param name="location">The location reported for XPST0017, usually the whole call.</param>
    /// <returns>The function.</returns>
    /// <exception cref="XPathException">The prefix is undeclared (XPST0081) or no function matches (XPST0017).</exception>
    public XPathHostFunction ResolveFunction(QualifiedName name, int arity, SourceSpan location)
    {
        ArgumentNullException.ThrowIfNull(name);

        var qname = Expand(
            name,
            name.Prefix is null && name.NamespaceUri is null
                ? StaticContext.UnprefixedFunctionNamespace(name.LocalName, arity)
                : StaticContext.DefaultFunctionNamespace
        );
        if (StaticContext.TryResolveFunction(qname, arity, out var function))
        {
            return function!;
        }

        throw XPathErrors.UnknownFunction(name, arity, location);
    }

    /// <summary>Declares a variable for the lifetime of the returned scope, as a binding of a for, some, or every expression does.</summary>
    /// <param name="name">The variable name.</param>
    /// <returns>The scope; dispose it to end the declaration.</returns>
    /// <exception cref="XPathException">The prefix is undeclared (XPST0081).</exception>
    public VariableScope DeclareVariable(QualifiedName name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var qname = Expand(name, string.Empty);
        var scope = _scope ??= [];
        var innermost = _innermost ??= [];
        _ = innermost.TryGetValue(qname, out var previous);
        (_shadowed ??= []).Add(innermost.ContainsKey(qname) ? previous : -1);
        innermost[qname] = scope.Count;
        scope.Add(qname);
        return new VariableScope(this);
    }

    /// <summary>Starts to collect the variables that the lowering of an inline function body references and the function does not declare.</summary>
    /// <returns>The frame; dispose it when the body is lowered. A variable is free when it is declared outside the frame, which is every variable of the static context and every variable in scope at the function.</returns>
    public CaptureFrame BeginCapture()
    {
        var frame = new CaptureFrame(this, _scope?.Count ?? 0);
        (_captures ??= []).Add(frame);
        return frame;
    }

    /// <summary>Gets a value indicating whether an inline function body is being lowered.</summary>
    public bool InCapture => _captures is { Count: > 0 };

    private void NoteReference(XPathQName name, int hostSlot)
    {
        if (_captures is not { Count: > 0 })
        {
            return;
        }

        var declared = _innermost is not null && _innermost.TryGetValue(name, out var index) ? index : -1;
        for (var i = 0; i < _captures.Count; i++)
        {
            if (declared < _captures[i].ScopeBase)
            {
                _captures[i].FreeNames[name] = hostSlot;
            }
        }
    }

    /// <summary>Expands a variable name as it is written in a token sequence: a name without a prefix, or with a prefix that the static context declares.</summary>
    /// <param name="written">The text of the name token.</param>
    /// <param name="name">The expanded name.</param>
    /// <returns><see langword="false"/> for a name in the form <c>Q{uri}local</c>, which no token sequence reads, and for an undeclared prefix.</returns>
    internal bool TryExpandWrittenVariable(string written, out XPathQName name)
    {
        name = default;
        if (written.AsSpan().IndexOf('{') >= 0)
        {
            return false;
        }

        var colon = written.AsSpan().IndexOf(':');
        if (colon < 0)
        {
            name = new XPathQName(string.Empty, written);
            return true;
        }

        if (!StaticContext.TryResolveNamespace(written.Substring(0, colon), out var namespaceUri))
        {
            return false;
        }

        name = new XPathQName(namespaceUri!, written.Substring(colon + 1));
        return true;
    }

    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";

    private XPathQName Expand(QualifiedName name, string unprefixedNamespace)
    {
        if (name.NamespaceUri is not null)
        {
            if (string.Equals(name.NamespaceUri, XmlnsNamespace, StringComparison.Ordinal))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XQST0070, name.Location.Offset, name.Location.Length);
            }

            return new XPathQName(name.NamespaceUri, name.LocalName);
        }

        if (name.Prefix is null)
        {
            return new XPathQName(unprefixedNamespace, name.LocalName);
        }

        if (!StaticContext.TryResolveNamespace(name.Prefix, out var namespaceUri))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
        }

        return new XPathQName(namespaceUri!, name.LocalName);
    }

    private void EndScope()
    {
        var last = _scope!.Count - 1;
        var restored = _shadowed![last];
        if (restored < 0)
        {
            _ = _innermost!.Remove(_scope[last]);
        }
        else
        {
            _innermost![_scope[last]] = restored;
        }

        _shadowed.RemoveAt(last);
        _scope.RemoveAt(last);
    }

    /// <summary>The free variables of one inline function body, collected while it is lowered.</summary>
    internal sealed class CaptureFrame : IDisposable
    {
        private readonly LoweringContext _owner;

        internal CaptureFrame(LoweringContext owner, int scopeBase)
        {
            _owner = owner;
            ScopeBase = scopeBase;
        }

        internal int ScopeBase { get; }

        /// <summary>Gets the free variables with the host slot each one reads, -1 for a variable without one.</summary>
        public Dictionary<XPathQName, int> FreeNames { get; } = [];

        /// <summary>Ends the collection.</summary>
        public void Dispose() => _owner._captures!.Remove(this);
    }

    /// <summary>The scope of a declared variable.</summary>
    internal readonly struct VariableScope : IDisposable
    {
        private readonly LoweringContext _owner;

        internal VariableScope(LoweringContext owner) => _owner = owner;

        /// <summary>Ends the declaration.</summary>
        public void Dispose() => _owner.EndScope();
    }
}
