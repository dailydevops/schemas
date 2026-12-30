namespace NetEvolve.Schemas.XQuery.Flwor.Window;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// The window stage (XQuery 3.0, section 3.10.4): for each tuple it evaluates the binding sequence and passes on one tuple for each window. A start item is an item whose start condition
/// is true. The end item is the first item from the start item on whose end condition is true; when there is none, <c>only end</c> drops the window and otherwise the window ends with
/// the last item. A tumbling window continues the search for a start behind its end item, and one without an end condition ends before the next start item. A sliding window lets every start item begin one.
/// Every condition evaluation and every item copied into a window is charged to the work budget, and a window is bounded by the sequence size limit, so overlapping windows are bounded like the loops of the other clauses.
/// </summary>
internal sealed class WindowStage : FlworStage
{
    private readonly bool _sliding;
    private readonly XPathQName _name;
    private readonly SequenceTypeMatcher? _type;
    private readonly ExecutableNode _source;
    private readonly Variables _start;
    private readonly ExecutableNode? _startWhen;
    private readonly Variables? _end;
    private readonly ExecutableNode? _endWhen;
    private readonly bool _onlyEnd;
    private readonly FlworStage _next;
    private readonly SourceSpan _location;

    /// <summary>Initializes a new instance of the <see cref="WindowStage"/> class.</summary>
    /// <param name="sliding">Whether the windows may overlap.</param>
    /// <param name="name">The expanded name of the window variable.</param>
    /// <param name="type">The type the window must match, or <see langword="null"/>.</param>
    /// <param name="source">The binding sequence.</param>
    /// <param name="start">The variables of the start condition.</param>
    /// <param name="startWhen">The start condition, or <see langword="null"/> when it is <c>true()</c>.</param>
    /// <param name="end">The variables of the end condition, or <see langword="null"/> when there is no end condition.</param>
    /// <param name="endWhen">The end condition, or <see langword="null"/> when it is <c>true()</c>; it is only read when <paramref name="end"/> is set.</param>
    /// <param name="onlyEnd">Whether a start item without an end item gives no window.</param>
    /// <param name="next">The stage after this one.</param>
    /// <param name="location">The location of the clause.</param>
    public WindowStage(
        bool sliding,
        XPathQName name,
        SequenceTypeMatcher? type,
        ExecutableNode source,
        Variables start,
        ExecutableNode? startWhen,
        Variables? end,
        ExecutableNode? endWhen,
        bool onlyEnd,
        FlworStage next,
        SourceSpan location
    )
        : base(location)
    {
        _sliding = sliding;
        _name = name;
        _type = type;
        _source = source;
        _start = start;
        _startWhen = startWhen;
        _end = end;
        _endWhen = endWhen;
        _onlyEnd = onlyEnd;
        _next = next;
        _location = location;
    }

    /// <summary>The variables of one condition: the current item, its position, the item before it, and the item after it; each may be absent.</summary>
    internal readonly struct Variables
    {
        /// <summary>Initializes a new instance of the <see cref="Variables"/> struct.</summary>
        /// <param name="current">The current item.</param>
        /// <param name="position">The position.</param>
        /// <param name="previous">The previous item.</param>
        /// <param name="next">The next item.</param>
        public Variables(XPathQName? current, XPathQName? position, XPathQName? previous, XPathQName? next)
        {
            Current = current;
            Position = position;
            Previous = previous;
            Next = next;
        }

        public XPathQName? Current { get; }

        public XPathQName? Position { get; }

        public XPathQName? Previous { get; }

        public XPathQName? Next { get; }

        public void Bind(XPathVariables variables, in XdmSequence items, int index)
        {
            if (Current is { } current)
            {
                variables.Set(current, items[index]);
            }

            if (Position is { } position)
            {
                variables.Set(position, XdmItem.FromInteger(index + 1L));
            }

            if (Previous is { } previous)
            {
                variables.Set(previous, index > 0 ? XdmSequence.Create(items[index - 1]) : XdmSequence.Empty);
            }

            if (Next is { } next)
            {
                variables.Set(next, index + 1 < items.Count ? XdmSequence.Create(items[index + 1]) : XdmSequence.Empty);
            }
        }
    }

