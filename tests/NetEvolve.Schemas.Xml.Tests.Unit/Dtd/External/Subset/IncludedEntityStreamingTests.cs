namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Subset;

using System.Globalization;
using System.Linq;
using System.Text;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Declarations;

/// <summary>
/// An external parameter entity that is included inside a declaration or an entity value is read through a window of its own
/// that is refilled while a token is scanned (#699), so it is bounded by the expansion budget and not by
/// <c>MaxDoctypeLength</c>, and the end of a unit does not depend on a scan of the raw text. The model must not depend on how
/// the bytes of the entities are cut into chunks.
/// </summary>
public class IncludedEntityStreamingTests
{
    private const string PeUri = "http://example.org/doc/pe.ent";
    private const string TailUri = "http://example.org/doc/tail.ent";

    private static ReadCountingResolver Resolver(int maxRead, string subset, string pe, string tail = "") =>
        new ReadCountingResolver(maxRead)
            .Add(SubsetHarness.SubsetUri, Encoding.UTF8.GetBytes(subset))
            .Add(PeUri, Encoding.UTF8.GetBytes(pe))
            .Add(TailUri, Encoding.UTF8.GetBytes(tail));

    // The model, the locations, and the anomaly facts of a run, or its error.
    private static string Fingerprint(
        string internalSubset,
        IResourceResolver resolver,
        XmlReaderLimits? limits = null,
        string systemId = "ext.dtd"
    )
    {
        var (model, error) = SubsetHarness.ParseModel(internalSubset, resolver, systemId, limits, recordFacts: true);
        if (model is null)
        {
            return $"<none> {error}";
        }

        var elements = string.Join(";", model.Elements.Select(e => $"{e.Key}@{e.Value.Location}"));
        var entities = string.Join(";", model.GeneralEntities.Select(e => $"{e.Key}@{e.Value.Location}"));
        var anomalies = string.Join(";", model.Anomalies.Select(a => a.ToString()));

        return $"{DtdHarness.Dump(model)}\n{elements}\n{entities}\n{anomalies}";
    }

    // Each case: the external subset, the entity pe.ent that it includes, and the entity tail.ent that pe.ent may include.
    private static readonly (string Subset, string Pe, string Tail)[] Valid =
    [
        // A content model that continues in the entity, with names that need a surrogate pair.
        (
            "<!ENTITY % ext SYSTEM \"pe.ent\"><!ELEMENT a (x %ext;)><!ELEMENT \U0001D400b EMPTY>",
            "|b|c|\U0001D400b|(d,e)*",
            ""
        ),
        // An attribute list that ends in the entity, with literals that hold quotes, brackets, and non-BMP characters.
        (
            "<!ENTITY % ext SYSTEM \"pe.ent\"><!ATTLIST a id ID #REQUIRED %ext;<!ELEMENT a ANY>",
            "kind (p|q|r) 'p' text CDATA \"a > b ]]> 'c' ü€ \U0001D11E\" refs IDREFS #IMPLIED n NMTOKENS #IMPLIED>",
            ""
        ),
        // An entity declaration whose literal and external identifier come from the entity.
        ("<!ENTITY % ext SYSTEM \"pe.ent\"><!NOTATION n SYSTEM 'n.x'><!ENTITY g %ext;>", "SYSTEM 's.ent' NDATA n", ""),
        // An entity value that includes the entity, which includes another one and an internal one.
        (
            "<!ENTITY % ext SYSTEM \"pe.ent\"><!ENTITY % tail SYSTEM \"tail.ent\"><!ENTITY % kind 'K'><!ENTITY g \"pre %ext; post\">",
            "a > b ]]> 'q' \"dq\" &#65; ü€ \U0001D11E &amp; %kind; &#x1D11E; %tail; end",
            "t&#66;t %kind;"
        ),
        // The declaration ends in the entity, which goes on with comments, instructions, a conditional section, and declarations.
        (
            "<!ENTITY % ext SYSTEM \"pe.ent\"><!ELEMENT a EMPTY %ext;<!ELEMENT last ANY>",
            "> <!-- it's a > comment --> <?p d ?> <![ INCLUDE [ <!ELEMENT z EMPTY> ]]> <!ELEMENT y ANY>",
            ""
        ),
        // References whose names meet at the end of an entity.
        (
            "<!ENTITY % ext SYSTEM \"pe.ent\"><!ENTITY % x 'x'><!ENTITY % y 'y'><!ELEMENT a (%x;|%y;|z %ext;)>",
            "|w",
            ""
        ),
    ];

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    [Arguments(5)]
    [Arguments(7)]
    [Arguments(13)]
    public async Task ChunkSize_DoesNotChangeTheResult_ForEveryCutOfTheIncludedEntity(int maxRead)
    {
        foreach (var (subset, pe, tail) in Valid)
        {
            // The leading white space moves every boundary of the chunks across the tokens of the entity.
            for (var pad = 0; pad <= Math.Min(maxRead, 8); pad++)
            {
                var padded = new string(' ', pad) + pe;
                var whole = Fingerprint(string.Empty, Resolver(int.MaxValue, subset, padded, tail));
                var chunked = Fingerprint(string.Empty, Resolver(maxRead, subset, padded, tail));

                await Assert.That(whole).DoesNotContain("<none>");
                await Assert.That(chunked).IsEqualTo(whole);
            }
        }
    }

