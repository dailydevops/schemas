namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>A set of characters: ranges, general categories, or the complement of both.</summary>
internal sealed class IxmlTerminal(bool isExclusion, int[] ranges, uint categories)
{
    /// <summary>Determines whether a code point is in the set.</summary>
    internal bool Matches(int point)
    {
        var inside = false;
        for (var i = 0; i < ranges.Length; i += 2)
        {
            if (point >= ranges[i] && point <= ranges[i + 1])
            {
                inside = true;
                break;
            }
        }

        if (!inside && categories != 0)
        {
            inside = ((categories >> (int)CodePoints.Category(point)) & 1) != 0;
        }

        return inside != isExclusion;
    }
}
