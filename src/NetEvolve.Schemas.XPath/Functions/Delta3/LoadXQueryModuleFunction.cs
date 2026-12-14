namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;

/// <summary>
/// <c>fn:load-xquery-module($module-uri as xs:string, $options as map(*)) as map(*)</c> (Functions and Operators 3.1, 14.8.2): loads an
/// XQuery library module. The package has no XQuery processor, so the function checks its arguments and then raises FOQM0006.
/// </summary>
/// <remarks>
/// Limitation: the option values (<c>xquery-version</c>, <c>location-hints</c>, <c>context-item</c>, <c>variables</c>,
/// <c>vendor-options</c>) are not type-checked, because no module is ever loaded; a malformed value gives FOQM0006 and not XPTY0004.
/// The XQuery package of the design proposal (#2292) replaces this function through its function-group registration.
/// </remarks>
internal sealed class LoadXQueryModuleFunction : Delta3Function
{
    private static readonly XPathErrorCode FOQM0001 = new("FOQM0001");
    private static readonly XPathErrorCode FOQM0006 = new("FOQM0006");

    /// <summary>Initializes a new instance of the <see cref="LoadXQueryModuleFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form.</param>
    public LoadXQueryModuleFunction(bool withOptions)
        : base("load-xquery-module", withOptions ? 2 : 1, withOptions ? 2 : 1, ParametersOf(withOptions)) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="XPathException">
    /// The options are no map (XPTY0004), the module URI is empty (FOQM0001), or no XQuery processor is available (FOQM0006).
    /// </exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (invocation.Arguments.Length > 1 && !XdmMap.TryRead(in invocation.Arguments[1], out _))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        throw invocation.Arguments[0].Count == 1
        && invocation.Arguments[0][0].TryGetString(out var uri)
        && uri is { Length: 0 }
            ? Failure(FOQM0001, "The module URI is a zero-length string.")
            : Failure(FOQM0006, "No XQuery processor is available.");
    }

    private static XPathException Failure(XPathErrorCode code, string message) =>
        new(new XPathDiagnostic(code, XPathErrorKind.Function, message, -1, 0));

    private static XPathParameterType[] ParametersOf(bool withOptions) =>
        withOptions ? [OneString, new(XPathItemType.Item, Occurrence.ExactlyOne)] : [OneString];
}
