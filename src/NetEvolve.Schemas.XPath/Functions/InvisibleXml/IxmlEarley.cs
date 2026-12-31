namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using System.Collections.Generic;
using System.Globalization;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// An Earley recognizer for an <see cref="IxmlProgram"/> that keeps one back pointer per item, which is enough to read one derivation
/// back and keeps that derivation free of cycles: an item points only at items that were created before it. A second derivation of an item
/// or of a nonterminal span is recorded as ambiguity.
/// </summary>
/// <remarks>
/// Every attempt to add an item is charged to the work budget of the evaluation context and counted against <see cref="MaxWork"/>, and the
/// number of stored items is capped at <see cref="MaxItems"/>, so a hostile grammar or input ends in a limit error and never loops or exhausts memory.
/// </remarks>
internal sealed class IxmlEarley
{
    /// <summary>The most item additions (including duplicates) that one parse may attempt.</summary>
    internal const long MaxWork = 25_000_000;

    /// <summary>The most items that one parse may store.</summary>
    internal const int MaxItems = 2_000_000;

    private const int ChargeBatch = 1024;

    private readonly IxmlProgram _program;
    private readonly int[] _input;
    private readonly XPathEvaluationContext _context;

    // Item storage: one slot per item, in creation order. Set boundaries are not needed after a set is processed.
    private int[] _dotted = new int[1024];
    private int[] _origin = new int[1024];
    private int[] _position = new int[1024];
    private int[] _previous = new int[1024];
    private int[] _child = new int[1024];
    private int[] _nextWaiter = new int[1024];
    private bool[] _ambiguous = new bool[1024];
    private int _count;
    private long _work;
    private long _uncharged;

    // Waiters: the head item of the items of a set that wait for a nonterminal, chained through _nextWaiter.
    private readonly Dictionary<long, int> _waiters = [];
    private readonly Dictionary<long, int> _set = [];
    private readonly Dictionary<long, int> _completed = [];
    private readonly HashSet<int> _predicted = [];
    private readonly HashSet<(int Nonterminal, int Origin, int Position)> _ambiguousSpans = [];
    private readonly List<(int Dotted, int Origin, int Previous)> _scanned = [];

    internal IxmlEarley(IxmlProgram program, int[] input, XPathEvaluationContext context)
    {
        _program = program;
        _input = input;
        _context = context;
    }

    /// <summary>Gets the input position at which the parse stopped.</summary>
    internal int FailurePosition { get; private set; }

    /// <summary>Gets the position of the input at which an item ends.</summary>
    internal int PositionOf(int item) => _position[item];

    /// <summary>Gets the item that an item advanced from, or -1.</summary>
    internal int PreviousOf(int item) => _previous[item];

    /// <summary>Gets the completed item that advanced an item, or -1 when a terminal did.</summary>
    internal int ChildOf(int item) => _child[item];

    /// <summary>Gets the production of an item.</summary>
    internal int ProductionOf(int item) => _program.DotProduction[_dotted[item]];

    /// <summary>Determines whether an item or its span has a second derivation.</summary>
    internal bool IsAmbiguous(int item)
    {
        if (_ambiguous[item])
        {
            return true;
        }

        var production = ProductionOf(item);
        return _dotted[item] == _program.DotBase[production] + _program.Rhs[production].Length
            && _ambiguousSpans.Contains((_program.Lhs[production], _origin[item], _position[item]));
    }

    /// <summary>Recognizes the input.</summary>
    /// <returns>The index of the completed item of the start nonterminal, or -1 when the input is not in the language.</returns>
    /// <exception cref="Errors.XPathException">The work or the size of the chart exceeds its bound.</exception>
    internal int Recognize()
    {
        try
        {
            return Run();
        }
        finally
        {
            if (_uncharged > 0)
            {
                _context.Charge(_uncharged);
                _uncharged = 0;
            }
        }
    }

