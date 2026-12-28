namespace NetEvolve.Schemas.XPath.Evaluation.FunctionItems;

using System;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// The host slots that a function item reads, as they were when the item was created. The variables of a library module that <c>fn:load-xquery-module</c> loaded
/// live in a resolver of their own, so an item that leaves the module (a named reference, an inline function, a variable that holds one) must run with that resolver,
/// not with whichever one is in force where it is called. Only an evaluation that has a module provider captures anything; every other item runs as it always did.
/// </summary>
internal readonly struct CapturedSlots
{
    private readonly IHostSlotResolver? _resolver;
    private readonly bool _captured;

    private CapturedSlots(IHostSlotResolver? resolver)
    {
        _resolver = resolver;
        _captured = true;
    }

    /// <summary>Captures the slots that the context resolves now.</summary>
    /// <param name="context">The evaluation context that creates the item.</param>
    /// <returns>The captured slots, or nothing for a context without a module provider.</returns>
    public static CapturedSlots Of(XPathEvaluationContext context) =>
        context.ModuleProvider is null ? default : new CapturedSlots(context.Variables.SlotResolver);

    /// <summary>Makes the captured slots current for the span of a call.</summary>
    /// <param name="context">The evaluation context of the call.</param>
    /// <returns>The scope; dispose it when the call ends.</returns>
    public Scope Enter(XPathEvaluationContext context)
    {
        if (!_captured || ReferenceEquals(context.Variables.SlotResolver, _resolver))
        {
            return default;
        }

        var scope = new Scope(context.Variables, context.Variables.SlotResolver);
        context.Variables.SlotResolver = _resolver;
        return scope;
    }

    /// <summary>The span of a call in which the captured slots are current; it gives the slots of the caller back.</summary>
    internal readonly struct Scope : IDisposable
    {
        private readonly XPathVariables? _variables;
        private readonly IHostSlotResolver? _previous;

        internal Scope(XPathVariables variables, IHostSlotResolver? previous)
        {
            _variables = variables;
            _previous = previous;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_variables is { } variables)
            {
                variables.SlotResolver = _previous;
            }
        }
    }
}
