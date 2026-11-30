namespace NetEvolve.Schemas.Xsd.Derivation.Subsumption11;

/// <summary>
/// A convex set of values of counters, kept as difference bounds: for every two counters (and the constant zero) an upper
/// bound of their difference. The size of a zone depends on the number of counters, never on their values, so a counter
/// that counts to one billion costs the same as one that counts to two. Immutable; every operation returns a new zone.
/// </summary>
/// <remarks>
/// <para>
/// Variable 0 is the constant zero, counters are numbered from 1. Every zone is kept in closed form (every bound is the
/// tightest one implied by the others), so an operation is exact: guards, assignments, and the increment of one counter keep
/// the set exactly. Only <see cref="Hull"/> and <see cref="Widen"/> over-approximate.
/// </para>
/// <para>Limitation: values stay below 2^60 (the caller refuses larger occurrence bounds), so the sums of a few bounds cannot overflow.</para>
/// </remarks>
internal sealed class CounterZone
{
    /// <summary>The bound that stands for no bound.</summary>
    internal const long Infinity = long.MaxValue;

    private readonly int _size;
    private readonly long[] _bounds;
    private readonly long[]? _start;
    private readonly long[]? _step;
    private readonly long _last;

    private CounterZone(int size, long[] bounds)
    {
        _size = size;
        _bounds = bounds;
    }

    // A progression: the values start + t * step for every whole t from zero to last.
    private CounterZone(long[] start, long[] step, long last)
    {
        _size = start.Length + 1;
        _bounds = [];
        _start = start;
        _step = step;
        _last = last;
    }

    /// <summary>Gets the number of counters.</summary>
    internal int Variables => _size - 1;

    /// <summary>Creates the zone in which every counter is zero.</summary>
    /// <param name="variables">The number of counters.</param>
    /// <returns>The zone.</returns>
    internal static CounterZone Origin(int variables)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(variables, 0);

