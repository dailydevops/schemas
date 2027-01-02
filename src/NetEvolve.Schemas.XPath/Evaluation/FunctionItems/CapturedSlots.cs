namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The host slots that a function item reads, as they were when the item was created. The variables of a library module that <c>fn:load-xquery-module</c> loaded
/// live in a resolver of their own, so an item that leaves the module (a named reference, an inline function, a variable that holds one) must run with that resolver,
/// not with whichever one is in force where it is called. Only an evaluation that has a module provider
/// captures anything, and code of an untrusted module, whose items stay untrusted wherever they are called; every other item runs as it always did.
/// </summary>
internal readonly struct CapturedSlots
{
    private readonly IHostSlotResolver? _resolver;
    private readonly bool _sandboxed;
    private readonly bool _captured;

    private CapturedSlots(IHostSlotResolver? resolver, bool sandboxed)
    {
        _resolver = resolver;
        _sandboxed = sandboxed;
        _captured = true;
    }

    /// <summary>Tells whether an item that the context creates now has to keep anything.</summary>
    /// <param name="context">The evaluation context that creates the item.</param>
    /// <returns><see langword="true"/> when <see cref="Of"/> captures.</returns>
    public static bool IsNeeded(XPathEvaluationContext context) =>
        context.ModuleProvider is not null || context.Sandboxed;

    /// <summary>Captures the slots that the context resolves now, and whether the code that creates the item is untrusted.</summary>
    /// <param name="context">The evaluation context that creates the item.</param>
    /// <returns>The captured slots, or nothing when nothing is needed.</returns>
    public static CapturedSlots Of(XPathEvaluationContext context) =>
        IsNeeded(context) ? new CapturedSlots(context.Variables.SlotResolver, context.Sandboxed) : default;

    /// <summary>
    /// Creates a lazy sequence whose source reads the context. The read can come after the code that created it returned, so the items of an untrusted module
    /// are computed with what is captured now.
    /// </summary>
    /// <param name="source">The source, not yet enumerated.</param>
    /// <param name="context">The evaluation context that the source reads.</param>
    /// <returns>The sequence.</returns>
    public static XdmSequence Lazy(IEnumerable<XdmItem> source, XPathEvaluationContext context) =>
        XdmSequence.FromLazy(context.Sandboxed ? Within(source, context, Of(context)) : source);

    private static IEnumerable<XdmItem> Within(
        IEnumerable<XdmItem> source,
        XPathEvaluationContext context,
        CapturedSlots slots
    )
    {
        using var items = source.GetEnumerator();
        while (true)
        {
            XdmItem item;
            using (slots.Enter(context))
            {
                if (!items.MoveNext())
                {
                    yield break;
                }

                item = items.Current;
            }

            yield return item;
        }
    }

    /// <summary>Makes the captured slots current for the span of a call.</summary>
    /// <param name="context">The evaluation context of the call.</param>
    /// <returns>The scope; dispose it when the call ends.</returns>
    public Scope Enter(XPathEvaluationContext context)
    {
        if (
            !_captured
            || (ReferenceEquals(context.Variables.SlotResolver, _resolver) && context.Sandboxed == _sandboxed)
        )
        {
            return default;
        }

        var scope = new Scope(context);
        context.Variables.SlotResolver = _resolver;
        context.Sandboxed = _sandboxed;
        return scope;
    }

    /// <summary>The span of a call in which the captured slots are current; it gives the state of the caller back.</summary>
    internal readonly struct Scope : IDisposable
    {
        private readonly XPathEvaluationContext? _context;
        private readonly IHostSlotResolver? _previous;
        private readonly bool _sandboxed;

        internal Scope(XPathEvaluationContext context)
        {
            _context = context;
            _previous = context.Variables.SlotResolver;
            _sandboxed = context.Sandboxed;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_context is { } context)
            {
                context.Variables.SlotResolver = _previous;
                context.Sandboxed = _sandboxed;
            }
        }
    }
}
