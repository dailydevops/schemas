namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>fn:void</c> (Functions and Operators 4.0, 2.1.17): absorbs its argument and returns the empty sequence. The argument is already
/// evaluated when the function runs, which the draft leaves implementation-dependent.
/// </summary>
internal sealed class VoidFunction : Xpath4SequenceFunction
{
    /// <summary>Initializes a new instance of the <see cref="VoidFunction"/> class.</summary>
    public VoidFunction()
        : base("void", 0, 1, [Items]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation) => XPathEvaluationStatus.Ok;
}
