namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:jtree</c> (Functions and Operators 4.0): a new root JNode whose value is the argument, whatever it is: a map, an array,
/// any other value, a JNode (which then becomes the value), or the empty sequence. The function is nondeterministic: each call returns a
/// new root with its own identity.
/// </summary>
internal sealed class JTreeFunction : Delta4Function
{
    /// <summary>Initializes a new instance of the <see cref="JTreeFunction"/> class.</summary>
    public JTreeFunction()
        : base("jtree", 1, 1, [Items]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var root = XPathJNode.Create(invocation.Arguments[0]);
        invocation.Result = XdmSequence.Create(XdmItem.FromJNode(in root));
        return XPathEvaluationStatus.Ok;
    }
}
