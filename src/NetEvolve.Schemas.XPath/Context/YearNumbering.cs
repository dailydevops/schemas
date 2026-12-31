namespace NetEvolve.Schemas.XPath.Context;

using System;

/// <summary>
/// The year numbering of the expression that runs on the current thread: XPath 4.0 follows XML Schema 1.1, where a year 0 exists and -1 precedes it,
/// and XPath 3.1 and lower follow XML Schema 1.0, where there is no year 0 and -1 precedes 1 (#3566).
/// </summary>
/// <remarks>
/// It is the one setting of the run: <c>CompiledExpression</c> sets it for the run of an expression, the operators and functions read it through
/// <see cref="Xsd11"/>, a lazy sequence made under XML Schema 1.1 sets it again for each step of its enumeration, and a map takes
/// it when its first entry is put, because a map is created in many places and is read later outside the expression, and a key compared there must
/// keep the numbering that the map was built with.
/// </remarks>
internal static class YearNumbering
{
    [ThreadStatic]
    private static bool s_xsd11;

    /// <summary>Gets a value indicating whether the expression that runs on this thread numbers years by XML Schema 1.1.</summary>
    public static bool Xsd11 => s_xsd11;

    /// <summary>Sets the numbering for the run of an expression.</summary>
    /// <param name="xsd11">Whether the years are numbered by XML Schema 1.1.</param>
    /// <returns>The numbering to restore when the run ends.</returns>
    public static bool Enter(bool xsd11)
    {
        var outer = s_xsd11;
        s_xsd11 = xsd11;
        return outer;
    }

    /// <summary>Restores the numbering that <see cref="Enter"/> returned.</summary>
    /// <param name="outer">The numbering of the enclosing run.</param>
    public static void Leave(bool outer) => s_xsd11 = outer;
}
