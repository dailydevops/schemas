namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The current merge group and the current merge key of one group of <c>xsl:merge</c> (XSLT 3.0 section 15.6): all items of the group in
/// merge order, the items by the name of their merge source, and the key. It lives on the function caller of the run while the merge
/// action runs and is read by <c>current-merge-group</c> and <c>current-merge-key</c>.
/// </summary>
internal sealed class XsltMergeState
{
    private readonly string?[] _names;
    private readonly XdmSequence[] _bySource;

    internal XsltMergeState(XdmSequence group, string?[] names, XdmSequence[] bySource, XdmSequence key)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(bySource);

        Group = group;
        Key = key;
        _names = names;
        _bySource = bySource;
    }

    /// <summary>Gets the items of the group from every merge source.</summary>
    internal XdmSequence Group { get; }

    /// <summary>Gets the merge key of the group: one atomic value per merge key, the empty ones left out.</summary>
    internal XdmSequence Key { get; }

    /// <summary>Gets the items of the group that came from the merge source of a name.</summary>
    /// <param name="name">The name of the merge source.</param>
    /// <param name="group">The items, in merge order.</param>
    /// <returns><see langword="false"/> when no merge source has the name.</returns>
    internal bool TryGetSource(string name, out XdmSequence group)
    {
        for (var i = 0; i < _names.Length; i++)
        {
            if (string.Equals(_names[i], name, StringComparison.Ordinal))
            {
                group = _bySource[i];
                return true;
            }
        }

        group = XdmSequence.Empty;
        return false;
    }
}
