namespace NetEvolve.Schemas.XQuery.Registration;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XQuery.Api;

/// <summary>
/// The registry of one extension kind. A feature file stages its registration, usually from a module initializer, and the registry applies
/// the staged registrations on the first read, so a feature adds a file and no line in a shared one. Thread-safe.
/// </summary>
/// <typeparam name="T">The extension kind.</typeparam>
/// <remarks>
/// The items are ordered by priority, lowest first, and then by the full name of their type, so the order does not depend on which
/// module initializer ran first. A registration staged after the first read is applied by the next read and raises <see cref="Version"/>.
/// </remarks>
internal sealed class StagedRegistry<T>
{
    private readonly object _gate = new();
    private readonly List<Action<Builder>> _pending = [];
    private readonly List<Entry> _entries = [];
    private IReadOnlyList<T> _items = [];
    private IReadOnlyList<T> _items10 = [];
    private int _version;

    /// <summary>Gets the items in order, with every staged registration applied.</summary>
    public IReadOnlyList<T> Items
    {
        get
        {
            lock (_gate)
            {
                Apply();
                return _items;
            }
        }
    }

    /// <summary>Gets the items that apply to a language level, in order, with every staged registration applied.</summary>
    /// <param name="level">The language level.</param>
    /// <returns>The items whose lowest level is not above <paramref name="level"/>.</returns>
    public IReadOnlyList<T> For(XQueryVersion level)
    {
        lock (_gate)
        {
            Apply();
            return level == XQueryVersion.V10 ? _items10 : _items;
        }
    }

    /// <summary>Gets a number that grows each time staged registrations were applied; a cache of something built from the items compares it.</summary>
    public int Version
    {
        get
        {
            lock (_gate)
            {
                Apply();
                return _version;
            }
        }
    }

    /// <summary>Stages a registration; it runs on the next read.</summary>
    /// <param name="register">The registration.</param>
    /// <exception cref="ArgumentNullException"><paramref name="register"/> is <see langword="null"/>.</exception>
    public void Stage(Action<Builder> register)
    {
        ArgumentNullException.ThrowIfNull(register);

        lock (_gate)
        {
            _pending.Add(register);
        }
    }

    private void Apply()
    {
        if (_pending.Count == 0)
        {
            return;
        }

        var builder = new Builder(_entries);
        foreach (var register in _pending)
        {
            register(builder);
        }

        _pending.Clear();
        _entries.Sort(Compare);
        var items = new T[_entries.Count];
        var items10 = new List<T>(items.Length);
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = _entries[i].Item;
            if (_entries[i].Since == XQueryVersion.V10)
            {
                items10.Add(items[i]);
            }
        }

        _items = items;
        _items10 = items10.ToArray();
        _version++;
    }

    private static int Compare(Entry left, Entry right)
    {
        var byPriority = left.Priority.CompareTo(right.Priority);
        if (byPriority != 0)
        {
            return byPriority;
        }

        var byType = string.CompareOrdinal(left.Item?.GetType().FullName, right.Item?.GetType().FullName);
        return byType != 0 ? byType : left.Sequence.CompareTo(right.Sequence);
    }

    internal readonly struct Entry
    {
        public Entry(T item, int priority, int sequence, XQueryVersion since)
        {
            Since = since;
            Item = item;
            Priority = priority;
            Sequence = sequence;
        }

        public T Item { get; }

        public int Priority { get; }

        public int Sequence { get; }

        public XQueryVersion Since { get; }
    }

    /// <summary>Collects the items of one registration.</summary>
    public sealed class Builder
    {
        private readonly List<Entry> _entries;

        internal Builder(List<Entry> entries) => _entries = entries;

        /// <summary>Adds an item.</summary>
        /// <param name="item">The item.</param>
        /// <param name="priority">The priority; lower runs first, the default is 0.</param>
        /// <param name="since">The lowest language level the item applies to; the default is XQuery 1.0.</param>
        /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
        public void Add(T item, int priority = 0, XQueryVersion since = XQueryVersion.V10)
        {
            ArgumentNullException.ThrowIfNull(item);

            _entries.Add(new Entry(item, priority, _entries.Count, since));
        }
    }
}
