namespace NetEvolve.Schemas.Schematron.Tests.Integration.Goldens.Scapval;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The host side of <c>java:isEqualOrSuperset</c>, the Java extension function of the SCAPVal Saxon setup (#1371). It lives in the
/// test code only: the rule sets build when the caller registers it, and the library ships no such function.
/// </summary>
/// <remarks>
/// A test-side approximation of the CPE name comparison: a name is a superset of another when it is equal to it or is the same name
/// without its trailing components. The build of the rule sets does not depend on the result.
/// </remarks>
internal sealed class IsEqualOrSupersetFunction()
    : XPathHostFunction(new XPathQName("java:gov.nist.secauto.scap.validation.schematron", "isEqualOrSuperset"), 2, 2)
{
    public const string Prefix = "java";

    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var general = Text(invocation.Arguments[0]);
        var specific = Text(invocation.Arguments[1]);
        invocation.Result = XdmSequence.Create(
            XdmItem.FromBoolean(
                string.Equals(general, specific, StringComparison.OrdinalIgnoreCase)
                    || specific.StartsWith($"{general}:", StringComparison.OrdinalIgnoreCase)
            )
        );
        return XPathEvaluationStatus.Ok;
    }

    private static string Text(XdmSequence sequence)
    {
        if (sequence.Count == 0)
        {
            return string.Empty;
        }

        var item = sequence[0];
        return item.TryGetNode(out var node) ? node.Node.StringValue
            : item.TryGetString(out var value) ? value ?? string.Empty
            : string.Empty;
    }
}
