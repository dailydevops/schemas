namespace NetEvolve.Schemas.Schematron.Xslt.Accumulators;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Keys;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <content>
/// The accumulators of a streamed document (#2509). Its values are updated node by node while the document is read, and the values
/// of each burst are put into the state that the accumulator functions read, so no lazy pass runs over a burst.
/// </content>
internal sealed partial class XsltAccumulatorProvider
{
    // The documents of the bursts: an accumulator without values for one of them does not apply to it (XTDE3362).
    private readonly HashSet<XPathNode> _streamed = [];

    /// <summary>Starts the pass over one streamed document.</summary>
    /// <param name="names">The accumulators that <c>use-accumulators</c> names; each is streamable.</param>
    /// <returns>The pass.</returns>
    internal Pass BeginStream(XPathQName[] names)
    {
        var owned = new XPathQName[names.Length];
        var accumulators = new XsltAccumulatorComponent[names.Length];
        for (var i = 0; i < names.Length; i++)
        {
            owned[i] = XsltKeyTable.OwnerName(Owner, names[i]);
            _ = _table.TryGet(in owned[i], out accumulators[i]);
        }

        return new Pass(this, owned, accumulators);
    }

    /// <summary>
    /// The running values of one streamed document. A node is given in a tree that holds its ancestors, as motionless rules read
    /// nothing else. The tree of a burst is released when the next burst arrives.
    /// </summary>
    internal sealed class Pass(
        XsltAccumulatorProvider provider,
        XPathQName[] names,
        XsltAccumulatorComponent[] accumulators
    )
    {
        // The values before the descendants of the document node and of each open element.
        private readonly List<XdmSequence[]> _open = [];
        private XdmSequence[]? _current;
        private XPathNode? _burst;

        /// <summary>Gets a value indicating whether an accumulator applies, so that every node has to be given.</summary>
        internal bool Tracks => accumulators.Length > 0;

        /// <summary>Gets the problem of the last call that returned <see cref="QueryStatus.Problem"/>.</summary>
        internal SchematronProblem Problem => provider.GetProblem();

        /// <summary>Applies the start rules of an element whose end follows later.</summary>
        internal QueryStatus Enter(XPathNode document, int level)
        {
            if (Begin(in document) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            var element = Descend(document, level + 1);
            if (Apply(in element, atEnd: false) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            // The open elements above the level have been left; index 0 is the document node.
            _open.Add((XdmSequence[])_current!.Clone());
            return QueryStatus.Ok;
        }

        /// <summary>Applies the end rules of the innermost open element.</summary>
        internal QueryStatus Leave(XPathNode document, int level)
        {
            _open.RemoveAt(_open.Count - 1);
            var element = Descend(document, level + 1);
            return Apply(in element, atEnd: true);
        }

        /// <summary>Applies the rules of a text, comment, or processing instruction outside the bursts.</summary>
        internal QueryStatus Leaf(XPathNode document, int level)
        {
            if (Begin(in document) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            // xsl:strip-space may have removed the node.
            var node = Descend(document, level).FirstChild();
            return
                node.IsEmpty()
                || (Apply(in node, atEnd: false) == QueryStatus.Ok && Apply(in node, atEnd: true) == QueryStatus.Ok)
                ? QueryStatus.Ok
                : QueryStatus.Problem;
        }

        /// <summary>Computes the values of every node of a burst and makes them the ones that the functions read.</summary>
        internal QueryStatus Burst(XPathNode document, int level)
        {
            Release();
            _burst = document;
            _ = provider._streamed.Add(document);
            if (!Tracks)
            {
                return QueryStatus.Ok;
            }

            if (Begin(in document) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            var states = new Dictionary<XPathNode, Values>[accumulators.Length];
            var node = document;
            for (var i = 0; i < accumulators.Length; i++)
            {
                states[i] = [];
                node = document;
                // The document node and the ancestors are still open: only their value before the descendants is known.
                for (var depth = 0; depth <= level; depth++)
                {
                    states[i][node] = new Values(_open[depth][i], _open[depth][i]);
                    node = node.FirstChild();
                }
            }

            for (var i = 0; i < accumulators.Length; i++)
            {
                if (Run(i, in node, atEnd: false, states[i]) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }

                provider._states[(document, names[i])] = states[i];
            }

            return QueryStatus.Ok;
        }

        private void Release()
        {
            if (_burst is not { } burst)
            {
                return;
            }

            _ = provider._streamed.Remove(burst);
            foreach (var name in names)
            {
                _ = provider._states.Remove((burst, name));
            }
        }

        private static XPathNode Descend(XPathNode node, int levels)
        {
            for (var i = 0; i < levels; i++)
            {
                node = node.FirstChild();
            }

            return node;
        }

        // The initial values and the start rules of the document node, from the first tree that arrives.
        private QueryStatus Begin(in XPathNode document)
        {
            if (_current is not null)
            {
                return QueryStatus.Ok;
            }

            _current = new XdmSequence[accumulators.Length];
            var sink = new ItemSequenceSink(provider._names);
            for (var i = 0; i < accumulators.Length; i++)
            {
                if (provider.TryInitial(accumulators[i], in document, sink, out _current[i]) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }

                sink.Reset();
            }

            if (Apply(in document, atEnd: false) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            _open.Add((XdmSequence[])_current.Clone());
            return QueryStatus.Ok;
        }

        private QueryStatus Apply(in XPathNode node, bool atEnd)
        {
            for (var i = 0; i < accumulators.Length; i++)
            {
                if (Run(i, in node, atEnd, null) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }

            return QueryStatus.Ok;
        }

        // One accumulator over one node, or over its whole subtree when a state receives the values. The slots of $value and of the
        // rules are saved, as a function of the same run uses them too.
        private QueryStatus Run(int index, in XPathNode node, bool atEnd, Dictionary<XPathNode, Values>? state)
        {
            provider._cancellationToken.ThrowIfCancellationRequested();
            var accumulator = accumulators[index];
            if (provider._binder.EnsureBound(accumulator.ReferencedSlots) == QueryStatus.Problem)
            {
                provider._problem = provider._frame.TakeProblem();
                return QueryStatus.Problem;
            }

            var saved = provider.Save(accumulator);
            var outer = provider._retained;
            provider._retained = 0;
            try
            {
                return state is null
                    ? provider.TryApply(accumulator, in node, atEnd, ref _current![index])
                    : provider.WalkSubtree(accumulator, in node, ref _current![index], state);
            }
            finally
            {
                provider._retained = outer;
                provider.Restore(accumulator, saved);
            }
        }
    }
}