    /// <inheritdoc />
    internal override void Run(XPathEvaluationContext context, FlworRun run)
    {
        var items = _source.Evaluate(context);
        var names = Names();
        var shadowed = new bool[names.Length];
        var previous = new XdmSequence[names.Length];
        var variables = context.Variables;
        for (var n = 0; n < names.Length; n++)
        {
            shadowed[n] = variables.TryGet(names[n], out previous[n]);
        }

        try
        {
            var count = items.Count;
            var startAt = 0;
            var startKnown = false;
            while (startAt < count)
            {
                context.Charge(1);
                _start.Bind(variables, in items, startAt);
                if (!startKnown && !Holds(_startWhen, context))
                {
                    startAt++;
                    continue;
                }

                startKnown = false;
                var endAt = FindEnd(context, in items, startAt, out var found, out var nextStart);
                if (found || !_onlyEnd)
                {
                    BindWindow(context, in items, startAt, endAt);
                    _next.Run(context, run);
                    if (run.Stopped)
                    {
                        return;
                    }
                }

                Reset(variables, names, shadowed, previous);
                if (!_sliding && (found || !_onlyEnd))
                {
                    // The search for the next start begins behind the end item; a window without an end condition has found it already.
                    startAt = _end is null ? nextStart : endAt + 1;
                    startKnown = _end is null && nextStart < count;
                }
                else
                {
                    startAt++;
                }
            }
        }
        finally
        {
            Reset(variables, names, shadowed, previous);
        }
    }

    // An absent condition is true (XQuery 4.0).
    private static bool Holds(ExecutableNode? condition, XPathEvaluationContext context) =>
        condition is null || condition.EvaluateBoolean(context);

    private XPathQName[] Names()
    {
        var names = new List<XPathQName>(9) { _name };
        Add(_start, names);
        if (_end is { } end)
        {
            Add(end, names);
        }

        return [.. names];
    }

    private static void Add(Variables variables, List<XPathQName> names)
    {
        if (variables.Current is { } current)
        {
            names.Add(current);
        }

        if (variables.Position is { } position)
        {
            names.Add(position);
        }

        if (variables.Previous is { } previous)
        {
            names.Add(previous);
        }

        if (variables.Next is { } next)
        {
            names.Add(next);
        }
    }

    private static void Reset(XPathVariables variables, XPathQName[] names, bool[] shadowed, XdmSequence[] previous)
    {
        for (var n = 0; n < names.Length; n++)
        {
            Restore(variables, names[n], shadowed[n], previous[n]);
        }
    }

    // The index of the end item of the window that starts at the index, with the start variables bound. Without an end condition it is the item before the next start item (which is returned as
    // the next start), or the last item; with one it is the first item from the start item on that satisfies it (an end condition without `when` is satisfied by the start item itself), or the
    // last item when none does (found is false).
    private int FindEnd(
        XPathEvaluationContext context,
        in XdmSequence items,
        int startAt,
        out bool found,
        out int nextStart
    )
    {
        var count = items.Count;
        var variables = context.Variables;
        nextStart = count;
        found = true;
        if (_end is null)
        {
            for (var j = startAt + 1; j < count; j++)
            {
                context.Charge(1);
                _start.Bind(variables, in items, j);
                if (Holds(_startWhen, context))
                {
                    nextStart = j;
                    return j - 1;
                }
            }

            _start.Bind(variables, in items, startAt);
            return count - 1;
        }

        for (var j = startAt; j < count; j++)
        {
            context.Charge(1);
            _end!.Value.Bind(variables, in items, j);
            if (Holds(_endWhen, context))
            {
                return j;
            }
        }

        found = false;
        return count - 1;
    }

    // Binds the variables of the window: the start variables to the start item, the end variables to the end item, and the window variable to the items between them.
    private void BindWindow(XPathEvaluationContext context, in XdmSequence items, int startAt, int endAt)
    {
        var variables = context.Variables;
        _start.Bind(variables, in items, startAt);
        _end?.Bind(variables, in items, endAt);

        var window = new XdmItemList(context.Limits.MaxSequenceSize, _location);
        try
        {
            for (var i = startAt; i <= endAt; i++)
            {
                context.Charge(1);
                window.Add(items[i]);
            }

            var value = window.ToSequence();
            if (_type is not null && !_type.Matches(value, context.Annotations))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, _location.Offset, _location.Length);
            }

            variables.Set(_name, value);
        }
        finally
        {
            window.Dispose();
        }
    }
}
