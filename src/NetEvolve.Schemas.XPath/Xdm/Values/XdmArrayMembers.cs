namespace NetEvolve.Schemas.XPath.Xdm.Values;

using NetEvolve.Schemas.XPath.Xdm.Arrays;

/// <summary>Reads the members of an array item for the hosts of the XPath code, so that they need no access to the array type itself.</summary>
internal static class XdmArrayMembers
{
    /// <summary>Reads the members of a sequence that is exactly one array.</summary>
    /// <param name="value">The sequence.</param>
    /// <param name="members">The members, one sequence each, when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the sequence is one array.</returns>
    internal static bool TryRead(in XdmSequence value, out XdmSequence[] members)
    {
        members = [];
        if (value.Count != 1 || !XdmArray.TryGet(value[0], out var array) || array is null)
        {
            return false;
        }

        members = new XdmSequence[array.Size];
        for (var i = 0; i < members.Length; i++)
        {
            members[i] = array[i];
        }

        return true;
    }
}
