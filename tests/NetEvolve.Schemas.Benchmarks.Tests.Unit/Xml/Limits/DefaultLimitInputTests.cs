namespace NetEvolve.Schemas.Benchmarks.Tests.Unit.Xml.Limits;

using NetEvolve.Schemas.Benchmarks.Xml.Limits;

/// <summary>The hostile inputs of the default limit benchmarks (#399) are generated, so their counts must be exact.</summary>
public class DefaultLimitInputTests
{
    [Test]
    [Arguments(5_000L)]
    [Arguments(10_000L)]
    public async Task Expansion_ChargesExactlyTheRequestedCharacters(long characters)
    {
        var text = System.Text.Encoding.UTF8.GetString(DefaultLimitInput.Expansion(characters));

        await Assert.That(Count(text, "&e;") * DefaultLimitInput.EntityLength).IsEqualTo(characters);
    }

    [Test]
    [Arguments(1)]
    [Arguments(16)]
    [Arguments(32)]
    public async Task EntityChain_HasExactlyTheRequestedDepth(int depth)
    {
        var text = System.Text.Encoding.UTF8.GetString(DefaultLimitInput.EntityChain(depth));

        await Assert.That(Count(text, "<!ENTITY e")).IsEqualTo(depth);
    }

    [Test]
    [Arguments(1)]
    [Arguments(512)]
    [Arguments(2_048)]
    public async Task Attributes_HasExactlyTheRequestedCount(int count)
    {
        var text = System.Text.Encoding.UTF8.GetString(DefaultLimitInput.Attributes(count));

        await Assert.That(Count(text, "=\"v\"")).IsEqualTo(count);
    }

    [Test]
    [Arguments(500)]
    [Arguments(2_000)]
    public async Task InvalidChildren_HasExactlyTheRequestedCount(int count)
    {
        var text = System.Text.Encoding.UTF8.GetString(DefaultLimitInput.InvalidChildren(count));

        await Assert.That(Count(text, "<x/>")).IsEqualTo(count);
    }

    [Test]
    public async Task Expansion_RejectsAmountBelowOneEntity() =>
        await Assert.That(() => DefaultLimitInput.Expansion(1)).Throws<ArgumentOutOfRangeException>();

    private static int Count(string text, string needle)
    {
        var count = 0;
        for (
            var at = text.IndexOf(needle, StringComparison.Ordinal);
            at >= 0;
            at = text.IndexOf(needle, at + needle.Length, StringComparison.Ordinal)
        )
        {
            count++;
        }

        return count;
    }
}
