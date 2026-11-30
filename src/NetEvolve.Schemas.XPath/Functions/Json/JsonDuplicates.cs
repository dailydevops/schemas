namespace NetEvolve.Schemas.XPath.Functions.Json;

/// <summary>The <c>duplicates</c> option of <c>fn:parse-json</c>: what happens to a key that an object repeats.</summary>
internal enum JsonDuplicates
{
    /// <summary>The first entry wins.</summary>
    UseFirst = 0,

    /// <summary>The last entry wins.</summary>
    UseLast = 1,

    /// <summary>A repeated key is FOJS0003.</summary>
    Reject = 2,

    /// <summary>Every entry stays (<c>fn:json-to-xml</c> only).</summary>
    Retain = 3,
}
