namespace NetEvolve.Schemas.XQuery.Flwor.Members;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Flow;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// The stage of a <c>for member</c>, <c>for key</c>, or <c>for value</c> binding of XQuery 4.0. The iteration, the type checks, the position
/// variables, the work budget, and the shadowing are those of the XPath <see cref="ForNode"/>, which this stage runs with a body that
/// passes each tuple on to the stages after it, so the binding semantics are shared with the XPath package and not copied.
/// </summary>
internal sealed class StructuredForStage : FlworStage
{
    private readonly XPathQName _name;
    private readonly XPathQName? _position;
    private readonly SequenceTypeMatcher? _itemType;
    private readonly StructuredBinding _structured;
    private readonly ExecutableNode _source;
    private readonly FlworStage _next;
    private readonly SourceSpan _binding;

    /// <summary>Initializes a new instance of the <see cref="StructuredForStage"/> class.</summary>
    /// <param name="name">The expanded name of the variable (the key variable of a key and value binding).</param>
    /// <param name="position">The expanded name of the positional variable, or <see langword="null"/>.</param>
    /// <param name="itemType">The type the member, the key, or the value must match, or <see langword="null"/>.</param>
    /// <param name="structured">The kind of the binding and its value variable.</param>
    /// <param name="source">The expression that gives the array or the map.</param>
    /// <param name="next">The stage after this one.</param>
    /// <param name="binding">The location of the binding, reported with XPTY0004.</param>
    public StructuredForStage(
        XPathQName name,
        XPathQName? position,
        SequenceTypeMatcher? itemType,
        StructuredBinding structured,
        ExecutableNode source,
        FlworStage next,
        SourceSpan binding
    )
        : base(binding)
    {
        _name = name;
        _position = position;
        _itemType = itemType;
        _structured = structured;
        _source = source;
        _next = next;
        _binding = binding;
    }

    /// <inheritdoc />
    internal override void Run(XPathEvaluationContext context, FlworRun run) =>
        _ = new Loop(_name, _source, _position, _itemType, _binding, _structured, _next, run).Evaluate(context);

    // The loop of the XPath package with a body that passes each binding on to the stages after this one; a visit that returns false ends the loop, which is how a `while` clause
    // after this stage ends the iteration without the remaining members being read.
    private sealed class Loop : BindingNode
    {
        private readonly FlworStage _next;
        private readonly FlworRun _run;

        public Loop(
            XPathQName name,
            ExecutableNode source,
            XPathQName? position,
            SequenceTypeMatcher? itemType,
            SourceSpan binding,
            StructuredBinding structured,
            FlworStage next,
            FlworRun run
        )
            // The body of a binding node is not used here: the visit runs the stages after this one.
            : base(name, source, source, position, itemType, binding, structured)
        {
            _next = next;
            _run = run;
        }

        public override XdmSequence Evaluate(XPathEvaluationContext context)
        {
            var state = new BindingState(default, false);
            _ = Iterate(context, ref state);
            return default;
        }

        protected override bool Visit(XPathEvaluationContext context, ref BindingState state)
        {
            _next.Run(context, _run);
            return !_run.Stopped;
        }
    }
}
