namespace NetEvolve.Schemas.XPath.Functions.DateTime;

/// <summary>A component of a date and time value that <see cref="Xpath4ComponentFunction"/> reads.</summary>
internal enum DateTimeComponent
{
    /// <summary>The year.</summary>
    Year,

    /// <summary>The month.</summary>
    Month,

    /// <summary>The day.</summary>
    Day,

    /// <summary>The hours.</summary>
    Hours,

    /// <summary>The minutes.</summary>
    Minutes,

    /// <summary>The seconds.</summary>
    Seconds,

    /// <summary>The timezone.</summary>
    Timezone,
}
