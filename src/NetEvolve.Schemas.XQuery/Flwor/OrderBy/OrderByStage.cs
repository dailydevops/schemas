namespace NetEvolve.Schemas.XQuery.Flwor.OrderBy;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Functions.Arrays;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// The <c>order by</c> stage (XQuery 1.0, section 3.8.3). It is the one stage that needs the whole tuple stream: each tuple that arrives is kept
/// with the values of its variables and its keys, and when the stream has ended the tuples are sorted by a stable merge sort and passed on in
/// the new order. A key is at most one atomic value (XPTY0004); <c>xs:untypedAtomic</c> counts as <c>xs:string</c>; an empty key and NaN are
/// ordered by the empty order of the spec, the empty key outside the NaN; keys that cannot be compared are XPTY0004. Each comparison is
/// charged to the work budget, so a sort is bounded like the loops that feed it.
/// </summary>
internal sealed class OrderByStage : FlworStage
{
    private readonly XPathQName[] _variables;
    private readonly Spec[] _specs;
    private readonly FlworStage _next;

    /// <summary>Initializes a new instance of the <see cref="OrderByStage"/> class.</summary>
    /// <param name="variables">The variables of the tuple, bound by the clauses before this one.</param>
    /// <param name="specs">The order specs, at least one.</param>
    /// <param name="next">The stage after this one.</param>
    /// <param name="location">The location of the clause.</param>
    public OrderByStage(XPathQName[] variables, Spec[] specs, FlworStage next, SourceSpan location)
        : base(location)
    {
        _variables = variables;
        _specs = specs;
        _next = next;
    }

    /// <summary>One lowered order spec.</summary>
    internal readonly struct Spec
    {
        /// <summary>Initializes a new instance of the <see cref="Spec"/> struct.</summary>
        /// <param name="key">The key expression.</param>
        /// <param name="descending">Whether the order is descending.</param>
        /// <param name="emptyGreatest">Whether an empty key and NaN are greater than every other value.</param>
        /// <param name="collation">The collation for string keys.</param>
        public Spec(ExecutableNode key, bool descending, bool emptyGreatest, XPathCollation collation)
        {
            Key = key;
            Descending = descending;
            EmptyGreatest = emptyGreatest;
            Collation = collation;
        }

        public ExecutableNode Key { get; }

        public bool Descending { get; }

        public bool EmptyGreatest { get; }

        public XPathCollation Collation { get; }
    }

    private enum KeyKind
    {
        Value,
        NaN,
        Empty,
    }

    private readonly struct Key
    {
        public Key(KeyKind kind, XdmItem item)
        {
            Kind = kind;
            Item = item;
        }

        public KeyKind Kind { get; }

        public XdmItem Item { get; }
    }

    // The tuples of one evaluation: the keys and the variable values, spec by spec and variable by variable.
    private sealed class Buffer
    {
        public readonly List<Key> Keys = [];
        public readonly List<XdmSequence> Values = [];
        public int Count;
    }

    /// <inheritdoc />
    internal override void Run(XPathEvaluationContext context, FlworRun run)
    {
        if (run.StageState is not Buffer buffer)
        {
            buffer = new Buffer();
            run.StageState = buffer;
            run.EndOfStream = ctx => Sort(ctx, run, buffer);
        }

        foreach (var spec in _specs)
        {
            buffer.Keys.Add(ReadKey(spec.Key.Evaluate(context), context));
        }

        var variables = context.Variables;
        foreach (var name in _variables)
        {
            _ = variables.TryGet(name, out var value);
            buffer.Values.Add(value);
        }

        buffer.Count++;
    }

    // The key of a tuple: the atomized value of the key expression, which has at most one item (XPTY0004).
    private static Key ReadKey(XdmSequence value, XPathEvaluationContext context)
    {
        var atomized = XPathAtomization.Atomize(value, context.Annotations);
        if (atomized.Count > 1)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (atomized.IsEmpty)
        {
            return new Key(KeyKind.Empty, default);
        }

        var item = atomized[0];
        if (item.TryGetUntypedAtomic(out var text))
        {
            item = XdmItem.FromString(text!);
        }

        return IsNaN(item) ? new Key(KeyKind.NaN, item) : new Key(KeyKind.Value, item);
    }

    private static bool IsNaN(in XdmItem item) =>
        (item.TryGetDouble(out var wide) && double.IsNaN(wide))
        || (item.TryGetFloat(out var narrow) && float.IsNaN(narrow));

