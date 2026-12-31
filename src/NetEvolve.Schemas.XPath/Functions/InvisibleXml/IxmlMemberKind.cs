namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System.Collections.Generic;

/// <summary>The kind of a member of a character set.</summary>
internal enum IxmlMemberKind
{
    /// <summary>Every character of a string.</summary>
    String,

    /// <summary>One character, spelled in hexadecimal.</summary>
    Hex,

    /// <summary>A range of characters.</summary>
    Range,

    /// <summary>A Unicode general category.</summary>
    Class,
}
