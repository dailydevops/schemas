namespace NetEvolve.Schemas.XQuery.Flwor.GroupBy;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Functions.Sequences;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Flwor.Core;

/// <summary>
/// The <c>group by</c> stage (XQuery 3.0, section 3.12.4). Like <c>order by</c> it needs the whole tuple stream: each tuple that arrives is added to the group of its keys, and when
/// the stream has ended the groups are passed on in the order of their first tuple. A key is the atomized value of its expression, at most one item (XPTY0004) that matches the
/// declared type (XPTY0004); an untyped value is not converted. Two keys are the same when both are empty or both items are deep-equal under the collation of the spec
/// (<c>NaN</c> equals <c>NaN</c>, values that cannot be compared are different). The variables that are not grouping variables take the concatenation of their values in the group.
/// Every tuple and every key comparison is charged to the work budget, and each concatenation is bounded by the sequence size limit, so the buffer is bounded like the loops that feed it.
/// </summary>
internal sealed class GroupByStage : FlworStage
{
    private readonly XPathQName[] _rebound;
    private readonly XPathQName[] _grouping;
    private readonly Spec[] _specs;
    private readonly FlworStage _next;
    private readonly SourceSpan _location;

    /// <summary>Initializes a new instance of the <see cref="GroupByStage"/> class.</summary>
    /// <param name="rebound">The variables of the tuple that are not grouping variables; each takes the concatenation of its values in the group.</param>
    /// <param name="grouping">The grouping variables, one for each spec, which take the key.</param>
    /// <param name="specs">The grouping specs, at least one.</param>
    /// <param name="next">The stage after this one.</param>
    /// <param name="location">The location of the clause.</param>
    public GroupByStage(XPathQName[] rebound, XPathQName[] grouping, Spec[] specs, FlworStage next, SourceSpan location)
        : base(location)
    {
        _rebound = rebound;
        _grouping = grouping;
        _specs = specs;
        _next = next;
        _location = location;
    }

    /// <summary>One lowered grouping spec.</summary>
    internal readonly struct Spec
    {
        /// <summary>Initializes a new instance of the <see cref="Spec"/> struct.</summary>
        /// <param name="key">The key expression, or <see langword="null"/> when another spec of the same variable name gives the key.</param>
        /// <param name="type">The type the key must match, or <see langword="null"/>.</param>
        /// <param name="collation">The collation for string keys.</param>
        /// <param name="source">The index of the spec whose key this spec uses; its own index unless a later or earlier spec binds the same variable.</param>
        public Spec(ExecutableNode? key, SequenceTypeMatcher? type, XPathCollation collation, int source)
        {
            Key = key;
            Type = type;
            Collation = collation;
            Source = source;
        }

        public ExecutableNode? Key { get; }

        public int Source { get; }

        public SequenceTypeMatcher? Type { get; }

        public XPathCollation Collation { get; }
    }

    // One group: the keys of its first tuple, in spec order, and the values of the rebound variables of all its tuples.
    private sealed class Group
    {
        public Group(XdmSequence[] keys, XdmItemList[] values)
        {
            Keys = keys;
            Values = values;
        }

        public XdmSequence[] Keys { get; }

        public XdmItemList[] Values { get; }
    }

    // The groups of one evaluation. The pooled lists are returned when the stage has run, or by the evaluation when it fails before.
    private sealed class Buffer : IDisposable
    {
        public readonly List<Group> Groups = [];

        public void Dispose()
        {
            foreach (var group in Groups)
            {
                foreach (var list in group.Values)
                {
                    list.Dispose();
                }
            }

            Groups.Clear();
        }
    }

    /// <inheritdoc />
    internal override void Run(XPathEvaluationContext context, FlworRun run)
    {
        if (run.StageState is not Buffer buffer)
        {
            buffer = new Buffer();
            run.StageState = buffer;
            run.EndOfStream = ctx => PassOn(ctx, run, buffer);
        }

        context.Charge(1);
        var read = new XdmSequence[_specs.Length];
        for (var s = 0; s < read.Length; s++)
        {
            if (_specs[s].Key is not null)
            {
                read[s] = ReadKey(_specs[s], context);
            }
        }

        var keys = new XdmSequence[read.Length];
        for (var s = 0; s < keys.Length; s++)
        {
            keys[s] = read[_specs[s].Source];
        }

        var group = Find(buffer, keys, context);
        if (group is null)
        {
            var lists = new XdmItemList[_rebound.Length];
            for (var v = 0; v < lists.Length; v++)
            {
                lists[v] = new XdmItemList(context.Limits.MaxSequenceSize, _location);
            }

            group = new Group(keys, lists);
            buffer.Groups.Add(group);
        }

        var variables = context.Variables;
        for (var v = 0; v < _rebound.Length; v++)
        {
            _ = variables.TryGet(_rebound[v], out var value);
            group.Values[v].AddRange(in value);
        }
    }

    // The key of a tuple: the atomized value of the key expression, which has at most one item (XPTY0004) and matches the declared type (XPTY0004); an untyped value is not converted, so it matches xs:untypedAtomic and not xs:string.
    private static XdmSequence ReadKey(Spec spec, XPathEvaluationContext context)
    {
        var atomized = XPathAtomization.Atomize(spec.Key!.Evaluate(context), context.Annotations);
        if (atomized.Count > 1)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (spec.Type is not null && !spec.Type.Matches(atomized, context.Annotations))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        return atomized;
    }

    // The group with the same keys, or null; each comparison is one unit of work, so the budget and the cancellation token bound the search.
    private Group? Find(Buffer buffer, XdmSequence[] keys, XPathEvaluationContext context)
    {
        foreach (var group in buffer.Groups)
        {
            context.Charge(1);
            var same = true;
            for (var s = 0; same && s < keys.Length; s++)
            {
                same = KeysEqual(group.Keys[s], keys[s], _specs[s].Collation, context);
            }

            if (same)
            {
                return group;
            }
        }

        return null;
    }

    private static bool KeysEqual(
        in XdmSequence left,
        in XdmSequence right,
        XPathCollation collation,
        XPathEvaluationContext context
    ) =>
        left.IsEmpty || right.IsEmpty
            ? left.IsEmpty && right.IsEmpty
            : DeepEqualFunction.ItemsEqual(left[0], right[0], context, collation);

    // The end of the stream: bind the variables for each group in the order of its first tuple and run the stages after this one.
    private void PassOn(XPathEvaluationContext context, FlworRun run, Buffer buffer)
    {
        var variables = context.Variables;
        var names = new List<XPathQName>(_rebound.Length + _grouping.Length);
        names.AddRange(_rebound);
        foreach (var name in _grouping)
        {
            if (!names.Contains(name))
            {
                names.Add(name);
            }
        }

        var shadowed = new bool[names.Count];
        var previous = new XdmSequence[names.Count];
        for (var n = 0; n < names.Count; n++)
        {
            shadowed[n] = variables.TryGet(names[n], out previous[n]);
        }

        try
        {
            foreach (var group in buffer.Groups)
            {
                for (var v = 0; v < _rebound.Length; v++)
                {
                    variables.Set(_rebound[v], group.Values[v].ToSequence());
                }

                for (var s = 0; s < _grouping.Length; s++)
                {
                    variables.Set(_grouping[s], group.Keys[s]);
                }

                _next.Run(context, run);
            }
        }
        finally
        {
            for (var n = 0; n < names.Count; n++)
            {
                Restore(variables, names[n], shadowed[n], previous[n]);
            }

            buffer.Dispose();
        }
    }
}
