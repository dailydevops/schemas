namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Binary;

using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The functions of the EXPath Binary Module 4.0 that construct and convert binary values and that select, join, pad, and search them
/// (qt4cg/qtspecs commit f0c99407a0db5b0f23fe892f2c6a66602aaece49). A binary result is always an <c>xs:base64Binary</c>, written
/// <c>b64:</c> and the octets in hexadecimal.
/// </summary>
public class BinaryConstructionTests
{
    [Test]
    // bin:hex: whitespace and underscores are stripped, an odd digit count gets a leading zero.
    [Arguments("bin:hex('1122_3F4E')", "b64:11223F4E")]
    [Arguments("bin:hex('122 3F4E')", "b64:01223F4E")]
    [Arguments("bin:hex('abc')", "b64:0ABC")]
    [Arguments("bin:hex('')", "b64:")]
    [Arguments("bin:hex(())", "()")]
    [Arguments("bin:hex(' 41 ') eq xs:hexBinary('41')", "boolean:True")]
    [Arguments("bin:hex(' 41 _ 4_2 _') eq xs:hexBinary('4142')", "boolean:True")]
    [Arguments("bin:bin(' 01 ') eq xs:hexBinary('01')", "boolean:True")]
    [Arguments("bin:bin('0 _ 1 _0     _1 ') eq xs:hexBinary('05')", "boolean:True")]
    [Arguments("bin:octal(' 1 _ 0 ') eq xs:hexBinary('08')", "boolean:True")]
    [Arguments("bin:hex('41') eq xs:hexBinary('42')", "boolean:False")]
    [Arguments("bin:hex('1122') instance of xs:base64Binary", "boolean:True")]
    // bin:bin
    [Arguments("bin:bin('1101_0001_1101_0101')", "b64:D1D5")]
    [Arguments("bin:bin('1 0001 1101 0101')", "b64:11D5")]
    [Arguments("bin:bin(' 101 ')", "b64:05")]
    [Arguments("bin:bin('')", "b64:")]
    [Arguments("bin:bin(())", "()")]
    [Arguments("bin:bin('100000001')", "b64:0101")]
    // bin:octal
    [Arguments("bin:octal('')", "b64:")]
    [Arguments("bin:octal('0')", "b64:00")]
    [Arguments("bin:octal('377')", "b64:FF")]
    [Arguments("bin:octal('777')", "b64:01FF")]
    [Arguments("bin:octal('0377')", "b64:00FF")]
    [Arguments("bin:octal('11_223_047')", "b64:252627")]
    [Arguments("bin:octal('155')", "b64:6D")]
    [Arguments("bin:octal('355')", "b64:ED")]
    [Arguments("bin:octal('555')", "b64:016D")]
    [Arguments("bin:octal('0155')", "b64:006D")]
    [Arguments("bin:octal(())", "()")]
    // bin:to-octets, bin:from-octets
    [Arguments("bin:to-octets(bin:hex('1122AAFF'))", "integer:17, integer:34, integer:170, integer:255")]
    [Arguments("bin:to-octets(bin:hex(''))", "()")]
    [Arguments("bin:to-octets(())", "()")]
    [Arguments("bin:to-octets(bin:hex('0102')) instance of xs:unsignedByte+", "boolean:True")]
    [Arguments("bin:to-octets(xs:hexBinary('0AFF'))", "integer:10, integer:255")]
    [Arguments("bin:from-octets((17, 34, 170, 255))", "b64:1122AAFF")]
    [Arguments("bin:from-octets(())", "b64:")]
    [Arguments("bin:from-octets((0, 255))", "b64:00FF")]
    // bin:to-base64url, bin:from-base64url
    [Arguments("bin:to-base64url(bin:hex(''))", "string:")]
    [Arguments("bin:to-base64url(bin:hex('FBFF'))", "string:-_8")]
    [Arguments("bin:to-base64url(bin:hex('FBFFBF'))", "string:-_-_")]
    [Arguments("bin:to-base64url(bin:encode-string('Hello'))", "string:SGVsbG8")]
    [Arguments("bin:to-base64url(xs:hexBinary('FBFF'))", "string:-_8")]
    [Arguments("bin:to-base64url(())", "()")]
    [Arguments("bin:from-base64url('')", "b64:")]
    [Arguments("bin:from-base64url('-_8')", "b64:FBFF")]
    [Arguments("bin:from-base64url('-_8=')", "b64:FBFF")]
    [Arguments("bin:from-base64url('-_ 8\n')", "b64:FBFF")]
    [Arguments("bin:from-base64url('SGVsbG8') => bin:decode-string()", "string:Hello")]
    [Arguments("bin:from-base64url(())", "()")]
    public async Task Constructors_FollowTheSpecificationExamples(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("bin:hex('XYZ')", "non-numeric-character")]
    [Arguments("bin:hex('12 3G')", "non-numeric-character")]
    [Arguments("bin:bin('102')", "non-numeric-character")]
    [Arguments("bin:octal('8')", "non-numeric-character")]
    [Arguments("bin:from-base64url('+/8=')", "conversion-error")]
    [Arguments("bin:from-base64url('a')", "conversion-error")]
    [Arguments("bin:from-base64url('ab=c')", "conversion-error")]
    public async Task Constructors_OfAnInvalidString_RaiseTheModuleError(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code(expression)).IsEqualTo(BinaryHarness.Err(code));
    }

    [Test]
    // An untyped value is cast to xs:hexBinary first, and to xs:base64Binary when that fails (the item coercion rules for a choice type).
    [Arguments("bin:length(xs:untypedAtomic('AA'))", "integer:1")]
    [Arguments("bin:length(xs:untypedAtomic('AAAA'))", "integer:2")]
    [Arguments("bin:length(xs:untypedAtomic('TWFu'))", "integer:3")]
    [Arguments("bin:length(xs:untypedAtomic(' 0AFF '))", "integer:2")]
    [Arguments("bin:length(parse-xml('<a>0AFF</a>')/a)", "integer:2")]
    [Arguments("bin:join((xs:untypedAtomic('AA'), xs:untypedAtomic('TWFu')))", "b64:AA4D616E")]
    [Arguments("bin:to-octets(xs:untypedAtomic('0AFF'))", "integer:10, integer:255")]
    public async Task UntypedArguments_AreCastToABinaryType(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Run(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task UntypedArguments_ThatAreNoBinaryValue_AreACastError(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code("bin:length(xs:untypedAtomic('ZZZ!'))")).IsEqualTo("FORG0001");
        await Assert.That(BinaryHarness.Code("bin:join((bin:hex('AA'), xs:untypedAtomic('!')))")).IsEqualTo("FORG0001");
    }

    [Test]
    [Arguments("bin:from-octets((256))")]
    [Arguments("bin:from-octets((-1))")]
    [Arguments("bin:from-octets((1, 2, 277))")]
    [Arguments("bin:pad-left(bin:hex('FF'), 2, 256)")]
    [Arguments("bin:pad-left(bin:hex('FF'), 1, -3)")]
    [Arguments("bin:pad-right(bin:hex('FF'), 2, -1)")]
    [Arguments("bin:pad-right(bin:hex('FF'), 1, 333)")]
    public async Task Octets_OutsideTheUnsignedByteRange_RaiseOctetOutOfRange(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code(expression)).IsEqualTo(BinaryHarness.Err("octet-out-of-range"));
    }

    [Test]
    [Arguments("bin:from-octets(('a'))")]
    [Arguments("bin:from-octets((1.5))")]
    [Arguments("bin:pad-left(bin:hex('FF'), 2, 'a')")]
    public async Task Octets_OfTheWrongType_AreATypeError(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code(expression)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("bin:from-octets((0, 255))", "b64:00FF")]
    [Arguments("bin:pad-left(bin:hex('FF'), 1, 255)", "b64:FFFF")]
    [Arguments("bin:pad-right(bin:hex('FF'), 1, 0)", "b64:FF00")]
    public async Task Octets_AtTheBoundsOfTheRange_AreAccepted(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Run(expression)).IsEqualTo(expected);
    }

    [Test]
    // bin:part: the offset is zero based; a selection outside the value is an error.
    [Arguments("bin:part(bin:hex('11223344556677'), 0, 4)", "b64:11223344")]
    [Arguments("bin:part(bin:hex('11223344556677'), 4)", "b64:556677")]
    [Arguments("bin:part(bin:hex('11223344556677'), 7)", "b64:")]
    [Arguments("bin:part(bin:hex('11223344556677'), 5, 0)", "b64:")]
    [Arguments("bin:part(bin:hex('11223344556677'), 5, ())", "b64:6677")]
    [Arguments("bin:part((), 0)", "()")]
    [Arguments("bin:part(xs:hexBinary('AABB'), 1, 1)", "b64:BB")]
    // bin:insert-before
    [Arguments("bin:insert-before(bin:hex('FFFF'), 1, bin:hex('00'))", "b64:FF00FF")]
    [Arguments("bin:insert-before(bin:hex('FFFF'), 0, bin:hex('00'))", "b64:00FFFF")]
    [Arguments("bin:insert-before(bin:hex('FFFF'), 2, bin:hex('00'))", "b64:FFFF00")]
    [Arguments("bin:insert-before(bin:hex('FFFF'), 1, ())", "b64:FFFF")]
    [Arguments("bin:insert-before((), 0, bin:hex('00'))", "()")]
    // bin:length, bin:join
    [Arguments("bin:length(bin:hex('FFFF'))", "integer:2")]
    [Arguments("bin:length(bin:hex(''))", "integer:0")]
    [Arguments("bin:length(xs:hexBinary('AABBCC'))", "integer:3")]
    [Arguments("bin:join((bin:hex('0000'), bin:hex('FFFF'), bin:hex('0000')))", "b64:0000FFFF0000")]
    [Arguments("bin:join(())", "b64:")]
    [Arguments("bin:join((1 to 4) ! bin:hex('F0'))", "b64:F0F0F0F0")]
    [Arguments("bin:join((xs:hexBinary('AA'), bin:hex('BB')))", "b64:AABB")]
    // bin:pad-left, bin:pad-right
    [Arguments("bin:pad-left(bin:hex('FFFF'), 3)", "b64:000000FFFF")]
    [Arguments("bin:pad-left(bin:hex('0000'), 3, 255)", "b64:FFFFFF0000")]
    [Arguments("bin:pad-left(bin:hex(''), 8)", "b64:0000000000000000")]
    [Arguments("bin:pad-left(bin:hex('FF'), 2, ())", "b64:0000FF")]
    [Arguments("bin:pad-left((), 2)", "()")]
    [Arguments("bin:pad-right(bin:hex('FFFF'), 3)", "b64:FFFF000000")]
    [Arguments("bin:pad-right(bin:hex('0000'), 3, 255)", "b64:0000FFFFFF")]
    [Arguments("bin:pad-right(bin:hex(''), 8)", "b64:0000000000000000")]
    [Arguments("bin:pad-right(bin:hex('FF'), 0)", "b64:FF")]
    [Arguments("bin:pad-right((), 2)", "()")]
    // bin:find: the offset and the result are zero based.
    [Arguments("bin:find(bin:hex('AABBCCDD'), 0, bin:hex('DD'))", "integer:3")]
    [Arguments("bin:find(bin:hex('AABBCCDD'), 0, bin:hex('FF'))", "()")]
    [Arguments("bin:find(bin:hex('AABBCCDDBBCC'), 2, bin:hex('BBCC'))", "integer:4")]
    [Arguments("bin:find(bin:hex('AABBCCDD'), 2, bin:hex(''))", "integer:2")]
    [Arguments("bin:find(bin:hex('AABB'), 2, bin:hex(''))", "integer:2")]
    [Arguments("bin:find(bin:hex('AABB'), 0, bin:hex('AABBCC'))", "()")]
    [Arguments("bin:find((), 0, bin:hex('AA'))", "()")]
    [Arguments("bin:find(bin:hex('0000000001'), 0, bin:hex('000001'))", "integer:2")]
    [Arguments("bin:find(bin:hex('ABABABAC'), 0, bin:hex('ABABAC'))", "integer:1")]
    [Arguments("bin:find(bin:hex('AAAAAAAB'), 0, bin:hex('AAAB'))", "integer:2")]
    [Arguments("bin:find(bin:hex('0101010102'), 0, bin:hex('0102'))", "integer:3")]
    [Arguments("bin:find(bin:hex('AAAA'), 1, bin:hex('AA'))", "integer:1")]
    [Arguments("bin:find(bin:hex('AAAA'), 2, bin:hex('AA'))", "()")]
    [Arguments("bin:find(bin:hex('AABBAABB'), 0, bin:hex('AABBAABB'))", "integer:0")]
    public async Task Operations_FollowTheSpecificationExamples(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("bin:part(bin:hex('11223344556677'), 8)", "index-out-of-range")]
    [Arguments("bin:part(bin:hex('11223344556677'), -1)", "index-out-of-range")]
    [Arguments("bin:part(bin:hex('11223344556677'), 5, 3)", "index-out-of-range")]
    [Arguments("bin:part(bin:hex('11223344556677'), 99999999999999999999999)", "index-out-of-range")]
    [Arguments("bin:part(bin:hex('11223344556677'), 1, 99999999999999999999999)", "index-out-of-range")]
    [Arguments("bin:part(bin:hex('11223344556677'), 0, -1)", "negative-size")]
    [Arguments("bin:insert-before(bin:hex('FFFF'), 3, bin:hex('00'))", "index-out-of-range")]
    [Arguments("bin:insert-before(bin:hex('FFFF'), -1, bin:hex('00'))", "index-out-of-range")]
    [Arguments("bin:pad-left(bin:hex('FF'), -1)", "negative-size")]
    [Arguments("bin:pad-right(bin:hex('FF'), -1)", "negative-size")]
    [Arguments("bin:find(bin:hex('AABB'), 3, bin:hex('AA'))", "index-out-of-range")]
    [Arguments("bin:find(bin:hex('AABB'), -1, bin:hex('AA'))", "index-out-of-range")]
    public async Task Operations_OutsideTheValue_RaiseTheModuleError(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code(expression)).IsEqualTo(BinaryHarness.Err(code));
    }

    [Test]
    public async Task Operations_DoNotChangeTheirArguments(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                BinaryHarness.Run(
                    "let $a := bin:hex('0102') return (bin:not($a), bin:pad-left($a, 1), bin:shift($a, 3), bin:set-bits($a, 0, true()), $a)"
                )
            )
            .IsEqualTo("b64:FEFD, b64:000102, b64:0810, b64:8102, b64:0102");
    }
}
