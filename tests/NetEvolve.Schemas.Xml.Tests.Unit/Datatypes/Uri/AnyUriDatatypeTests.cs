namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Uri;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.Strings;
using NetEvolve.Schemas.Xml.Datatypes.Uri;

public class AnyUriDatatypeTests
{
    private static AnyUriDescriptor Get(XsdVersion version) =>
        (AnyUriDescriptor)BuiltInDatatypes.For(version).Get("anyURI");

    [Test]
    [Arguments(XsdVersion.V10, AnyUriBasis.Rfc2396)]
    [Arguments(XsdVersion.V11, AnyUriBasis.Rfc3987)]
    public async Task Basis_FollowsTheVersion(XsdVersion version, AnyUriBasis basis)
    {
        var descriptor = Get(version);

        await Assert.That(descriptor.LexicalMode).IsEqualTo(version);
        await Assert.That(descriptor.Basis).IsEqualTo(basis);
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Grammar_IsLaxInBothVersions(XsdVersion version) =>
        await Assert.That(Get(version).Grammar).IsEqualTo(AnyUriGrammar.Lax);

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Descriptor_IsAnUnorderedPrimitiveNamedAnyUri(XsdVersion version)
    {
        var descriptor = Get(version);

        await Assert.That(descriptor.Name).IsEqualTo("anyURI");
        await Assert.That(descriptor.Variety).IsEqualTo(DatatypeVariety.Atomic);
        await Assert.That(descriptor.IsOrdered).IsFalse();
        await Assert.That(descriptor.Facets.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments(XsdVersion.V10, "http://[")]
    [Arguments(XsdVersion.V11, "http://[")]
    [Arguments(XsdVersion.V10, "")]
    [Arguments(XsdVersion.V11, "../a b/é?x=%zz#f")]
    public async Task Lax_AcceptsAnyStringOfXmlChars_InBothVersions(XsdVersion version, string lexical)
    {
        var descriptor = Get(version);

        await Assert.That(descriptor.Parse(lexical).Success).IsTrue();
        await Assert.That(descriptor.Validate(lexical).IsValid).IsTrue();
    }

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task CharacterOutsideTheXmlCharProduction_IsRejectedWithACodedError(XsdVersion version)
    {
        var descriptor = Get(version);

        var parsed = descriptor.Parse("ab\u0001c");
        var validated = descriptor.Validate("ab\u0001c");

        await Assert.That(parsed.Success).IsFalse();
        await Assert.That(parsed.Error).IsEqualTo(DatatypeError.InvalidCharacter);
        await Assert.That(parsed.ErrorOffset).IsEqualTo(2);
        await Assert.That(validated.IsValid).IsFalse();
        await Assert.That(validated.Error).IsEqualTo(DatatypeError.InvalidCharacter);
    }

    [Test]
    public async Task Whitespace_IsCollapsedBeforeTheCheck()
    {
        var descriptor = Get(XsdVersion.V11);
        const string Source = "\t a \r\n  b\t";

        var parsed = descriptor.Parse(Source);
        var buffer = new char[Source.Length];
        var length = parsed.Value.CopyTo(Source, buffer);

        await Assert.That(parsed.Success).IsTrue();
        await Assert.That(parsed.Value.Mode).IsEqualTo(WhitespaceMode.Collapse);
        await Assert.That(new string(buffer, 0, length)).IsEqualTo("a b");
    }

    [Test]
    public async Task ErrorOffset_AddressesTheOriginalInputAfterCollapse()
    {
        var parsed = Get(XsdVersion.V10).Parse("  a\u0001");

        await Assert.That(parsed.Error).IsEqualTo(DatatypeError.InvalidCharacter);
        await Assert.That(parsed.ErrorOffset).IsEqualTo(3);
    }

    [Test]
    public async Task Compare_IsIncomparable_AndIdentityIsUndefined()
    {
        var descriptor = Get(XsdVersion.V10);
        var value = descriptor.Parse("a").Value;

        await Assert.That(descriptor.Compare(in value, in value)).IsEqualTo(XsdOrder.Incomparable);
        await Assert.That(descriptor.IsIdentical(in value, in value)).IsFalse();
    }

    [Test]
    public async Task Constructor_RejectsAnUndefinedVersion() =>
        await Assert.That(() => new AnyUriDescriptor((XsdVersion)99)).Throws<ArgumentOutOfRangeException>();

    [Test]
    [Arguments("http://[")]
    [Arguments("http://a/b c")]
    [Arguments("a%zz")]
    public async Task Strict_Rfc3987_RejectsMalformedReferences(string lexical)
    {
        ArgumentNullException.ThrowIfNull(lexical);
        var descriptor = new AnyUriDescriptor(XsdVersion.V11, AnyUriGrammar.Strict);

        var parsed = descriptor.Parse(lexical);

        await Assert.That(descriptor.Grammar).IsEqualTo(AnyUriGrammar.Strict);
        await Assert.That(parsed.Success).IsFalse();
        await Assert.That(parsed.Error).IsEqualTo(DatatypeError.InvalidLexicalForm);
        await Assert.That(descriptor.Validate(lexical).IsValid).IsFalse();
    }

    [Test]
    public async Task Strict_Rfc3987_ReportsTheOffsetAndAcceptsValidReferences()
    {
        var descriptor = new AnyUriDescriptor(XsdVersion.V11, AnyUriGrammar.Strict);

        await Assert.That(descriptor.Parse("http://[").ErrorOffset).IsEqualTo(7);
        await Assert.That(descriptor.Parse("http://example.org/é?q#f").Success).IsTrue();
        await Assert.That(descriptor.Parse("").Success).IsTrue();
    }

    [Test]
    public async Task Strict_Rfc3987_CollapsesWhitespaceBeforeTheCheck() =>
        await Assert
            .That(new AnyUriDescriptor(XsdVersion.V11, AnyUriGrammar.Strict).Parse("  http://a/b  ").Success)
            .IsTrue();

    [Test]
    public async Task Lax_Constructor_AndExplicitLax_StayLax()
    {
        await Assert.That(new AnyUriDescriptor(XsdVersion.V11).Grammar).IsEqualTo(AnyUriGrammar.Lax);
        await Assert.That(new AnyUriDescriptor(XsdVersion.V11, AnyUriGrammar.Lax).Parse("http://[").Success).IsTrue();
    }

    [Test]
    [Arguments("http://[")]
    [Arguments("a%zz")]
    [Arguments("a#b#c")]
    [Arguments("http:")]
    public async Task Strict_Rfc2396_RejectsMalformedReferences(string lexical)
    {
        ArgumentNullException.ThrowIfNull(lexical);
        var descriptor = new AnyUriDescriptor(XsdVersion.V10, AnyUriGrammar.Strict);

        var parsed = descriptor.Parse(lexical);

        await Assert.That(descriptor.Basis).IsEqualTo(AnyUriBasis.Rfc2396);
        await Assert.That(descriptor.Grammar).IsEqualTo(AnyUriGrammar.Strict);
        await Assert.That(parsed.Success).IsFalse();
        await Assert.That(parsed.Error).IsEqualTo(DatatypeError.InvalidLexicalForm);
    }

    [Test]
    public async Task Strict_Rfc2396_ReportsTheOffsetAndAcceptsValidReferences()
    {
        var descriptor = new AnyUriDescriptor(XsdVersion.V10, AnyUriGrammar.Strict);

        await Assert.That(descriptor.Parse("http://[").ErrorOffset).IsEqualTo(7);
        await Assert.That(descriptor.Parse("  http://example.org/a b?q#f ").Success).IsTrue();
        await Assert.That(descriptor.Parse("").Success).IsTrue();
        await Assert.That(Get(XsdVersion.V10).Parse("http://[").Success).IsTrue();
    }

    [Test]
    public async Task Undefined_Grammar_IsRejected() =>
        await Assert
            .That(() => new AnyUriDescriptor(XsdVersion.V11, (AnyUriGrammar)7))
            .Throws<ArgumentOutOfRangeException>();
}
