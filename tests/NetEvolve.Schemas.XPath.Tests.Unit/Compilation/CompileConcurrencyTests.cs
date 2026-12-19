namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Stress of the process-wide state of the compiler (the name table and the scratch list of the parser): many threads compile one corpus
/// with repeated names, names that share a slot, and more distinct names than the table has slots, and every outcome equals the
/// single-threaded one. The run is bounded by time, not by a count, and asserts no timing.
/// </summary>
public class CompileConcurrencyTests
{
    private const int Slots = 512;
    private static readonly TimeSpan RunTime = TimeSpan.FromSeconds(3);

    private static int Slot(string name)
    {
        var hash = 2166136261u;
        foreach (var c in name)
        {
            hash = (hash ^ c) * 16777619u;
        }

        return (int)(hash & (Slots - 1));
    }

    // Names that share a slot with at least two others, so every compile of one evicts another.
    private static List<string> CollidingNames()
    {
        var names = new List<string>();
        foreach (
            var group in Enumerable.Range(0, 6000).Select(i => "c" + i).GroupBy(Slot).Where(g => g.Count() >= 4).Take(8)
        )
        {
            names.AddRange(group.Take(4));
        }

        return names;
    }

    private static List<string> Corpus()
    {
        var names = CollidingNames();
        names.AddRange(Enumerable.Range(0, 700).Select(i => "n" + i.ToString(CultureInfo.InvariantCulture)));
        names.AddRange(["Invoice", "count", "xs", "é-ü.x", new string('a', 48), new string('a', 49)]);
        var corpus = new List<string>();
        foreach (var name in names)
        {
            corpus.Add($"string(/r/{name})");
            corpus.Add($"count(//{name}[@{name}])");
            corpus.Add($"/r/{name}/{name} | //{name}");
            corpus.Add($"for $v in /r/{name} return string($v)");
            // Static and syntax errors carry the name in their message, offset, and length.
            corpus.Add($"/r/{name}[");
            corpus.Add($"/r/{name} {name}");
            corpus.Add($"{name}:{name}");
            corpus.Add($"${name}");
            corpus.Add($"{name}(1, 2, 3)");
        }

        return corpus;
    }

    private static string Document(IEnumerable<string> names)
    {
        var xml = new StringBuilder("<r>");
        foreach (var name in names)
        {
            _ = xml.Append(CultureInfo.InvariantCulture, $"<{name} {name}=\"1\">{name}</{name}>");
        }

        return xml.Append("</r>").ToString();
    }