    [Test]
    public async Task EntityAcrossTheChunkBoundaryOfTheSubset_GivesTheSameResult()
    {
        foreach (var (subset, pe, tail) in Valid)
        {
            foreach (var padding in new[] { 4090, 4094, 4096, 8190 })
            {
                var padded = $"<!--{new string('p', padding)}-->{subset}";
                var whole = Fingerprint(string.Empty, Resolver(int.MaxValue, padded, pe, tail));
                var chunked = Fingerprint(string.Empty, Resolver(13, padded, pe, tail));

                await Assert.That(whole).DoesNotContain("<none>");
                await Assert.That(chunked).IsEqualTo(whole);
            }
        }
    }

    [Test]
    public async Task ValidCases_GiveTheExpectedModel()
    {
        var results = Valid
            .Select(c => SubsetHarness.Parse(string.Empty, Resolver(1, c.Subset, c.Pe, c.Tail)))
            .ToList();

        await Assert
            .That(string.Join(",", results.Select(r => r.Error?.ToString() ?? "ok")))
            .IsEqualTo("ok,ok,ok,ok,ok,ok");
        await Assert.That(results[0].Model).Contains("E:a:(x|b|c|\U0001D400b|(d,e)*)");
        await Assert.That(results[1].Model).Contains("A:a/text:CDATA");
        await Assert.That(results[3].Model).Contains("GE:g=\"pre a > b ]]> 'q' \"dq\" A");
        await Assert.That(results[3].Model).Contains("tBt K end post\"");
        await Assert.That(results[4].Model).Contains("E:z:EMPTY");
        await Assert.That(results[4].Model).Contains("E:last:ANY");
        await Assert.That(results[5].Model).Contains("E:a:(x|y|z|w)");
    }

    // Malformed entities: whole delivery and every chunk size report the same error.
    [Test]
    [Arguments("<!ELEMENT a (x %ext;)>", "|b|", "XML0011")]
    [Arguments("<!ELEMENT a (x %ext;)>", "|b \U0001D400", "XML0011")]
    [Arguments("<!ATTLIST a %ext;>", "b CDATA \"unterminated", "XML0011")]
    [Arguments("<!ATTLIST a %ext;>", "b CDATA 'unterminated >", "XML0011")]
    [Arguments("<!ENTITY g \"x %ext;\">", "a &amp", "XML0011")]
    [Arguments("<!ENTITY g \"x %ext;\">", "a &#xZ; b", "XML0011")]
    [Arguments("<!ENTITY g \"x %ext;\">", "a & b", "XML0011")]
    [Arguments("<!ENTITY g \"x %ext;\">", "a &#1; b", "XML0009")]
    [Arguments("<!ENTITY g \"x %ext;\">", "a %kind", "XML0011")]
    [Arguments("<!ELEMENT %ext; EMPTY>", "a b", "XML0011")]
    [Arguments("<!ENTITY % x 'x'><!ENTITY % y 'y'><!ELEMENT %x;%y; EMPTY>", "", "XML0011")]
    [Arguments("<!ELEMENT a EMPTY %ext;", "> <!-- unterminated", "XML0011")]
    [Arguments("<!ELEMENT a EMPTY %ext;", "> <![ IGNORE [ unterminated", "XML0011")]
    public async Task MalformedEntity_GivesTheSameErrorForEveryChunkSize(string subset, string pe, string expected)
    {
        ArgumentNullException.ThrowIfNull(subset);
        ArgumentNullException.ThrowIfNull(pe);
        var text = $"<!ENTITY % ext SYSTEM \"pe.ent\">{subset}";
        var whole = Fingerprint(string.Empty, Resolver(int.MaxValue, text, pe));

        await Assert.That(whole).IsEqualTo($"<none> {expected}");
        foreach (var maxRead in new[] { 1, 2, 3, 5, 7 })
        {
            await Assert.That(Fingerprint(string.Empty, Resolver(maxRead, text, pe))).IsEqualTo(whole);
        }
    }

