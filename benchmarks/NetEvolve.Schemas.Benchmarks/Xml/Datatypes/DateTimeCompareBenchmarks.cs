namespace NetEvolve.Schemas.Benchmarks.Xml.Datatypes;

using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Ordering;

/// <summary>
/// Orders date and dateTime values on the timeline. There is no <c>System.Xml</c> counterpart for the full value space, so
/// the recorded values gate regressions (limitation).
/// </summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class DateTimeCompareBenchmarks
#pragma warning restore CA1515
{
    private XsdDateTime _dateA;
    private XsdDateTime _dateB;
    private XsdDateTime _zonedA;
    private XsdDateTime _zonedB;
    private XsdDateTime _zoneless;

    /// <summary>Gets or sets the input set: <c>Short</c>, <c>Typical</c>, or <c>Long</c> (length of the fraction).</summary>
    [Params(DatatypeBenchmarkInput.Short, DatatypeBenchmarkInput.Typical, DatatypeBenchmarkInput.Long)]
    public string Size { get; set; } = DatatypeBenchmarkInput.Short;

    /// <summary>Prepares the values.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var fraction = Size switch
        {
            DatatypeBenchmarkInput.Short => "",
            DatatypeBenchmarkInput.Typical => ".5",
            _ => ".1234567",
        };
        _dateA = Parse("2024-03-15", XsdDateTimeKind.Date);
        _dateB = Parse("2024-11-02", XsdDateTimeKind.Date);
        _zonedA = Parse($"2024-03-15T10:20:30{fraction}+01:00", XsdDateTimeKind.DateTime);
        _zonedB = Parse($"2024-03-15T12:20:30{fraction}Z", XsdDateTimeKind.DateTime);
        _zoneless = Parse($"2024-03-15T10:20:30{fraction}", XsdDateTimeKind.DateTime);
    }

    private static XsdDateTime Parse(string lexical, XsdDateTimeKind kind) =>
        XsdDateTime.Parse(lexical.AsSpan(), kind, XsdVersion.V11).Value;

    /// <summary>Compares two <c>xs:date</c> values without a timezone.</summary>
    /// <returns>The order.</returns>
    [Benchmark]
    public XsdOrder CompareDate() => DateTimeTimeline.Compare(in _dateA, in _dateB);

    /// <summary>Compares two <c>xs:dateTime</c> values with a timezone and a fraction.</summary>
    /// <returns>The order.</returns>
    [Benchmark]
    public XsdOrder CompareDateTimeZoned() => DateTimeTimeline.Compare(in _zonedA, in _zonedB);

    /// <summary>Compares a value with a timezone against one without.</summary>
    /// <returns>The order.</returns>
    [Benchmark]
    public XsdOrder CompareDateTimeMixed() => DateTimeTimeline.Compare(in _zonedA, in _zoneless);
}
