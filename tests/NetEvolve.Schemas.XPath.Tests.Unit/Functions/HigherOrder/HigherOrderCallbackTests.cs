namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The calls that the higher-order functions make into their callbacks: how often, in which order, and what they allocate.</summary>
public class HigherOrderCallbackTests
{
    [Test]
    public async Task Sort_CallsTheKeyFunctionOncePerItem(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var key = new RecordingFunction(1, static argument => argument);

        var result = Delta3Harness.Call(
            "sort",
            Delta3Harness.Ints(5, 3, 4, 1, 2),
            XdmSequence.Empty,
            XdmSequence.Create(XdmItem.FromFunction(key))
        );

        await Assert.That(key.Calls).IsEqualTo(5);
        await Assert.That(Delta3Harness.Show(result)).IsEqualTo(Delta3Harness.Show(Delta3Harness.Ints(1, 2, 3, 4, 5)));
    }

    [Test]
    public async Task Sort_IsStable_WhenKeysAreEqual(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var key = new RecordingFunction(1, static _ => XdmSequence.Create(XdmItem.FromInteger(0)));
        var input = Delta3Harness.Str("c", "a", "b", "a2", "z");

        var result = Delta3Harness.Call(
            "sort",
            input,
            XdmSequence.Empty,
            XdmSequence.Create(XdmItem.FromFunction(key))
        );

        await Assert.That(Delta3Harness.Show(result)).IsEqualTo(Delta3Harness.Show(input));
    }

    [Test]
    public async Task ForEach_CallsTheCallbackInInputOrder(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var seen = new List<long>();
        var action = new RecordingFunction(1, argument =>
        {
            _ = argument[0].TryGetInteger(out var value);
            seen.Add(value);
            return argument;
        });

        _ = Delta3Harness.Call(
            "for-each",
            Delta3Harness.Ints(3, 1, 2),
            XdmSequence.Create(XdmItem.FromFunction(action))
        );

        await Assert.That(string.Join(",", seen)).IsEqualTo("3,1,2");
    }

    [Test]
    public async Task ForEach_OverTenThousandItems_AllocatesOnlyTheResult(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const int Count = 10_000;
        var values = new long[Count];
        for (var i = 0; i < Count; i++)
        {
            values[i] = i;
        }

        var input = Delta3Harness.Ints(values);
        var action = XdmSequence.Create(XdmItem.FromFunction(new RecordingFunction(1, static argument => argument)));
        using var context = new XPathEvaluationContext();
        _ = Delta3Harness.TryResolve("for-each", 2, out var function, XPathVersion.V31);
        var result = XdmSequence.Empty;
        var arguments = new[] { input, action };

        // The result array holds one item per input item; a pooled list, one call buffer, and a few small objects come on top.
        var allowed = ((long)Count * Unsafe.SizeOf<XdmItem>()) + 4096;
        AllocationAssert.AtMost(allowed, () => result = function!.Call(context, arguments), warmups: 20);

        await Assert.That(result.Count).IsEqualTo(Count);
    }

    private sealed class RecordingFunction(int arity, Func<XdmSequence, XdmSequence> body)
        : XdmFunction(null, new FunctionSignature(Parameters(arity), SequenceTypeInfo.AnyItems))
    {
        public int Calls { get; private set; }

        public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
        {
            Calls++;
            return body(arguments[0]);
        }

        private static SequenceTypeInfo[] Parameters(int arity)
        {
            var parameters = new SequenceTypeInfo[arity];
            Array.Fill(parameters, SequenceTypeInfo.AnyItems);
            return parameters;
        }
    }
}
