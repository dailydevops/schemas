namespace NetEvolve.Schemas.Schematron.Evaluation.Dispatch;

using System;
using System.Buffers;
using System.Threading;
using NetEvolve.Schemas.Schematron.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The result of the one traversal that serves all active patterns (SCH-72): every node that at least one rule context can match,
/// in document order, with the patterns that may match it (see <see cref="DispatchTable"/>). A node outside the index cannot be
/// matched by any rule, so skipping it changes neither the fired rules nor their order, because every pattern still visits its
/// candidates in document order.
/// </summary>
/// <remarks>
/// Not thread-safe: one index per run. The per-node cost is an array read; the entries live in pooled arrays that
/// <see cref="Dispose"/> returns, so a run allocates only the small index object.
/// </remarks>
internal sealed class DispatchIndex : IDisposable
{
    private const int CancellationMask = 255;
    private const int InitialCapacity = 256;

    // The patterns of a node name that was resolved and has none; a cache entry that was never set is null.
    private static readonly RuleCandidates NoPatterns = new([], []);

    private readonly XmlTree _tree;
    private int[] _nodes = ArrayPool<int>.Shared.Rent(InitialCapacity);
    private RuleCandidates?[] _candidates = ArrayPool<RuleCandidates?>.Shared.Rent(InitialCapacity);

    // The per-pattern slices (CSR): the entries of pattern p are _entries[_start[p] .. _start[p + 1]], in document order, with the rules
    // of the pattern for each of them in _rules.
    private int[] _start = [];
    private int[] _entries = [];
    private int[][] _rules = [];
    private int _slices;

    private DispatchIndex(XmlTree tree) => _tree = tree;

    /// <summary>Gets the number of candidate nodes.</summary>
    internal int Count { get; private set; }

    /// <summary>Gets the position in the slices where the candidates of a pattern start.</summary>
    /// <param name="set">The index of the pattern.</param>
    /// <returns>The first slice position.</returns>
    internal int SliceStart(int set) => _start[set];

    /// <summary>Gets the position in the slices where the candidates of a pattern end.</summary>
    /// <param name="set">The index of the pattern.</param>
    /// <returns>The slice position after the last candidate.</returns>
    internal int SliceEnd(int set) => _start[set + 1];

    /// <summary>Gets the entry of a slice position.</summary>
    /// <param name="slice">The slice position.</param>
    /// <returns>The index of the candidate, below <see cref="Count"/>.</returns>
    internal int EntryAt(int slice) => _entries[slice];

    /// <summary>Gets the rules of the pattern that can match the candidate of a slice position.</summary>
    /// <param name="slice">The slice position.</param>
    /// <returns>The rule indexes, ascending.</returns>
    internal int[] RulesAt(int slice) => _rules[slice];

    /// <summary>Gets a candidate node.</summary>
    /// <param name="entry">The index of the candidate, below <see cref="Count"/>.</param>
    /// <returns>The node.</returns>
    internal XmlNode NodeAt(int entry) => new(_tree, _nodes[entry]);

    /// <inheritdoc />
    public void Dispose()
    {
        ArrayPool<int>.Shared.Return(_nodes);
        ArrayPool<RuleCandidates?>.Shared.Return(_candidates, clearArray: true);
        if (_slices > 0)
        {
            ArrayPool<int>.Shared.Return(_start);
            ArrayPool<int>.Shared.Return(_entries);
            ArrayPool<int[]>.Shared.Return(_rules, clearArray: true);
            _slices = 0;
        }

        _nodes = [];
        _candidates = [];
        _start = [];
        _entries = [];
        _rules = [];
        Count = 0;
    }

    /// <summary>Builds the index with one traversal of the instance.</summary>
    /// <param name="table">The rule index of the active patterns.</param>
    /// <param name="root">The document node of the instance.</param>
    /// <param name="cancellationToken">Checked every 256th visited node.</param>
    /// <returns>The index; the caller disposes it.</returns>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    internal static DispatchIndex Build(DispatchTable table, XmlNode root, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(root.Tree);

        var index = new DispatchIndex(root.Tree);
        NameCache?[]? caches = null;
        try
        {
            var visited = 0;
            for (var node = root; !node.IsEmpty; node = PatternEvaluator.Next(node))
            {
                if ((++visited & CancellationMask) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var position = DispatchTable.PositionOf(PatternEvaluator.KindOf(node.Kind));
                if (position < 0)
                {
                    continue;
                }

                var candidates = table.HasNames(position)
                    ? index.Resolve(table, ref caches, position, node)
                    : table.Candidates(position, default);
                if (candidates is { Sets.Length: > 0 })
                {
                    index.Add(node.Index, candidates);
                }
            }

            index.Slice(table.SetCount);
            return index;
        }
        catch
        {
            index.Dispose();
            throw;
        }
        finally
        {
            if (caches is not null)
            {
                foreach (var cache in caches)
                {
                    cache?.Release();
                }
            }
        }
    }