        var size = variables + 1;
        return new(size, new long[size * size]);
    }

    /// <summary>Creates the zone that holds one valuation of the counters.</summary>
    /// <param name="values">The value of each counter, counter 1 first.</param>
    /// <returns>The zone.</returns>
    internal static CounterZone Point(long[] values)
    {
        ArgumentNullException.ThrowIfNull(values);

        var zone = Origin(values.Length);
        for (var i = 0; i < values.Length; i++)
        {
            zone = zone.Assign(i + 1, values[i]);
        }

        return zone;
    }

    /// <summary>Creates the zone of the values <c>start + t * step</c> for every whole <c>t</c> from zero to <paramref name="last"/>.</summary>
    /// <param name="start">The value of each counter at <c>t = 0</c>, counter 1 first.</param>
    /// <param name="step">What each counter adds per step, never negative.</param>
    /// <param name="last">The last <c>t</c>.</param>
    /// <returns>The zone: a progression, whose values are exact even when a step is more than one, which a difference bound cannot hold.</returns>
    internal static CounterZone Progression(long[] start, long[] step, long last)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(step);
        ArgumentOutOfRangeException.ThrowIfNotEqual(step.Length, start.Length);
        ArgumentOutOfRangeException.ThrowIfLessThan(last, 0);

        var moves = false;
        foreach (var each in step)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(each, 0);
            moves |= each > 0;
        }

        return last == 0 || !moves ? Point(start) : new((long[])start.Clone(), (long[])step.Clone(), last);
    }

    /// <summary>
    /// Finds the progressions that hold points that were reached one after the other and that repeat with a period: the
    /// points of one phase of the period are then on one line, whose step is the same all along.
    /// </summary>
    /// <param name="points">The points in the order they were reached.</param>
    /// <param name="caps">The largest value of each counter, counter 1 first; no line goes beyond it.</param>
    /// <param name="maxPeriod">The longest period that is looked for.</param>
    /// <returns>One progression per phase of the shortest period, <see langword="null"/> when the points do not repeat.</returns>
    internal static List<CounterZone>? Accelerate(IReadOnlyList<CounterZone> points, long[] caps, int maxPeriod)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(caps);

        var values = new long[points.Count][];
        for (var i = 0; i < values.Length; i++)
        {
            if (!points[i].TryPoint(out values[i]))
            {
                return null;
            }
        }

        for (var period = 1; period <= maxPeriod; period++)
        {
            if (TryPeriod(values, caps, period) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>Gets the values of the counters when the zone holds only one valuation.</summary>
    /// <param name="values">The value of each counter, counter 1 first.</param>
    /// <returns><see langword="true"/> when every counter has one value.</returns>
    internal bool TryPoint(out long[] values)
    {
        values = new long[Variables];
        if (_start is not null)
        {
            return false;
        }

        for (var v = 1; v < _size; v++)
        {
            if (Minimum(v) != Maximum(v))
            {
                return false;
            }

            values[v - 1] = Minimum(v);
        }

        return true;
    }

    /// <summary>Gets the smallest value of a counter in the zone.</summary>
    /// <param name="variable">The counter, from 1.</param>
    /// <returns>The smallest value.</returns>
    internal long Minimum(int variable)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(variable, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(variable, Variables);
        return _start is null ? -_bounds[Index(0, variable)] : _start[variable - 1];
    }

    /// <summary>Gets the largest value of a counter in the zone.</summary>
    /// <param name="variable">The counter, from 1.</param>
    /// <returns>The largest value, <see cref="Infinity"/> when it is not bounded.</returns>
    internal long Maximum(int variable)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(variable, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(variable, Variables);
        return _start is null ? _bounds[Index(variable, 0)] : _start[variable - 1] + (_last * _step![variable - 1]);
    }

    /// <summary>Determines whether a valuation of the counters is in the zone.</summary>
    /// <param name="values">The value of each counter, counter 1 first.</param>
    /// <returns><see langword="true"/> when every bound holds.</returns>
    internal bool Contains(long[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentOutOfRangeException.ThrowIfNotEqual(values.Length, Variables);

        if (_start is not null)
        {
            var t = Locate(values);
            return t >= 0 && t <= _last;
        }

        for (var i = 0; i < _size; i++)
        {
            for (var j = 0; j < _size; j++)
            {
                var bound = _bounds[Index(i, j)];
                if (bound != Infinity && ValueOf(values, i) - ValueOf(values, j) > bound)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Restricts a counter to at least a value.</summary>
    /// <param name="variable">The counter, from 1.</param>
    /// <param name="value">The lower bound.</param>
    /// <returns>The zone, <see langword="null"/> when it is empty.</returns>
    internal CounterZone? AtLeast(int variable, long value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(variable, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(variable, Variables);
        return _start is null ? Tighten(0, variable, -value) : ProgressionAtLeast(variable - 1, value);
    }

    /// <summary>Restricts a counter to at most a value.</summary>
    /// <param name="variable">The counter, from 1.</param>
    /// <param name="value">The upper bound.</param>
    /// <returns>The zone, <see langword="null"/> when it is empty.</returns>
    internal CounterZone? AtMost(int variable, long value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(variable, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(variable, Variables);
        return _start is null ? Tighten(variable, 0, value) : ProgressionAtMost(variable - 1, value);
    }

    /// <summary>Sets a counter to a value and forgets what it was.</summary>
    /// <param name="variable">The counter, from 1.</param>
    /// <param name="value">The new value.</param>
    /// <returns>The zone.</returns>
    internal CounterZone Assign(int variable, long value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(variable, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(variable, Variables);

        if (_start is not null)
        {
            var start = (long[])_start.Clone();
            var step = (long[])_step!.Clone();
            start[variable - 1] = value;
            step[variable - 1] = 0;
            return Progression(start, step, _last);
        }

        var next = (long[])_bounds.Clone();
        for (var j = 0; j < _size; j++)
        {
            if (j != variable)
            {
                next[Index(variable, j)] = Add(_bounds[Index(0, j)], value);
                next[Index(j, variable)] = Add(_bounds[Index(j, 0)], -value);
            }
        }

        next[Index(variable, variable)] = 0;
        return new(_size, next);
    }

    /// <summary>Adds one to a counter.</summary>
    /// <param name="variable">The counter, from 1.</param>
    /// <returns>The zone.</returns>
    internal CounterZone Increment(int variable)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(variable, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(variable, Variables);

        if (_start is not null)
        {
            var start = (long[])_start.Clone();
            start[variable - 1]++;
            return new(start, _step!, _last);
        }

        var next = (long[])_bounds.Clone();
        for (var j = 0; j < _size; j++)
        {
            if (j != variable)
            {
                next[Index(variable, j)] = Add(_bounds[Index(variable, j)], 1);
                next[Index(j, variable)] = Add(_bounds[Index(j, variable)], -1);
            }
        }

        return new(_size, next);
    }

    /// <summary>Determines whether every valuation of this zone is in another.</summary>
    /// <param name="other">The other zone with the same counters.</param>
    /// <returns><see langword="true"/> when this zone is contained.</returns>
    internal bool IsSubsetOf(CounterZone other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (_start is not null)
        {
            // A convex zone holds a progression when it holds its ends; a progression holds another on the same line.
            if (other._start is null)
            {
                return other.Contains(_start) && other.Contains(End());
            }

            var first = other.Locate(_start);
            return _step.AsSpan().SequenceEqual(other._step) && first >= 0 && first + _last <= other._last;
        }

        if (other._start is not null)
        {
            return TryPoint(out var point) && other.Contains(point);
        }

        for (var i = 0; i < _bounds.Length; i++)
        {
            if (_bounds[i] > other._bounds[i])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Computes the smallest zone that holds both.</summary>
    /// <param name="other">The other zone with the same counters.</param>
    /// <returns>The hull.</returns>
    internal CounterZone Hull(CounterZone other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (_start is not null || other._start is not null)
        {
            return Relaxed().Hull(other.Relaxed());
        }

        var next = new long[_bounds.Length];
        for (var i = 0; i < next.Length; i++)
        {
            next[i] = _bounds[i] > other._bounds[i] ? _bounds[i] : other._bounds[i];
        }

        return new(_size, next);
    }

    /// <summary>
    /// Widens this zone towards a newer one: a bound that the newer zone exceeds is given up, then every counter is kept
    /// between zero and its largest value. Repeated widening gives up each bound once, so it ends.
    /// </summary>
    /// <param name="newer">The zone that is not inside this one.</param>
    /// <param name="caps">The largest value of each counter, counter 1 first.</param>
    /// <returns>The widened zone.</returns>
    internal CounterZone Widen(CounterZone newer, long[] caps)
    {
        ArgumentNullException.ThrowIfNull(newer);
        ArgumentNullException.ThrowIfNull(caps);
        ArgumentOutOfRangeException.ThrowIfNotEqual(caps.Length, Variables);

        if (_start is not null || newer._start is not null)
        {
            return Relaxed().Widen(newer.Relaxed(), caps);
        }

        var next = new long[_bounds.Length];
        for (var i = 0; i < next.Length; i++)
        {
            next[i] = newer._bounds[i] <= _bounds[i] ? _bounds[i] : Infinity;
        }

        var closed = Close(_size, next);
        for (var v = 1; v < _size; v++)
        {
            // The zone holds this zone, so it is not empty and the bounds below always apply.
            closed = closed.Tighten(0, v, 0)!.Tighten(v, 0, caps[v - 1])!;
        }

        return closed;
    }

    private static List<CounterZone>? TryPeriod(long[][] values, long[] caps, int period)
    {
        // Every phase needs three points, so that its step is seen twice.
        if (values.Length < 3 * period)
        {
            return null;
        }

        var steps = new long[period][];
        for (var i = period; i < values.Length; i++)
        {
            var difference = new long[values[i].Length];
            for (var v = 0; v < difference.Length; v++)
            {
                difference[v] = values[i][v] - values[i - period][v];
                if (difference[v] < 0)
                {
                    return null;
                }
            }

            var phase = i % period;
            if (steps[phase] is null)
            {
                steps[phase] = difference;
            }
            else if (!steps[phase].AsSpan().SequenceEqual(difference))
            {
                return null;
            }
        }

        var found = new List<CounterZone>(period);
        for (var phase = 0; phase < period; phase++)
        {
            // A counter that adds to its value stops at its largest, which ends the loop; every other guard holds all along.
            var last = long.MaxValue;
            for (var v = 0; v < steps[phase].Length; v++)
            {
                if (steps[phase][v] > 0)
                {
                    last = Math.Min(last, (caps[v] - values[phase][v]) / steps[phase][v]);
                }
            }

            if (last < (values.Length - 1 - phase) / period)
            {
                return null;
            }

            found.Add(Progression(values[phase], steps[phase], last));
        }

        return found;
    }

    private static long Add(long left, long right) => left == Infinity || right == Infinity ? Infinity : left + right;

    private static long ValueOf(long[] values, int variable) => variable == 0 ? 0 : values[variable - 1];

    // Floyd and Warshall: the tightest bounds that follow from the others.
    private static CounterZone Close(int size, long[] bounds)
    {
        for (var k = 0; k < size; k++)
        {
            for (var i = 0; i < size; i++)
            {
                for (var j = 0; j < size; j++)
                {
                    var through = Add(bounds[(i * size) + k], bounds[(k * size) + j]);
                    if (through < bounds[(i * size) + j])
                    {
                        bounds[(i * size) + j] = through;
                    }
                }
            }
        }

        return new(size, bounds);
    }

    private long[] End()
    {
        var end = new long[_start!.Length];
        for (var v = 0; v < end.Length; v++)
        {
            end[v] = _start[v] + (_last * _step![v]);
        }

        return end;
    }

    // The zone itself when it is a difference bound, otherwise the smallest difference bound that holds the progression.
    private CounterZone Relaxed() => _start is null ? this : Point(_start).Hull(Point(End()));

    // The t for which the progression has these values, whether or not it goes that far; -1 when it never does.
    private long Locate(long[] values)
    {
        var t = -1L;
        for (var v = 0; v < values.Length; v++)
        {
            var difference = values[v] - _start![v];
            if (_step![v] == 0)
            {
                if (difference != 0)
                {
                    return -1;
                }
            }
            else
            {
                if (difference < 0 || difference % _step[v] != 0 || (t >= 0 && t != difference / _step[v]))
                {
                    return -1;
                }

                t = difference / _step[v];
            }
        }

        return t;
    }

    private CounterZone? ProgressionAtLeast(int index, long value)
    {
        if (value <= _start![index])
        {
            return this;
        }

        if (_step![index] == 0)
        {
            return null;
        }

        var first = (value - _start[index] + _step[index] - 1) / _step[index];
        return first > _last ? null : Slice(first, _last);
    }

    private CounterZone? ProgressionAtMost(int index, long value)
    {
        if (value < _start![index])
        {
            return null;
        }

        var last = _step![index] == 0 ? _last : Math.Min(_last, (value - _start[index]) / _step[index]);
        return last == _last ? this : Slice(0, last);
    }

    private CounterZone Slice(long first, long last)
    {
        var start = new long[_start!.Length];
        for (var v = 0; v < start.Length; v++)
        {
            start[v] = _start[v] + (first * _step![v]);
        }

        return Progression(start, _step!, last - first);
    }

    private int Index(int row, int column) => (row * _size) + column;

    // Adds the bound x(left) - x(right) <= bound to a closed zone and closes it again through the new bound only.
    private CounterZone? Tighten(int left, int right, long bound)
    {
        if (bound >= _bounds[Index(left, right)])
        {
            return this;
        }

        if (Add(_bounds[Index(right, left)], bound) < 0)
        {
            return null;
        }

        var next = (long[])_bounds.Clone();
        for (var i = 0; i < _size; i++)
        {
            for (var j = 0; j < _size; j++)
            {
                var through = Add(Add(_bounds[Index(i, left)], bound), _bounds[Index(right, j)]);
                if (through < next[Index(i, j)])
                {
                    next[Index(i, j)] = through;
                }
            }
        }

        return new(_size, next);
    }
}
