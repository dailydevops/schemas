namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Grouping;
using NetEvolve.Schemas.Schematron.Xslt.Streaming.Interop;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// A streamed <c>xsl:fork</c> (#2509): its branches, folds and streamed groups, take the bursts of one read of the document together.
/// The result is the concatenation of the results of the branches in order, so the output of every branch but the first is kept until
/// the document is read. A branch that is done (<c>exists</c>, <c>empty</c>, <c>head</c>) takes no further burst, and reading stops
/// when every branch is done.
/// </summary>
internal sealed class XsltStreamedForkExecutable : XsltExecutable, IXsltStreamedLoop, IXsltLocalSlots
{
    private readonly IXsltStreamedPush[] _branches;

    private XsltStreamedForkExecutable(IXsltStreamedPush[] branches, int slotEnd)
    {
        _branches = branches;
        SlotEnd = slotEnd;
    }

    /// <inheritdoc />
    public int SlotEnd { get; }

    /// <summary>Plans the branches of an <c>xsl:fork</c> that is the only instruction of a streamed source.</summary>
    /// <param name="context">The compile context of the <c>xsl:source-document</c> element.</param>
    /// <param name="fork">The compiled fork.</param>
    /// <param name="element">The <c>xsl:fork</c> element.</param>
    /// <param name="depth">The depth of the elements of a burst: the smallest of the branches, which read their own paths below it.</param>
    /// <returns>The streamed fork, or <see langword="null"/> when a branch cannot be streamed.</returns>
    internal static XsltStreamedForkExecutable? TryCreate(
        XsltCompileContext context,
        XsltFallbackExecutable fork,
        XPathNode element,
        out int depth
    )
    {
        depth = int.MaxValue;
        var groups = new List<XsltForEachGroupExecutable>();
        var instructions = fork.Body.Instructions;
        var firstFree = context.Scope.VariableNames.Count;
        for (var i = 0; i < instructions.Count; i++)
        {
            if (instructions[i] is XsltForEachGroupExecutable group)
            {
                groups.Add(group);
                firstFree = Math.Max(firstFree, group.SlotEnd);
            }
        }

        var branches = new List<IXsltStreamedPush>();
        var nextGroup = 0;
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind != XmlNodeKind.Element || XsltElementReader.IsXslt(child, "fallback"))
            {
                continue;
            }

            int branchDepth;
            if (XsltElementReader.IsXslt(child, "for-each-group"))
            {
                if (
                    nextGroup >= groups.Count
                    || !groups[nextGroup].CanStream
                    || !StreamedGroupPlan.TryCheck(new XPathNode(child), out branchDepth, out _)
                )
                {
                    return null;
                }

                branches.Add(groups[nextGroup++]);
            }
            else
            {
                // The slots of the folds are live while the bodies of the groups run, so they come after the slots of the bodies.
                var branchFold = XsltStreamedFoldExecutable.TryCreate(
                    context,
                    new XPathNode(child),
                    out branchDepth,
                    firstFree
                );
                if (branchFold is null)
                {
                    return null;
                }

                firstFree = branchFold.SlotEnd;
                branches.Add(branchFold);
            }

            depth = Math.Min(depth, branchDepth);
        }

        return nextGroup == groups.Count && branches.Count > 0
            ? new XsltStreamedForkExecutable([.. branches], firstFree)
            : null;
    }

    /// <inheritdoc />
    public QueryStatus TryExecuteStreamed(XsltFrame frame, ISequenceSink sink, StreamedDocumentReader document)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(document);

        var pass = new ForkPass(_branches);
        try
        {
            if (pass.Start(frame, sink) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            while (!pass.IsDone && document.MoveNext(out var burst))
            {
                frame.CancellationToken.ThrowIfCancellationRequested();
                if (pass.Accept(in burst) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }

            return document.Failed ? QueryStatus.Problem : pass.Finish();
        }
        finally
        {
            pass.Dispose();
        }
    }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink) =>
        throw new InvalidOperationException("A streamed fork runs over a streamed document only.");

    private sealed class ForkPass(IXsltStreamedPush[] branches) : IDisposable
    {
        private readonly IXsltStreamedPass?[] _passes = new IXsltStreamedPass?[branches.Length];
        private readonly RecordingSink?[] _recorded = new RecordingSink?[branches.Length];

        public bool IsDone
        {
            get
            {
                foreach (var pass in _passes)
                {
                    if (!pass!.IsDone)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        public QueryStatus Start(XsltFrame frame, ISequenceSink sink)
        {
            for (var i = 0; i < branches.Length; i++)
            {
                // The branches after the first keep their output until the document is read, to give it after the first one.
                var target = i == 0 ? sink : _recorded[i] = new RecordingSink(sink);
                var status = branches[i].Start(frame, target, out var pass);
                _passes[i] = pass;
                if (status == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }

            return QueryStatus.Ok;
        }

        public QueryStatus Accept(in QueryFocus burst)
        {
            foreach (var pass in _passes)
            {
                if (!pass!.IsDone && pass.Accept(in burst) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }

            return QueryStatus.Ok;
        }

        public QueryStatus Finish()
        {
            foreach (var pass in _passes)
            {
                if (pass!.Finish() == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }
            }

            foreach (var recorded in _recorded)
            {
                recorded?.Replay();
            }

            return QueryStatus.Ok;
        }

        public void Dispose()
        {
            foreach (var pass in _passes)
            {
                (pass as IDisposable)?.Dispose();
            }
        }
    }
}
