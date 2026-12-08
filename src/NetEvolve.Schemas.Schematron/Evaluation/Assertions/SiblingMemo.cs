namespace NetEvolve.Schemas.Schematron.Evaluation.Assertions;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;

/// <summary>The last counted sibling per path depth, so that the next path under the same parent continues its count (one run).</summary>
internal sealed class SiblingMemo
{
    private readonly List<Entry> _entries = [];

    internal bool TryGet(int depth, XmlNode parent, XmlNode node, out XmlNode last, out int count)
    {
        if (depth < _entries.Count)
        {
            var entry = _entries[depth];
            if (
                entry.Parent == parent
                && entry.Last.Kind == node.Kind
                && (
                    node.Kind is not (XmlNodeKind.Element or XmlNodeKind.ProcessingInstruction)
                    || (
                        entry.Last.Name.Local == node.Name.Local
                        && entry.Last.Name.NamespaceUri == node.Name.NamespaceUri
                    )
                )
            )
            {
                last = entry.Last;
                count = entry.Count;
                return true;
            }
        }

        last = default;
        count = 0;
        return false;
    }

    internal void Set(int depth, XmlNode parent, XmlNode node, int count)
    {
        while (_entries.Count <= depth)
        {
            _entries.Add(default);
        }

        _entries[depth] = new Entry(parent, node, count);
    }

    private readonly struct Entry
    {
        internal Entry(XmlNode parent, XmlNode last, int count)
        {
            Parent = parent;
            Last = last;
            Count = count;
        }

        internal XmlNode Parent { get; }

        internal XmlNode Last { get; }

        internal int Count { get; }
    }
}
