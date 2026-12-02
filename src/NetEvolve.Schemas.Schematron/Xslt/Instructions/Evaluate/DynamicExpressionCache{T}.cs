namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;

using System;
using System.Collections.Generic;

/// <summary>
/// A bounded, thread-safe, least-recently-used cache of the expressions that <c>xsl:evaluate</c> compiled at run time (issue #22).
/// Compilation runs inside the lock, so one expression text is compiled once; the bound keeps data-driven input from growing it.
/// </summary>
/// <typeparam name="T">The compiled value.</typeparam>
internal sealed class DynamicExpressionCache<T>
    where T : class
{
    private readonly object _gate = new();
    private readonly int _capacity;
    private readonly Dictionary<string, LinkedListNode<KeyValuePair<string, T>>> _map = new(StringComparer.Ordinal);
    private readonly LinkedList<KeyValuePair<string, T>> _order = new();

    internal DynamicExpressionCache(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        _capacity = capacity;
    }

    internal int Count
    {
        get
        {
            lock (_gate)
            {
                return _map.Count;
            }
        }
    }

    internal bool Contains(string key)
    {
        ArgumentNullException.ThrowIfNull(key);

        lock (_gate)
        {
            return _map.ContainsKey(key);
        }
    }

    /// <summary>Returns the cached value of a key, or creates, stores, and returns it, dropping the least recently used entry beyond the capacity.</summary>
    /// <param name="key">The key.</param>
    /// <param name="create">Creates the value of a missing key.</param>
    /// <returns>The value.</returns>
    internal T GetOrAdd(string key, Func<string, T> create)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(create);

        lock (_gate)
        {
            if (_map.TryGetValue(key, out var found))
            {
                _order.Remove(found);
                _order.AddFirst(found);
                return found.Value.Value;
            }

            var value = create(key);
            _map[key] = _order.AddFirst(new KeyValuePair<string, T>(key, value));
            if (_map.Count > _capacity)
            {
                var oldest = _order.Last!;
                _order.RemoveLast();
                _ = _map.Remove(oldest.Value.Key);
            }

            return value;
        }
    }
}
