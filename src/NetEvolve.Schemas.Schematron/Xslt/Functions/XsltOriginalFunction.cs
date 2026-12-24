namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The call <c>xsl:original(args)</c> in the body of an overriding function (XSLT 3.0 section 3.5.3.4, #2344): it runs the overridden
/// body of the function that is running, which the linker placed under the owner of the originals of the package. The arguments are
/// those of the call. Immutable and thread-safe.
/// </summary>
internal sealed class XsltOriginalFunction : XPathFunction
{
    private readonly string _owner;

    internal XsltOriginalFunction(int arity, string owner)
        : base(new XPathQName(XsltInstructionRegistry.Namespace, "original"), arity, arity, []) => _owner = owner;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (
            invocation.Context.Host.HostState is XsltFunctionHost host
            && host.Caller.Current is { } current
            && host.Table.TryGet(current.Name, MinArity, out var original, _owner)
        )
        {
            QueryFocus? focus =
                invocation.Arguments.Length < original.Arity ? XsltUserFunction.FocusOf(invocation.Context) : null;
            if (host.Caller.TryCall(original, invocation.Arguments, out var result, focus) == QueryStatus.Ok)
            {
                invocation.Result = result;
                return XPathEvaluationStatus.Ok;
            }

            var problem = host.Caller.GetProblem();
            host.Run.FailWith(in problem);
            invocation.Diagnostic = new XPathDiagnostic(
                new XPathErrorCode("FOER0000"),
                XPathErrorKind.Dynamic,
                problem.Message,
                -1,
                0
            );
            return XPathEvaluationStatus.Error;
        }

        invocation.Diagnostic = new XPathDiagnostic(
            new XPathErrorCode("XPST0017"),
            XPathErrorKind.Dynamic,
            "xsl:original is only available in a function that overrides a function of a used package.",
            -1,
            0
        );
        return XPathEvaluationStatus.Error;
    }
}