    // The end of the stream: sort the tuples, then run the stages after this one for each in the new order.
    private void Sort(XPathEvaluationContext context, FlworRun run, Buffer buffer)
    {
        var count = buffer.Count;
        var order = new int[count];
        for (var i = 0; i < count; i++)
        {
            order[i] = i;
        }

        if (count > 1)
        {
            CheckComparable(buffer);
            ArrayBodies.MergeSort(order, new int[count], 0, count, new Comparer(this, buffer, context));
        }

        var variables = context.Variables;
        var shadowed = new bool[_variables.Length];
        var previous = new XdmSequence[_variables.Length];
        for (var v = 0; v < _variables.Length; v++)
        {
            shadowed[v] = variables.TryGet(_variables[v], out previous[v]);
        }

        try
        {
            foreach (var tuple in order)
            {
                for (var v = 0; v < _variables.Length; v++)
                {
                    variables.Set(_variables[v], buffer.Values[(tuple * _variables.Length) + v]);
                }

                _next.Run(context, run);
                if (run.Stopped)
                {
                    break;
                }
            }
        }
        finally
        {
            for (var v = 0; v < _variables.Length; v++)
            {
                Restore(variables, _variables[v], shadowed[v], previous[v]);
            }
        }
    }

    // The keys of a spec must be comparable with each other (XPTY0004); checking them against the first one reports the error whatever order the sort compares in.
    private void CheckComparable(Buffer buffer)
    {
        for (var s = 0; s < _specs.Length; s++)
        {
            var first = default(XdmItem);
            var found = false;
            for (var t = 0; t < buffer.Count; t++)
            {
                var key = buffer.Keys[(t * _specs.Length) + s];
                if (key.Kind != KeyKind.Value)
                {
                    continue;
                }

                if (!found)
                {
                    first = key.Item;
                    found = true;
                }
                else if (!IsComparable(first, key.Item))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }
            }
        }
    }

    private static bool IsComparable(in XdmItem left, in XdmItem right) =>
        XPathEngine.Comparison.TryGetContextual(ComparisonRelation.LessThan, left.TypeId, right.TypeId, out _);

    private sealed class Comparer : IComparer<int>
    {
        private readonly OrderByStage _stage;
        private readonly Buffer _buffer;
        private readonly XPathEvaluationContext _context;

        public Comparer(OrderByStage stage, Buffer buffer, XPathEvaluationContext context)
        {
            _stage = stage;
            _buffer = buffer;
            _context = context;
        }

        public int Compare(int x, int y)
        {
            // One unit of work for each comparison, so the budget and the cancellation token bound the sort.
            _context.Charge(1);
            var specs = _stage._specs;
            for (var s = 0; s < specs.Length; s++)
            {
                var order = CompareKeys(
                    _buffer.Keys[(x * specs.Length) + s],
                    _buffer.Keys[(y * specs.Length) + s],
                    specs[s]
                );
                if (order != 0)
                {
                    return specs[s].Descending ? -order : order;
                }
            }

            return 0;
        }

        // Empty least: empty, NaN, then the values; empty greatest: the values, NaN, then empty. Descending reverses all of it.
        private int CompareKeys(in Key left, in Key right, in Spec spec)
        {
            if (left.Kind == KeyKind.Value && right.Kind == KeyKind.Value)
            {
                return CompareValues(left.Item, right.Item, spec.Collation);
            }

            var order = Rank(left.Kind, spec.EmptyGreatest).CompareTo(Rank(right.Kind, spec.EmptyGreatest));
            return order;
        }

        private static int Rank(KeyKind kind, bool emptyGreatest) =>
            emptyGreatest
                ? kind switch
                {
                    KeyKind.Value => 0,
                    KeyKind.NaN => 1,
                    _ => 2,
                }
                : kind switch
                {
                    KeyKind.Empty => 0,
                    KeyKind.NaN => 1,
                    _ => 2,
                };

        private int CompareValues(in XdmItem left, in XdmItem right, XPathCollation collation)
        {
            if (
                !ReferenceEquals(collation, CodepointCollation.Instance)
                && left.TryGetString(out var leftString)
                && right.TryGetString(out var rightString)
            )
            {
                return Math.Sign(collation.Compare(leftString!, rightString!));
            }

            return Holds(ComparisonRelation.LessThan, left, right) ? -1
                : Holds(ComparisonRelation.GreaterThan, left, right) ? 1
                : 0;
        }

        private bool Holds(ComparisonRelation relation, in XdmItem left, in XdmItem right) =>
            XPathEngine.Comparison.TryGetContextual(relation, left.TypeId, right.TypeId, out var implementation)
                ? implementation!(relation, left, right, _context)
                : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }
}
