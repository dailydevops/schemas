namespace NetEvolve.Schemas.XPath.Functions.DateTime;

using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:unix-dateTime($value as xs:integer? := 0) as xs:dateTimeStamp</c>: the instant that lies <c>$value</c> milliseconds after
/// <c>1970-01-01T00:00:00Z</c>, in UTC; the empty sequence is the epoch, and a negative value is an instant before it.
/// </summary>
/// <remarks>The result is that of <c>xs:dateTime('1970-01-01T00:00:00Z') + $value * seconds(0.001)</c>: a value beyond the range of a duration or of the years of the library is FODT0001.</remarks>
internal sealed class UnixDateTimeFunction : Xpath4DateTimeFunction
{
    private const int MillisecondScale = 3;

    private static readonly XdmItem Epoch = XdmItem.FromDateTime(
        XsdDateTime.Create(XsdDateTimeKind.DateTime, 1970, 1, 1, 0, 0, XsdDecimal.Zero, 0)
    );

    private static readonly XdmTypeId DateTimeStamp = XdmTypes.Get("dateTimeStamp");

    /// <summary>Initializes a new instance of the <see cref="UnixDateTimeFunction"/> class.</summary>
    public UnixDateTimeFunction()
        : base("unix-dateTime", 0, 1, [new XPathParameterType(XPathItemType.Integer, Occurrence.ZeroOrOne)]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var milliseconds = BigInteger.Zero;
        if (invocation.Arguments.Length > 0 && !invocation.Arguments[0].IsEmpty)
        {
            _ = invocation.Arguments[0][0].TryGetBigInteger(out milliseconds);
        }

        var seconds = TemporalRange.CheckSeconds(
            new XsdDecimal(milliseconds, MillisecondScale),
            XPathErrorCodes.FODT0001
        );
        var shift = XdmItem.FromDuration(new XsdDuration(0, seconds), DurationKind.DayTime);
        invocation.Result = XdmSequence.Create(
            TemporalArithmetic.AddToMoment(in Epoch, in shift).WithTypeId(DateTimeStamp)
        );
        return XPathEvaluationStatus.Ok;
    }
}
