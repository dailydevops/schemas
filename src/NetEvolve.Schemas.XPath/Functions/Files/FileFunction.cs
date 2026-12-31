namespace NetEvolve.Schemas.XPath.Functions.Files;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A function of the EXPath File Module 4.0 (<c>http://expath.org/ns/file</c>): available in XPath 4.0 only, and denied before anything else when the
/// host has set no <see cref="XPathEvaluationContext.FileAccess"/>. The constant folding of the optimizer rewrites operators and constructor functions
/// over literals only and leaves every other function call to the evaluation (<c>ConstantFolding</c>), so each call reads or writes the file system
/// again; a test pins this down (<c>Functions_AreNotFolded_EachCallReadsTheFileSystemAgain</c>).
/// </summary>
internal sealed class FileFunction : XPathFunction
{
    private readonly FileImplementation _implementation;

    /// <summary>Initializes a new instance of the <see cref="FileFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="minArity">The number of required parameters.</param>
    /// <param name="parameters">The parameters in order; the optional ones follow the required ones.</param>
    /// <param name="implementation">The body.</param>
    public FileFunction(
        string localName,
        int minArity,
        IReadOnlyList<XPathParameterType> parameters,
        FileImplementation implementation
    )
        : base(new XPathQName(FileErrors.Namespace, localName), minArity, parameters.Count, parameters)
    {
        ArgumentNullException.ThrowIfNull(implementation);

        _implementation = implementation;
    }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var context = invocation.Context;
        var policy = context.FileAccess ?? throw FileErrors.Denied("the host has not enabled file system access.");
        context.Charge(1);
        invocation.Result = _implementation(context, policy, invocation.Arguments);
        return XPathEvaluationStatus.Ok;
    }
}
