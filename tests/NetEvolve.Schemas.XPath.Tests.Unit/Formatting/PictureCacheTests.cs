namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting;

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Formatting;
using NetEvolve.Schemas.XPath.Formatting.Dates;
using NetEvolve.Schemas.XPath.Formatting.Integers;
using NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Dates;
using NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Integers;

/// <summary>The bounded cache of parsed picture strings of <c>format-dateTime</c> and <c>format-integer</c>.</summary>
public class PictureCacheTests
{
    private sealed class Counting
    {
        public int Parses { get; private set; }

        public bool Parse(string text, out string? picture, out string? problem)
        {
            Parses++;
            picture = text.StartsWith('!') ? null : "parsed:" + text;
            problem = picture is null ? "invalid" : null;
            return picture is not null;
        }
    }

    [Test]
    public async Task TryGet_SecondCall_IsAHitAndKeepsTheInstance()
    {
        var cache = new PictureCache<string>();
        var counting = new Counting();

        var first = cache.TryGet("a", counting.Parse, out var one, out var problemOne);
        var second = cache.TryGet(new string(['a']), counting.Parse, out var two, out var problemTwo);

        await Assert.That(first).IsTrue();
        await Assert.That(second).IsTrue();
        await Assert.That(problemOne).IsNull();
        await Assert.That(problemTwo).IsNull();
        await Assert.That(counting.Parses).IsEqualTo(1);
        await Assert.That(ReferenceEquals(one, two)).IsTrue();
        await Assert.That(cache.Count).IsEqualTo(1);
    }

    [Test]
    public async Task TryGet_DifferentPictures_AreMisses()
    {
        var cache = new PictureCache<string>();
        var counting = new Counting();

        _ = cache.TryGet("a", counting.Parse, out var a, out _);
        _ = cache.TryGet("b", counting.Parse, out var b, out _);

        await Assert.That(a).IsEqualTo("parsed:a");
        await Assert.That(b).IsEqualTo("parsed:b");
        await Assert.That(counting.Parses).IsEqualTo(2);
        await Assert.That(cache.Count).IsEqualTo(2);
    }

    [Test]
    public async Task TryGet_InvalidPicture_IsNeverCachedAndKeepsItsProblem()
    {
        var cache = new PictureCache<string>();
        var counting = new Counting();

        var first = cache.TryGet("!x", counting.Parse, out var picture, out var problem);
        var second = cache.TryGet("!x", counting.Parse, out _, out var again);

        await Assert.That(first).IsFalse();
        await Assert.That(second).IsFalse();
        await Assert.That(picture).IsNull();
        await Assert.That(problem).IsEqualTo("invalid");
        await Assert.That(again).IsEqualTo("invalid");
        await Assert.That(counting.Parses).IsEqualTo(2);
        await Assert.That(cache.Count).IsEqualTo(0);
    }

    [Test]
    public async Task TryGet_PictureLongerThanTheLimit_IsNotCached()
    {
        var cache = new PictureCache<string>();
        var counting = new Counting();
        var longest = new string('x', PictureCache<string>.MaxKeyLength);
        var tooLong = longest + "x";

        _ = cache.TryGet(longest, counting.Parse, out _, out _);
        _ = cache.TryGet(tooLong, counting.Parse, out var picture, out _);
        _ = cache.TryGet(tooLong, counting.Parse, out _, out _);

        await Assert.That(picture).IsEqualTo("parsed:" + tooLong);
        await Assert.That(counting.Parses).IsEqualTo(3);
        await Assert.That(cache.Count).IsEqualTo(1);
    }

    [Test]
    public async Task TryGet_FullCache_IsEmptiedBeforeTheNextPictureIsAdded()
    {
        var cache = new PictureCache<string>();
        var counting = new Counting();

        for (var i = 0; i < PictureCache<string>.Capacity; i++)
        {
            _ = cache.TryGet(i.ToString(CultureInfo.InvariantCulture), counting.Parse, out _, out _);
        }

        await Assert.That(cache.Count).IsEqualTo(PictureCache<string>.Capacity);

        _ = cache.TryGet("next", counting.Parse, out var next, out _);
        _ = cache.TryGet("next", counting.Parse, out _, out _);

        await Assert.That(next).IsEqualTo("parsed:next");
        await Assert.That(cache.Count).IsEqualTo(1);
        await Assert.That(counting.Parses).IsEqualTo(PictureCache<string>.Capacity + 1);
    }

    [Test]
    public async Task TryGet_ManyThreads_AgreeOnTheResult()
    {
        var cache = new PictureCache<IntegerPicture>();
        var results = new List<IntegerPicture?>();
        var gate = new object();

        await Task.WhenAll(
            Enumerable
                .Range(0, 16)
                .Select(i =>
                    Task.Run(() =>
                    {
                        for (var n = 0; n < 200; n++)
                        {
                            _ = cache.TryGet($"#,##{n % 4};o", IntegerPicture.TryParse, out var picture, out _);
                            if (n % 4 == 0)
                            {
                                lock (gate)
                                {
                                    results.Add(picture);
                                }
                            }
                        }
                    })
                )
        );

        await Assert.That(results.Select(r => r!.RegularInterval).Distinct()).IsEquivalentTo([3]);
        await Assert.That(results.All(r => r!.Ordinal)).IsTrue();
        await Assert.That(cache.Count).IsEqualTo(4);
    }

    [Test]
    [Arguments("[Y0001]-[M01]-[D01]")]
    [Arguments("[FNn], [D1o] [MNn] [Y]")]
    [Arguments("")]
    [Arguments("[[escaped]] [H01]")]
    [Arguments("[D1o] [Dwo] [Y,2-2]")]
    public async Task FormatDateTime_RepeatedPicture_GivesTheSameResultEveryTime(string picture)
    {
        var first = FormatDateTimeHarness.Format("format-dateTime", "2003-09-07T09:15:06.456", picture);

        for (var i = 0; i < 3; i++)
        {
            await Assert
                .That(FormatDateTimeHarness.Format("format-dateTime", "2003-09-07T09:15:06.456", picture))
                .IsEqualTo(first);
        }
    }

    [Test]
    public async Task FormatDateTime_AlternatingPictures_KeepTheirOwnResult()
    {
        for (var i = 0; i < 3; i++)
        {
            await Assert
                .That(FormatDateTimeHarness.Format("format-date", "2003-09-07", "[Y]-[M01]"))
                .IsEqualTo("2003-09");
            await Assert.That(FormatDateTimeHarness.Format("format-date", "2003-09-07", "[D1o]")).IsEqualTo("7th");
        }
    }

    [Test]
    public async Task FormatDateTime_InvalidPicture_FailsOnEveryCall()
    {
        for (var i = 0; i < 3; i++)
        {
            await Assert
                .That(FormatDateTimeHarness.Format("format-date", "2003-09-07", "[Y"))
                .IsEqualTo("error:FOFD1340");
        }
    }

    [Test]
    [Arguments("1234", "#,##0", "1,234")]
    [Arguments("123", "Ww", "One Hundred And Twenty-Three")]
    [Arguments("3", "1;o", "3rd")]
    [Arguments("3", "w;o", "third")]
    [Arguments("3", "", "error:FODF1310")]
    [Arguments("3", "1;x", "error:FODF1310")]
    public async Task FormatInteger_RepeatedPicture_GivesTheSameResultEveryTime(
        string value,
        string picture,
        string expected
    )
    {
        for (var i = 0; i < 3; i++)
        {
            await Assert.That(FormatIntegerHarness.Format(value, picture)).IsEqualTo(expected);
        }
    }
}
