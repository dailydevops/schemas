namespace NetEvolve.Schemas.XPath.Functions.Binding;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary>
/// Puts a function of the public contract on the one call path. A function that declares no parameter types
/// (<see cref="XPathHostFunction.ParameterTypes"/>) gets <c>item()*</c> for every parameter and receives its arguments as evaluated; a
/// declared type list is bound against the static context and the function conversion rules apply (#586).
/// </summary>
internal sealed class HostFunctionAdapter : XPathFunction
{
    private readonly XPathHostFunction _host;

    /// <summary>Initializes a new instance of the <see cref="HostFunctionAdapter"/> class.</summary>
    /// <param name="host">The function of the public contract.</param>
    /// <param name="context">The static context that resolves the prefixes of the declared parameter types.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The declared parameter types are more than the maximum arity or fewer than the minimum arity.</exception>
    /// <exception cref="Errors.XPathException">A declared type is not a valid sequence type (XPST0003), names an unbound prefix (XPST0081), or an unknown type (XPST0051).</exception>
    public HostFunctionAdapter(XPathHostFunction host, XPathStaticContext context)
        : base(Check(host).Name, host.MinArity, host.MaxArity, Bind(host, context)) => _host = host;

    /// <inheritdoc />
    public override XPathVersionMask Versions => _host.Versions;

    /// <inheritdoc />
    public override XPathHostRequirements HostRequirements => _host.HostRequirements;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation) => _host.Invoke(ref invocation);

    private static XPathParameterType[] Bind(XPathHostFunction host, XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var declared = host.ParameterTypes ?? Array.Empty<string>();
        if (declared.Count > 0 && (declared.Count < host.MinArity || declared.Count > host.MaxArity))
        {
            throw new InvalidOperationException(
                $"The host function '{host.Name.LocalName}' declares {declared.Count} parameter types for the arity range {host.MinArity} to {host.MaxArity}."
            );
        }

        var bound = new XPathParameterType[declared.Count];
        for (var i = 0; i < bound.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(declared[i]);

            var syntax = XPathParser.ParseSequenceType(declared[i].AsSpan(), context.Version);
            bound[i] = XPathParameterType.FromSequenceType(syntax, context);
        }

        return bound;
    }

    private static XPathHostFunction Check(XPathHostFunction host)
    {
        ArgumentNullException.ThrowIfNull(host);

        return host;
    }
}
