namespace NetEvolve.Schemas.XPath.Xdm.Nodes;

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The annotations that the nodes of constructed trees kept from their sources: under <c>declare construction preserve</c> an element
/// constructor that copies a node keeps its type annotation and typed value (XQuery 1.0, section 3.7.1.3). The map belongs to the
/// tree and holds a snapshot per copied element or attribute; a node without a snapshot is read from the annotation source of the context.
/// </summary>
internal sealed class CopiedAnnotationMap
{
    private static readonly ConditionalWeakTable<XmlTree, CopiedAnnotationMap> Trees = new();
    private static int _registered;

    private readonly Dictionary<int, Snapshot> _snapshots = [];

    /// <summary>Gets a value indicating whether any tree registered annotations, so that a context needs to look for them at all.</summary>
    internal static bool IsActive => Volatile.Read(ref _registered) != 0;

    /// <summary>Takes a snapshot of the annotation of a source node, or nothing when the node has no annotation beyond the untyped default.</summary>
    /// <param name="annotations">The annotation source that the context uses.</param>
    /// <param name="source">The node that is copied.</param>
    /// <param name="snapshot">The snapshot.</param>
    /// <returns><see langword="true"/> when the source node is annotated.</returns>
    internal static bool TrySnapshot(IXdmTypeAnnotationSource annotations, in XPathNode source, out Snapshot snapshot)
    {
        var type = annotations.GetTypeAnnotation(in source);
        var hasValues = annotations.TryGetTypedValues(in source, out var values);
        var nilled = annotations.IsNilled(in source);
        if (!hasValues && !nilled && type == source.TypeAnnotation)
        {
            snapshot = default;
            return false;
        }

        snapshot = new Snapshot(type, hasValues ? values : null, annotations.HasTypedValue(in source), nilled);
        return true;
    }

    /// <summary>Records the snapshot of a node of a finished tree.</summary>
    /// <param name="tree">The constructed tree.</param>
    /// <param name="index">The index of the node.</param>
    /// <param name="snapshot">The snapshot.</param>
    internal static void Record(XmlTree tree, int index, in Snapshot snapshot)
    {
        var map = Trees.GetValue(tree, static _ => new CopiedAnnotationMap());
        map._snapshots[index] = snapshot;
        Volatile.Write(ref _registered, 1);
    }

    /// <summary>Reads the snapshot of a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="snapshot">The snapshot.</param>
    /// <returns><see langword="true"/> when the node is a copy that kept an annotation.</returns>
    internal static bool TryGet(in XPathNode node, out Snapshot snapshot)
    {
        snapshot = default;
        return node.Tree is { } tree
            && Trees.TryGetValue(tree, out var map)
            && map._snapshots.TryGetValue(node.Node.Index, out snapshot);
    }

    /// <summary>The annotation of one copied node.</summary>
    /// <param name="Type">The type annotation.</param>
    /// <param name="Values">The typed value, <see langword="null"/> when the source did not supply one.</param>
    /// <param name="HasTypedValue">Whether the node has a typed value at all.</param>
    /// <param name="Nilled">The <c>nilled</c> property.</param>
    internal readonly record struct Snapshot(XdmTypeId Type, XdmSequence? Values, bool HasTypedValue, bool Nilled);
}
