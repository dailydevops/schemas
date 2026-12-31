namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Binary;

using System.Threading;
using System.Threading.Tasks;

/// <summary>The bitwise functions of the EXPath Binary Module 4.0: the logical operations, the shift and the rotation, and the functions on single bits.</summary>
public class BinaryBitwiseTests
{
    [Test]
    [Arguments("bin:and(bin:hex('FF00'), bin:hex('0FF0'))", "b64:0F00")]
    [Arguments("bin:or(bin:hex('FF00'), bin:hex('0FF0'))", "b64:FFF0")]
    [Arguments("bin:xor(bin:hex('FF00'), bin:hex('0FF0'))", "b64:F0F0")]
    [Arguments("bin:and(bin:hex(''), bin:hex(''))", "b64:")]
    [Arguments("bin:and((), bin:hex('FF'))", "()")]
    [Arguments("bin:or(bin:hex('FF'), ())", "()")]
    [Arguments("bin:xor((), ())", "()")]
    [Arguments("bin:and(xs:hexBinary('F0'), bin:hex('3C'))", "b64:30")]
    [Arguments("bin:not(bin:hex('00FF'))", "b64:FF00")]
    [Arguments("bin:not(bin:hex(''))", "b64:")]
    [Arguments("bin:not(())", "()")]
    // bin:shift: the bits move across octet boundaries, and the length stays.
    [Arguments("bin:shift(bin:hex('000001'), 17)", "b64:020000")]
    [Arguments("bin:shift(bin:hex('80'), 1)", "b64:00")]
    [Arguments("bin:shift(bin:hex('01'), -1)", "b64:00")]
    [Arguments("bin:shift(bin:hex('0F'), -2)", "b64:03")]
    [Arguments("bin:shift(bin:hex('0102'), 4)", "b64:1020")]
    [Arguments("bin:shift(bin:hex('0102'), -4)", "b64:0010")]
    [Arguments("bin:shift(bin:hex('01'), 0)", "b64:01")]
    [Arguments("bin:shift(bin:hex('FF'), 8)", "b64:00")]
    [Arguments("bin:shift(bin:hex('FF'), 100)", "b64:00")]
    [Arguments("bin:shift(bin:hex('FF'), -100)", "b64:00")]
    [Arguments("bin:shift(bin:hex('FF'), 99999999999999999999999)", "b64:00")]
    [Arguments("bin:shift(bin:hex('FF'), -99999999999999999999999)", "b64:00")]
    [Arguments("bin:shift(bin:hex(''), 5)", "b64:")]
    [Arguments("bin:shift((), 5)", "()")]
    // bin:rotate
    [Arguments("bin:rotate(bin:hex('81'), 1)", "b64:03")]
    [Arguments("bin:rotate(bin:hex('81'), -1)", "b64:C0")]
    [Arguments("bin:rotate(bin:hex('0102'), 4)", "b64:1020")]
    [Arguments("bin:rotate(bin:hex('0102'), 8)", "b64:0201")]
    [Arguments("bin:rotate(bin:hex('01'), 8)", "b64:01")]
    [Arguments("bin:rotate(bin:hex('01'), -8)", "b64:01")]
    [Arguments("bin:rotate(bin:hex('01'), 0)", "b64:01")]
    [Arguments("bin:rotate(bin:hex('01'), 99999999999999999999)", "b64:80")]
    [Arguments("bin:rotate(bin:hex(''), 3)", "b64:")]
    [Arguments("bin:rotate((), 3)", "()")]
    // bin:is-bit-set: index 0 is the most significant bit of the first octet.
    [Arguments("bin:is-bit-set(bin:hex('80'), 0)", "boolean:True")]
    [Arguments("bin:is-bit-set(bin:hex('80'), 7)", "boolean:False")]
    [Arguments("bin:is-bit-set(bin:hex('0001'), 15)", "boolean:True")]
    [Arguments("bin:is-bit-set(bin:hex('0001'), 8)", "boolean:False")]
    [Arguments("bin:is-bit-set((), 0)", "()")]
    // bin:set-bits
    [Arguments("bin:set-bits(bin:hex('00'), (0, 7), true())", "b64:81")]
    [Arguments("bin:set-bits(bin:hex('FF'), (0, 7), false())", "b64:7E")]
    [Arguments("bin:set-bits(bin:hex('00'), (3, 3, 3), true())", "b64:10")]
    [Arguments("bin:set-bits(bin:hex('0000'), 9, true())", "b64:0040")]
    [Arguments("bin:set-bits(bin:hex('AA'), (), true())", "b64:AA")]
    [Arguments("bin:set-bits((), 0, true())", "()")]
    // bin:count-bits-set
    [Arguments("bin:count-bits-set(bin:hex(''))", "integer:0")]
    [Arguments("bin:count-bits-set(bin:hex('FF_FF_FF_FF'))", "integer:32")]
    [Arguments("bin:count-bits-set(bin:hex('0501'))", "integer:3")]
    [Arguments("bin:count-bits-set(())", "()")]
    public async Task Bitwise_FollowTheSpecificationExamples(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("bin:and(bin:hex('FF'), bin:hex('FFFF'))", "differing-length-arguments")]
    [Arguments("bin:or(bin:hex('FF'), bin:hex(''))", "differing-length-arguments")]
    [Arguments("bin:xor(bin:hex(''), bin:hex('FF'))", "differing-length-arguments")]
    [Arguments("bin:is-bit-set(bin:hex('80'), 8)", "index-out-of-range")]
    [Arguments("bin:is-bit-set(bin:hex('80'), -1)", "index-out-of-range")]
    [Arguments("bin:is-bit-set(bin:hex(''), 0)", "index-out-of-range")]
    [Arguments("bin:is-bit-set(bin:hex('80'), 99999999999999999999999)", "index-out-of-range")]
    [Arguments("bin:set-bits(bin:hex('00'), (0, 8), true())", "index-out-of-range")]
    [Arguments("bin:set-bits(bin:hex('00'), -1, true())", "index-out-of-range")]
    public async Task Bitwise_OutsideTheValue_RaiseTheModuleError(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code(expression)).IsEqualTo(BinaryHarness.Err(code));
    }
}
