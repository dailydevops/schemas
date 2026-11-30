namespace NetEvolve.Schemas.XPath.Tests.Unit.Api;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A call with zero to six arguments, nested calls, and errors inside an argument or the function give the same result however the
/// arguments are held: up to four in a buffer in the frame of the call on the modern targets, more in a cached array.
/// </summary>
public class CallNodeArgumentBufferTests
{
    private static string Run(string expression)
    {
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromString("ab"));
        try
        {
            return SequencesHarness.Show(XPathExpression.Compile(expression).Evaluate(context));
        }
        catch (XPathException failure)
        {
            return "error:" + failure.Diagnostic.Code;
        }
    }

    [Test]
    [Arguments("true()", "boolean:true")]
    [Arguments("string-length(.)", "integer:2")]
    [Arguments("concat(., 'x')", "string:abx")]
    [Arguments("substring('abcdef', 2, 3)", "string:bcd")]
    [Arguments("concat(., 'x', 'y', 'z')", "string:abxyz")]
    [Arguments("concat(., 'x', 'y', 'z', 'w')", "string:abxyzw")]
    [Arguments("concat(., '1', '2', '3', '4', '5')", "string:ab12345")]
    [Arguments("concat('a', concat('b', concat('c', concat('d', 'e', 'f'), 'g'), 'h'), 'i')", "string:abcdefghi")]
    [Arguments("concat(substring(., 1, 1), substring(., 2, 1), string-length(.))", "string:ab2")]
    [Arguments("translate(., 'ab', 'AB')", "string:AB")]
    [Arguments("concat(., 'x', error())", "error:FOER0000")]
    [Arguments("concat(., 'x', 'y', 'z', 'w', error())", "error:FOER0000")]
    [Arguments("substring(., 1, 'x')", "error:XPTY0004")]
    [Arguments("string-length(1, 2)", "error:XPST0017")]
    public async Task Evaluate_CallsWithZeroToSixArguments_GiveTheSameResult(string expression, string expected)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(expected);

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task Evaluate_AfterAnErrorInAnArgument_LeavesNoStateBehind()
    {
        _ = Run("concat(., 'x', error())");
        _ = Run("concat(., 'x', 'y', 'z', 'w', error())");

        await Assert.That(Run("concat(., 'x', 'y')")).IsEqualTo("string:abxy");
        await Assert.That(Run("concat(., 'x', 'y', 'z', 'w', 'v')")).IsEqualTo("string:abxyzwv");
    }
}
