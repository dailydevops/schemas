namespace NetEvolve.Schemas.XPath.Functions.SchemaValidation;

using System;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:xsd-validator($options as map(*)? := {}) as fn((document-node(*) | element() | attribute())?) as fn:validation-result-record?</c> (Functions
/// and Operators 4.0): assembles a schema from the options and returns a function item of arity one that validates a node against it. It exists in XPath 4.0 only.
/// </summary>
/// <remarks>
/// <para>
/// The validator of the host (<see cref="XPathHostSlots.DocumentValidator"/>) assembles the schema, so the function needs one that is an
/// <see cref="IXPathSchemaAssemblingValidator"/>; without it the call is FODC0009. The validator is also the imported schema of the query
/// (<c>use-imported-schema</c>). The options are read and checked first (XPTY0004, and FODC0009 for an <c>xsd-version</c> other than 1.0 and 1.1); a schema
/// that cannot be assembled is FODC0015. The schema is assembled once per call, and every call of the returned function reuses it.
/// </para>
/// <para>
/// Limitations: an attribute node as the operand is FODC0009 (the validator assesses documents and elements; tracked separately). <c>target-namespace</c>
/// matches the namespaces of the imported schema only. The error details carry <c>message</c>, <c>rule</c> (when a constraint name is known) and
/// <c>location</c>; the fields <c>node</c> and <c>error-node</c> are left out, which the draft permits. The result is an ordinary map with the three fields of
/// the record type, which carries no record label. An unknown value of an enumerated option is XPTY0004.
/// </para>
/// </remarks>
internal sealed class XsdValidatorFunction : Delta4Function
{
    private readonly string? _staticBaseUri;

    /// <summary>Initializes a new instance of the <see cref="XsdValidatorFunction"/> class.</summary>
    /// <param name="staticBaseUri">The static base URI, <see langword="null"/> for none.</param>
    public XsdValidatorFunction(StaticBase staticBaseUri = default)
        : base("xsd-validator", 0, 1, [new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)]) =>
        _staticBaseUri = staticBaseUri.Text;

    /// <inheritdoc />
    /// <exception cref="XPathException">An option is invalid (XPTY0004), unsupported (FODC0009), or the host cannot validate (FODC0009), or no schema can be assembled (FODC0015).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = XsdValidatorOptionReader.Read(
            invocation.Arguments.Length > 0 ? invocation.Arguments[0] : XdmSequence.Empty,
            _staticBaseUri,
            invocation.Context,
            out var resolver
        );
        if (invocation.Context.Host.DocumentValidator is not IXPathSchemaAssemblingValidator validator)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FODC0009);
        }

        var assembled = validator.Assemble(options, resolver, invocation.Context.CancellationToken)
            ?? throw XPathErrors.Exception(XPathErrorCodes.FODC0015);
        invocation.Result = XdmSequence.Create(
            XdmItem.FromFunction(
                new XsdValidationFunction(assembled, options.ReturnTypedNode, options.ReturnErrorDetails)
            )
        );
        return XPathEvaluationStatus.Ok;
    }
}
