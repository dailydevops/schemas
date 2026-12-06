namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Signatures;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// The static signatures of the remaining built-in function families: the result type is the one of the Functions and Operators 3.1,
/// and a parameter type accepts every value the specification allows.
/// </summary>
public class RemainingSignatureTests
{
    private const XPathHostRequirements AllHostSlots = (XPathHostRequirements)(-1);

    private static readonly Dictionary<string, string> Namespaces = new(StringComparer.Ordinal)
    {
        ["fn"] = "http://www.w3.org/2005/xpath-functions",
        ["map"] = "http://www.w3.org/2005/xpath-functions/map",
        ["array"] = "http://www.w3.org/2005/xpath-functions/array",
        ["math"] = "http://www.w3.org/2005/xpath-functions/math",
        ["xs"] = "http://www.w3.org/2001/XMLSchema",
    };

    public static IEnumerable<string> Rows() => RemainingSpecSignatureTable.Rows;

    private static XPathFunction Resolve(string prefixed, int arity)
    {
        var parts = prefixed.Split(':');
        var name = new XPathQName(Namespaces[parts[0]], parts[1]);
        var statics = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V31).Build();
        if (FunctionCatalog.Default.Registry.TryResolve(statics, name, arity, AllHostSlots, out var function))
        {
            return function!;
        }

        throw new InvalidOperationException($"{prefixed}#{arity} is not in the catalog.");
    }

    private static bool Equivalent(SequenceTypeInfo a, SequenceTypeInfo b) => a.IsSubtypeOf(b) && b.IsSubtypeOf(a);

    // The function conversion rules atomize an argument, so a parameter that declares xs:anyAtomicType also accepts the items the specification names as item().
    private static bool Accepts(string specText, XPathParameterType declared)
    {
        var spec = DeclaredResultTypes.Bind(specText);
        var accepted = SequenceTypeInfo.FromParameter(declared);
        if (spec.IsSubtypeOf(accepted))
        {
            return true;
        }

        // Numeric promotion converts an integer, a decimal, or a float to a declared xs:double, so xs:double accepts xs:numeric.
        if (specText.StartsWith("xs:numeric", StringComparison.Ordinal))
        {
            return DeclaredResultTypes.Bind("xs:double" + specText["xs:numeric".Length..]).IsSubtypeOf(accepted);
        }

        if (!specText.StartsWith("item()", StringComparison.Ordinal))
        {
            return false;
        }

        var indicator = specText[^1];
        var atomized = DeclaredResultTypes.Bind(
            indicator is '?' or '*' or '+' ? $"xs:anyAtomicType{indicator}" : "xs:anyAtomicType"
        );
        return atomized.IsSubtypeOf(accepted);
    }

    [Test]
    [MethodDataSource(nameof(Rows))]
    public async Task Signature_ReportsTheResultTypeOfTheSpecification(string row, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(row);
        var cells = row.Split('|');
        var arity = int.Parse(cells[1], CultureInfo.InvariantCulture);

        var signature = NamedFunction.SignatureOf(Resolve(cells[0], arity), arity);

        await Assert.That(Equivalent(signature.Result, DeclaredResultTypes.Bind(cells[3]))).IsTrue();
    }

    [Test]
    [MethodDataSource(nameof(Rows))]
    public async Task Signature_ParameterTypesAcceptEveryValueOfTheSpecification(
        string row,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(row);
        var cells = row.Split('|');
        var arity = int.Parse(cells[1], CultureInfo.InvariantCulture);
        var function = Resolve(cells[0], arity);
        var parameters = cells[2].Length == 0 ? [] : cells[2].Split(';');

        await Assert.That(parameters.Length).IsEqualTo(arity);
        for (var i = 0; i < parameters.Length; i++)
        {
            await Assert.That(Accepts(parameters[i], function.ParameterTypeAt(i))).IsTrue();
        }
    }

    [Test]
    public async Task AHostFunction_ContributesItsDeclaredParameterTypes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var host = new TypedHost();
        var statics = XPathStaticContext.Default.ToBuilder().WithFunction(host).Build();
        _ = FunctionCatalog.Default.Registry.TryResolve(statics, host.Name, 1, AllHostSlots, out var function);
        var signature = NamedFunction.SignatureOf(function!, 1);

        await Assert.That(Equivalent(signature.Parameter(0), DeclaredResultTypes.Bind("xs:string?"))).IsTrue();
    }

    private sealed class TypedHost : XPathHostFunction
    {
        public TypedHost()
            : base(new XPathQName("urn:test", "typed"), 1, 1) { }

        public override IReadOnlyList<XPathHostParameter> DeclaredParameters =>
            [new XPathHostParameter("s", XPathHostItemType.String, XPathHostOccurrence.ZeroOrOne)];

        public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation) => XPathEvaluationStatus.Ok;
    }
}
