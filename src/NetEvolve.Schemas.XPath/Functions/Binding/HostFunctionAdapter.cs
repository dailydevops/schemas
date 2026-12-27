namespace NetEvolve.Schemas.XPath.Functions.Binding;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// Puts a function of the public contract on the one call path. A function that declares no parameters
/// (<see cref="XPathHostFunction.DeclaredParameters"/>) gets <c>item()*</c> for every parameter and receives its arguments as evaluated; a
/// declared list makes the function conversion rules apply (#586).
/// </summary>
internal sealed class HostFunctionAdapter : XPathFunction
{
    private readonly XPathHostFunction _host;

    /// <summary>Initializes a new instance of the <see cref="HostFunctionAdapter"/> class.</summary>
    /// <param name="host">The function of the public contract.</param>
    /// <exception cref="ArgumentNullException"><paramref name="host"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The declared parameters are more than the maximum arity or fewer than the minimum arity.</exception>
    public HostFunctionAdapter(XPathHostFunction host)
        : base(Check(host).Name, host.MinArity, host.MaxArity, Bind(host))
    {
        _host = host;
        if (host.DeclaredResultType is { } result)
        {
            DeclareResult(
                host.MinArity,
                host.MaxArity,
                SequenceTypeInfo.FromParameter(
                    new XPathParameterType((XPathItemType)result.ItemType, (Occurrence)result.Occurrence)
                )
            );
        }
    }

    /// <inheritdoc />
    public override XPathVersionMask Versions => _host.Versions;

    /// <inheritdoc />
    internal override bool IsRecordConstructor => _host is XPathFunction { IsRecordConstructor: true };

    /// <inheritdoc />
    public override XPathHostRequirements HostRequirements => _host.HostRequirements;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation) => _host.Invoke(ref invocation);

    private static XPathParameterType[] Bind(XPathHostFunction host)
    {
        var declared = host.DeclaredParameters ?? [];
        if (declared.Count > 0 && (declared.Count < host.MinArity || declared.Count > host.MaxArity))
        {
            throw new InvalidOperationException(
                $"The host function '{host.Name.LocalName}' declares {declared.Count} parameters for the arity range {host.MinArity} to {host.MaxArity}."
            );
        }

        var bound = new XPathParameterType[declared.Count];
        for (var i = 0; i < bound.Length; i++)
        {
            // The public enumerations share their values with the internal ones; a test pins that.
            bound[i] = new XPathParameterType((XPathItemType)declared[i].ItemType, (Occurrence)declared[i].Occurrence);
        }

        return bound;
    }

    private static XPathHostFunction Check(XPathHostFunction host)
    {
        ArgumentNullException.ThrowIfNull(host);

        return host;
    }
}