    // The patterns of a node by its expanded name, remembered per local name symbol so that the strings are read once per name.
    private RuleCandidates? Resolve(DispatchTable table, ref NameCache?[]? caches, int position, XmlNode node)
    {
        var name = node.Name;
        var local = name.Local.Value;
        var names = _tree.Names;
        caches ??= new NameCache?[DispatchTable.KindCount];
        var cache = caches[position] ??= new NameCache(names.Count);
        if ((uint)local < (uint)cache.Candidates.Length)
        {
            var cached = cache.Candidates[local];
            if (cached is not null && cache.Namespaces[local] == name.NamespaceUri.Value)
            {
                return cached;
            }
        }

        var resolved = table.Candidates(
            position,
            new XPathQName(Text(names, name.NamespaceUri), Text(names, name.Local))
        ) ?? NoPatterns;
        if ((uint)local < (uint)cache.Candidates.Length)
        {
            cache.Candidates[local] = resolved;
            cache.Namespaces[local] = name.NamespaceUri.Value;
        }

        return resolved;
    }

    private void Add(int node, RuleCandidates candidates)
    {
        if (Count == _nodes.Length)
        {
            var size = Count * 2;
            var nodes = ArrayPool<int>.Shared.Rent(size);
            var flags = ArrayPool<RuleCandidates?>.Shared.Rent(size);
            Array.Copy(_nodes, nodes, Count);
            Array.Copy(_candidates, flags, Count);
            ArrayPool<int>.Shared.Return(_nodes);
            ArrayPool<RuleCandidates?>.Shared.Return(_candidates, clearArray: true);
            _nodes = nodes;
            _candidates = flags;
        }

        _nodes[Count] = node;
        _candidates[Count] = candidates;
        Count++;
    }

    // Counting pass over the entries, then fill: one slice per pattern, entries in document order.
    private void Slice(int setCount)
    {
        var start = ArrayPool<int>.Shared.Rent(setCount + 1);
        Array.Clear(start, 0, setCount + 1);
        var total = 0;
        for (var entry = 0; entry < Count; entry++)
        {
            foreach (var set in _candidates[entry]!.Sets)
            {
                start[set + 1]++;
                total++;
            }
        }

        var entries = ArrayPool<int>.Shared.Rent(Math.Max(total, 1));
        var rules = ArrayPool<int[]>.Shared.Rent(Math.Max(total, 1));
        for (var set = 0; set < setCount; set++)
        {
            start[set + 1] += start[set];
        }

        // The fill positions advance in a second array, so that _start stays the slice boundaries.
        var next = ArrayPool<int>.Shared.Rent(setCount);
        Array.Copy(start, next, setCount);
        for (var entry = 0; entry < Count; entry++)
        {
            var candidates = _candidates[entry]!;
            for (var k = 0; k < candidates.Sets.Length; k++)
            {
                var slice = next[candidates.Sets[k]]++;
                entries[slice] = entry;
                rules[slice] = candidates.Rules[k];
            }
        }

        ArrayPool<int>.Shared.Return(next);
        _start = start;
        _entries = entries;
        _rules = rules;
        _slices = total + 1;
    }

    private static string Text(XmlNameTable names, XmlSymbol symbol) =>
        names.TryGetString(symbol, out var text) && text is not null ? text : string.Empty;

    // Per node kind: the resolved patterns by local name symbol, and the namespace symbol they were resolved for. A second namespace
    // for the same local name is resolved again every time, which is rare.
    private sealed class NameCache
    {
        internal NameCache(int size)
        {
            Candidates = ArrayPool<RuleCandidates?>.Shared.Rent(size);

            // A rented array may carry entries of a foreign renter that did not clear it; a slot that is not null is a cache hit.
            Array.Clear(Candidates, 0, Candidates.Length);
            Namespaces = ArrayPool<int>.Shared.Rent(size);
        }

        internal RuleCandidates?[] Candidates { get; }

        internal int[] Namespaces { get; }

        internal void Release()
        {
            ArrayPool<RuleCandidates?>.Shared.Return(Candidates, clearArray: true);
            ArrayPool<int>.Shared.Return(Namespaces);
        }
    }
}
