namespace NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Dispatch;

using System.Buffers;
using NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns.PatternModel;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns.PatternTree;

/// <summary>The name cache of the dispatch index starts empty, whatever a foreign renter left in the shared pool.</summary>
public class DispatchNameCacheTests
{
    [Test]
    public async Task Evaluate_ForeignDirtyRentedArrays_NameCacheStartsEmpty()
    {
        var schema = Schema(Pattern("p1", Rule("r1", "a", Fails("m1"))), Pattern("p2", Rule("r2", "b", Fails("m2"))));
        using var h = new PatternHarness(schema, E("r", E("a"), E("b")));
        var evaluator = NamedContexts.Evaluator(h, out var sets);

        // Host code returns dirty arrays without clearing them; rent and evaluate on the same thread without a suspension.
        Poison();
        _ = evaluator.Evaluate(sets, h.Document);

        await Assert.That(h.Log.Fired).IsEqualTo("r1,r2");
    }

    private static void Poison()
    {
        var foreign = new bool[1];
        for (var size = 16; size <= 4096; size *= 2)
        {
            var rented = new bool[]?[8][];
            for (var i = 0; i < rented.Length; i++)
            {
                rented[i] = ArrayPool<bool[]?>.Shared.Rent(size);
                System.Array.Fill(rented[i], foreign);
            }

            foreach (var array in rented)
            {
                ArrayPool<bool[]?>.Shared.Return(array);
            }
        }
    }
}