    private static string Outcome(string expression, XPathNode document)
    {
        var result = XPathExpression.TryCompile(expression, XPathStaticContext.Default);
        if (!result.Success)
        {
            var d = result.Diagnostic;
            return string.Create(CultureInfo.InvariantCulture, $"static:{d.Code}@{d.Offset}+{d.Length}:{d.Message}");
        }

        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(document));
        try
        {
            return "ok:" + ApiFixture.Render(result.Expression!.Evaluate(context));
        }
        catch (XPathException failure)
        {
            var d = failure.Diagnostic;
            return string.Create(CultureInfo.InvariantCulture, $"error:{d.Code}@{d.Offset}+{d.Length}");
        }
    }

    private static void MustFail(string expression) =>
        _ = XPathExpression.TryCompile(expression, XPathStaticContext.Default).Success
            ? throw new InvalidOperationException($"Expected '{expression}' not to compile.")
            : 0;

    private static async Task RunThreads(int threads, Action<int, Stopwatch> body, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var barrier = new Barrier(threads);
        var failures = new ConcurrentQueue<Exception>();
        var clock = Stopwatch.StartNew();
        var threadList = Enumerable
            .Range(0, threads)
            .Select(t => new Thread(() =>
            {
                try
                {
                    _ = barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                    body(t, clock);
                }
                catch (Exception e)
                {
                    failures.Enqueue(e);
                }
            }))
            .ToList();
        threadList.ForEach(x => x.Start());
        await Task.Run(() => threadList.ForEach(x => x.Join()), cancellationToken);
        await Assert.That(failures.Select(e => e.ToString())).IsEmpty();
    }

    [Test]
    public async Task Compile_ManyThreadsOverCollidingAndDistinctNames_MatchTheSingleThreadedOutcome(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var corpus = Corpus();
        var names = corpus
            .Where(e => e.StartsWith("string(/r/", StringComparison.Ordinal))
            .Select(e => e[10..^1])
            .ToList();
        var document = ApiFixture.Load(Document(names.Where(n => n.Length > 0 && char.IsLetter(n[0]))));
        var expected = corpus.ToDictionary(e => e, e => Outcome(e, document));
        var mismatches = new ConcurrentQueue<string>();
        var compiled = 0L;

        await RunThreads(
            32,
            (t, clock) =>
            {
                var random = new Random(t);
                while (clock.Elapsed < RunTime)
                {
                    for (var i = 0; i < 200; i++)
                    {
                        // Half of the threads walk the corpus in order, the others at random, so the same slots are hit in different orders.
                        var e = corpus[
                            t % 2 == 0
                                ? (int)((Interlocked.Increment(ref compiled)) % corpus.Count)
                                : random.Next(corpus.Count)
                        ];
                        var actual = Outcome(e, document);
                        if (actual != expected[e])
                        {
                            mismatches.Enqueue($"{e} => {actual} (expected {expected[e]})");
                        }
                    }
                }
            },
            cancellationToken
        );

        await Assert.That(mismatches.Take(5)).IsEmpty();
    }

    [Test]
    public async Task Intern_ManyThreadsOverCollidingAndDistinctNames_AlwaysReturnAStringEqualToTheInput(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var names = CollidingNames();
        names.AddRange(Enumerable.Range(0, 2000).Select(i => "n" + i.ToString(CultureInfo.InvariantCulture)));
        names.AddRange(["", "x", new string('b', 48), new string('b', 49)]);
        var bad = new ConcurrentQueue<string>();

        await RunThreads(
            32,
            (t, clock) =>
            {
                var random = new Random(t);
                while (clock.Elapsed < RunTime)
                {
                    for (var i = 0; i < 1000; i++)
                    {
                        var name = names[random.Next(names.Count)];
                        var interned = NameCache.Intern(name.AsSpan());
                        if (!string.Equals(interned, name, StringComparison.Ordinal))
                        {
                            bad.Enqueue($"{name} => {interned}");
                        }
                    }
                }
            },
            cancellationToken
        );

        await Assert.That(bad.Take(5)).IsEmpty();
    }

    [Test]
    public async Task Compile_AfterAFailedCompileOnTheSameThread_StartsFromAnEmptyScratchList(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        await RunThreads(
            16,
            (t, clock) =>
            {
                while (clock.Elapsed < RunTime)
                {
                    // Fails deep inside nested lists, so the scratch list holds entries when the exception leaves the parser.
                    MustFail("(1, (2, (3, f(4, [5, 6");
                    var list = ParserScratch.Rent();
                    var count = list.Count;
                    ParserScratch.Return(list);
                    if (count != 0)
                    {
                        throw new InvalidOperationException($"The scratch list holds {count} leftover entries.");
                    }

                    var value = XPathExpression.Compile("(1, 2, 3)").Evaluate(new XPathEvaluationContext());
                    if (ApiFixture.Render(value) != "1|2|3")
                    {
                        throw new InvalidOperationException("Wrong result after a failed compile.");
                    }
                }
            },
            cancellationToken
        );
    }

    [Test]
    public async Task Compile_FromInsideAnEvaluationCallback_DoesNotDisturbTheOuterCompile(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var inner = new XPathQName("urn:t", "compileInner");
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithNamespace("t", "urn:t")
            .WithFunction(new CompilingFunction(inner))
            .Build();
        var failures = new ConcurrentQueue<string>();

        await RunThreads(
            16,
            (t, clock) =>
            {
                while (clock.Elapsed < RunTime)
                {
                    var outer = XPathExpression.Compile("(1, t:compileInner(), (2, 3))", statics);
                    using var context = new XPathEvaluationContext();
                    var rendered = ApiFixture.Render(outer.Evaluate(context));
                    if (rendered != "1|7|2|3")
                    {
                        failures.Enqueue(rendered);
                    }
                }
            },
            cancellationToken
        );

        await Assert.That(failures.Take(5)).IsEmpty();
    }

    private sealed class CompilingFunction(XPathQName name) : XPathHostFunction(name, 0, 0)
    {
        public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
        {
            MustFail("(1, (2, [");
            invocation.Result = XPathExpression.Compile("3 + 4").Evaluate(invocation.Context);
            return XPathEvaluationStatus.Ok;
        }
    }
}
