namespace NetEvolve.Schemas.XPath.Interop;

using System;
using System.Runtime.CompilerServices;
using System.Xml;
using NetEvolve.Schemas.Xml.Contracts;
using XmlNameTable = System.Xml.XmlNameTable;

/// <summary>
/// The base class library name table of one tree, shared by every navigator over it, so that a consumer that atomizes a name through
/// <see cref="XPathTreeNavigator.NameTable"/> and compares by reference finds the instance the navigator returns.
/// </summary>
/// <remarks>The tree is thread safe, so the table is too: every call, including those of consumers, runs under one lock.</remarks>
internal sealed class NavigatorNames
{
    private static readonly ConditionalWeakTable<XmlTree, NavigatorNames> Tables = new();

    private NavigatorNames() { }

    /// <summary>Gets the thread safe table.</summary>
    internal XmlNameTable Table { get; } = new SynchronizedNameTable();

    /// <summary>Gets the holder of a tree, creating it on first use.</summary>
    /// <param name="tree">The tree.</param>
    /// <returns>The holder.</returns>
    internal static NavigatorNames For(XmlTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        return Tables.GetValue(tree, static _ => new NavigatorNames());
    }

    /// <summary>Adds a string to the table, or finds the instance that is there.</summary>
    /// <param name="value">The string.</param>
    /// <returns>The atomized instance.</returns>
    internal string Atomize(string value) => value.Length == 0 ? string.Empty : Table.Add(value);

    /// <summary>A <see cref="NameTable"/> whose members are serialized, as the class itself is not safe for concurrent use.</summary>
    private sealed class SynchronizedNameTable : XmlNameTable
    {
        private readonly NameTable _inner = new();

        public override string? Get(string array)
        {
            lock (_inner)
            {
                return _inner.Get(array);
            }
        }

        public override string? Get(char[] array, int offset, int length)
        {
            lock (_inner)
            {
                return _inner.Get(array, offset, length);
            }
        }

        public override string Add(string array)
        {
            lock (_inner)
            {
                return _inner.Add(array);
            }
        }

        public override string Add(char[] array, int offset, int length)
        {
            lock (_inner)
            {
                return _inner.Add(array, offset, length);
            }
        }
    }
}