    [Test]
    public async Task ExternalEntityInsideADeclaration_BeyondTheDoctypeBound_Parses()
    {
        var limits = XmlReaderLimits.Default.WithMaxDoctypeLength(64);
        var big = string.Concat(Enumerable.Repeat("|x", 5000));

        var (model, error) = SubsetHarness.Parse(
            "<!ENTITY % ext SYSTEM \"pe.ent\">",
            Resolver(7, "<!ELEMENT a (x%ext;)>", big),
            limits: limits
        );

        await Assert.That(error).IsNull();
        await Assert.That(model).IsEqualTo($"E:a:(x{big})|PE:ext - pe.ent");
    }

    [Test]
    public async Task ExternalEntityInsideAnEntityValue_BeyondTheDoctypeBound_Parses()
    {
        var limits = XmlReaderLimits.Default.WithMaxDoctypeLength(64);
        var big = new string('x', 5000);

        var (model, error) = SubsetHarness.Parse(
            "<!ENTITY % ext SYSTEM \"pe.ent\">",
            Resolver(7, "<!ENTITY g \"%ext;\">", big),
            limits: limits
        );

        await Assert.That(error).IsNull();
        await Assert.That(model).IsEqualTo($"GE:g=\"{big}\"|PE:ext - pe.ent");
    }

    [Test]
    [Arguments("<!ELEMENT a (x%ext;)>", "|x")]
    [Arguments("<!ENTITY g \"%ext;\">", "x")]
    public async Task ExternalEntityBeyondTheExpansionBudget_RaisesXml1109(string subset, string unit)
    {
        ArgumentNullException.ThrowIfNull(subset);
        ArgumentNullException.ThrowIfNull(unit);
        var limits = XmlReaderLimits.Default.WithMaxEntityExpansionCharacters(1_000);
        var big = string.Concat(Enumerable.Repeat(unit, 5000));

        var (_, error) = SubsetHarness.Parse(
            "<!ENTITY % ext SYSTEM \"pe.ent\">",
            Resolver(7, subset, big),
            limits: limits
        );

        await Assert.That(error).IsSameReferenceAs(XmlErrorCodes.XML1109);
    }

    [Test]
    public async Task IncludedEntityThatFailsEarly_IsNotReadToTheEnd()
    {
        var resolver = Resolver(int.MaxValue, "<!ELEMENT a (x%ext;)>", $"|!{new string('x', 2_000_000)}");

        var (_, error) = SubsetHarness.Parse("<!ENTITY % ext SYSTEM \"pe.ent\">", resolver);

        await Assert.That(error).IsSameReferenceAs(XmlErrorCodes.XML0011);
        await Assert.That(resolver.Streams[1].BytesRead).IsLessThan(100_000);
    }

    // The closing bracket comes from a parameter entity; the raw text that follows holds an apostrophe, so a quote-aware scan
    // of the raw text finds no end for the declaration within the bound (#699).
    [Test]
    public async Task DeclarationThatEndsInAnEntity_IsFound_WhateverFollowsInTheRawText()
    {
        var limits = XmlReaderLimits.Default.WithMaxDoctypeLength(64);
        var subset =
            "<!ENTITY % rest 'EMPTY>'><!ELEMENT a %rest;\n<!-- it's a comment -->\n"
            + string.Concat(Enumerable.Repeat("<!-- ten chars -->\n", 20))
            + "<!ELEMENT b EMPTY>";

        var (model, error) = SubsetHarness.Parse(
            string.Empty,
            new ReadCountingResolver(maxRead: 7).Add(SubsetHarness.SubsetUri, Encoding.UTF8.GetBytes(subset)),
            limits: limits
        );

        await Assert.That(error).IsNull();
        await Assert.That(model).Contains("E:a:EMPTY");
        await Assert.That(model).Contains("E:b:EMPTY");
    }
}