    private int Run()
    {
        var program = _program;
        foreach (var production in program.ProductionsOf[0])
        {
            Add(program.DotBase[production], 0, 0, -1, -1);
        }

        var setStart = 0;
        for (var position = 0; position <= _input.Length; position++)
        {
            _completed.Clear();
            _predicted.Clear();
            _scanned.Clear();
            ProcessSet(position, setStart);
            FailurePosition = position;
            if (position == _input.Length)
            {
                // The start nonterminal over the whole input: origin 0, nonterminal 0.
                return _completed.TryGetValue(0, out var root) ? root : -1;
            }

            if (_scanned.Count == 0)
            {
                return -1;
            }

            _set.Clear();
            setStart = _count;
            foreach (var (dotted, origin, previous) in _scanned)
            {
                Add(dotted, origin, position + 1, previous, -1);
            }
        }

        return -1;
    }

    private void ProcessSet(int position, int setStart)
    {
        var program = _program;
        for (var index = setStart; index < _count; index++)
        {
            var dotted = _dotted[index];
            var production = program.DotProduction[dotted];
            var rhs = program.Rhs[production];
            var dot = dotted - program.DotBase[production];
            if (dot == rhs.Length)
            {
                Complete(index, production, position);
                continue;
            }

            var symbol = rhs[dot];
            if (symbol.IsTerminal)
            {
                if (position < _input.Length && program.Terminals[~symbol.Id].Matches(_input[position]))
                {
                    _scanned.Add((dotted + 1, _origin[index], index));
                }

                continue;
            }

            var key = ((long)position << 32) | (uint)symbol.Id;
            _nextWaiter[index] = _waiters.TryGetValue(key, out var head) ? head : -1;
            _waiters[key] = index;
            if (_predicted.Add(symbol.Id))
            {
                foreach (var predicted in program.ProductionsOf[symbol.Id])
                {
                    Add(program.DotBase[predicted], position, position, -1, -1);
                }
            }

            // A nonterminal that already completed empty at this position advances the waiter that arrives after it.
            if (_completed.TryGetValue(key, out var done))
            {
                Add(dotted + 1, _origin[index], position, index, done);
            }
        }
    }

    private void Complete(int index, int production, int position)
    {
        var lhs = _program.Lhs[production];
        var origin = _origin[index];
        var key = ((long)origin << 32) | (uint)lhs;
        if (_completed.ContainsKey(key))
        {
            // A second way to derive the same nonterminal over the same span: the first one stays and the span is ambiguous.
            _ = _ambiguousSpans.Add((lhs, origin, position));
            return;
        }

        _completed.Add(key, index);
        if (!_waiters.TryGetValue(key, out var waiter))
        {
            return;
        }

        while (waiter >= 0)
        {
            Add(_dotted[waiter] + 1, _origin[waiter], position, waiter, index);
            waiter = _nextWaiter[waiter];
        }
    }

    private void Add(int dotted, int origin, int position, int previous, int child)
    {
        _work++;
        if (++_uncharged >= ChargeBatch)
        {
            _context.Charge(_uncharged);
            _uncharged = 0;
        }

        if (_work > MaxWork)
        {
            throw IxmlErrors.Limit("parse work of " + MaxWork.ToString(CultureInfo.InvariantCulture) + " steps");
        }

        var key = ((long)origin << 32) | (uint)dotted;
        if (_set.TryGetValue(key, out var existing))
        {
            if (_previous[existing] != previous || _child[existing] != child)
            {
                _ambiguous[existing] = true;
            }

            return;
        }

        if (_count >= MaxItems)
        {
            throw IxmlErrors.Limit("parse size of " + MaxItems.ToString(CultureInfo.InvariantCulture) + " items");
        }

        if (_count == _dotted.Length)
        {
            Grow();
        }

        var index = _count++;
        _dotted[index] = dotted;
        _origin[index] = origin;
        _position[index] = position;
        _previous[index] = previous;
        _child[index] = child;
        _nextWaiter[index] = -1;
        _ambiguous[index] = false;
        _set.Add(key, index);
    }

    private void Grow()
    {
        var size = _dotted.Length * 2;
        Array.Resize(ref _dotted, size);
        Array.Resize(ref _origin, size);
        Array.Resize(ref _position, size);
        Array.Resize(ref _previous, size);
        Array.Resize(ref _child, size);
        Array.Resize(ref _nextWaiter, size);
        Array.Resize(ref _ambiguous, size);
    }
}
