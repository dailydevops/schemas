namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Signatures;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// The static signatures of the built-in functions of the string, numeric, boolean, sequence, node, QName, and date/time families:
/// the result type is the one of the Functions and Operators 3.1, a parameter type accepts every value the specification allows, and
/// a function without a declaration keeps the pessimistic result <c>item()*</c>.
/// </summary>
public class BuiltInSignatureTests
{
    private const string FnNamespace = "http://www.w3.org/2005/xpath-functions";

    private const XPathHostRequirements AllHostSlots = (XPathHostRequirements)(-1);

    public static IEnumerable<string> Rows() => SpecSignatureTable.Rows;

    private static XPathFunction Resolve(string local, int arity)
    {
        var name = new XPathQName(FnNamespace, local);
        foreach (var version in new[] { XPathVersion.V31, XPathVersion.V20 })
        {
            var statics = XPathStaticContext.Default.ToBuilder().WithVersion(version).Build();
            if (FunctionCatalog.Default.Registry.TryResolve(statics, name, arity, AllHostSlots, out var function))
            {
                return function!;
            }
        }

        throw new InvalidOperationException($"fn:{local}#{arity} is not in the catalog.");
    }

    private static bool Equivalent(SequenceTypeInfo a, SequenceTypeInfo b) => a.IsSubtypeOf(b) && b.IsSubtypeOf(a);

    // The function conversion rules atomize an argument, so a parameter that declares xs:anyAtomicType also accepts the items the specification names as item().
    private static bool Accepts(string specText, SequenceTypeInfo spec, XPathParameterType declared)
    {
        var accepted = SequenceTypeInfo.FromParameter(declared);
        if (spec.IsSubtypeOf(accepted))
        {
            return true;
        }

        var indicator = specText[^1];
        var atomized = DeclaredResultTypes.Bind(
            specText.StartsWith("item()", StringComparison.Ordinal) && indicator is '?' or '*' or '+'
                ? $"xs:anyAtomicType{indicator}"
                : "xs:anyAtomicType"
        );
        return specText.StartsWith("item()", StringComparison.Ordinal) && atomized.IsSubtypeOf(accepted);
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
        var parameters = cells[2].Length == 0 ? [] : cells[2].Split(',');

        await Assert.That(parameters.Length).IsEqualTo(arity);
        for (var i = 0; i < parameters.Length; i++)
        {
            var accepts = Accepts(parameters[i], DeclaredResultTypes.Bind(parameters[i]), function.ParameterTypeAt(i));
            await Assert.That(accepts).IsTrue();
        }
    }

    [Test]
    public async Task Signature_OfAHostFunctionWithoutDeclaredResult_ReportsTheDefaultItemStar(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var host = new UntypedHost();
        var statics = XPathStaticContext.Default.ToBuilder().WithFunction(host).Build();
        _ = FunctionCatalog.Default.Registry.TryResolve(statics, host.Name, 0, AllHostSlots, out var function);
        var signature = NamedFunction.SignatureOf(function!, 0);

        await Assert.That(ReferenceEquals(signature.Result, SequenceTypeInfo.AnyItems)).IsTrue();
    }

    [Test]
    public async Task Signature_OfDifferentArities_ReportsTheResultOfEachArity(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sum = Resolve("sum", 1);
        var one = NamedFunction.SignatureOf(sum, 1).Result;
        var two = NamedFunction.SignatureOf(sum, 2).Result;

        await Assert.That(one.Occurrence).IsEqualTo(NetEvolve.Schemas.XPath.Syntax.Tree.Occurrence.ExactlyOne);
        await Assert.That(two.Occurrence).IsEqualTo(NetEvolve.Schemas.XPath.Syntax.Tree.Occurrence.ZeroOrOne);
    }

    [Test]
    public async Task ACoreFamily_HasNothingOnTheDefault(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var core = new[] { "Strings", "Numerics", "Sequences", "Nodes", "QNames", "DateTime" };
        var undeclared = BuiltInSignatureCoverage
            .OnTheDefault()
            .Where(entry => core.Contains(entry.Split('|')[0], StringComparer.Ordinal))
            .ToArray();

        await Assert.That(undeclared).IsEmpty();
    }

    private sealed class UntypedHost : XPathHostFunction
    {
        public UntypedHost()
            : base(new XPathQName("urn:test", "untyped"), 0, 0) { }

        public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation) => XPathEvaluationStatus.Ok;
    }
}
