namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Dates;

using System;

/// <summary>The lexical formats of the EXSLT Dates and Times module, as flags so a function can name the formats it accepts.</summary>
[Flags]
internal enum ExsltDateKind
{
    /// <summary>No format.</summary>
    None = 0,

    /// <summary><c>xs:dateTime</c>.</summary>
    DateTime = 1,

    /// <summary><c>xs:date</c>.</summary>
    Date = 2,

    /// <summary><c>xs:time</c>.</summary>
    Time = 4,

    /// <summary><c>xs:gYearMonth</c>.</summary>
    YearMonth = 8,

    /// <summary><c>xs:gYear</c>.</summary>
    Year = 16,

    /// <summary><c>xs:gMonth</c>.</summary>
    Month = 32,

    /// <summary><c>xs:gMonthDay</c>.</summary>
    MonthDay = 64,

    /// <summary><c>xs:gDay</c>.</summary>
    Day = 128,
}
