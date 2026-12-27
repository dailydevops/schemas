namespace NetEvolve.Schemas.XPath.Evaluation.Axes;

/// <summary>How a node test of an element axis came about, which decides what it selects among JNodes.</summary>
internal enum XPathNameForm : byte
{
    /// <summary>A kind test or another test that selects no JNode by key: <c>element()</c>, <c>text()</c>.</summary>
    None = 0,

    /// <summary>A name test or wildcard of a step, other than an unprefixed name.</summary>
    Name = 1,

    /// <summary>A name written without a prefix, such as <c>child::k</c>.</summary>
    Unprefixed = 2,
}
