namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Binary;

using System.Threading;
using System.Threading.Tasks;

/// <summary>Encoding and decoding of strings, and <c>bin:infer-encoding</c>, in the EXPath Binary Module 4.0.</summary>
public class BinaryStringTests
{
    [Test]
    [Arguments("bin:encode-string('ABC')", "b64:414243")]
    [Arguments("bin:encode-string('ABC', 'UTF-8')", "b64:414243")]
    [Arguments("bin:encode-string('ABC', ())", "b64:414243")]
    [Arguments("bin:encode-string('ABC', 'utf-8')", "b64:414243")]
    [Arguments("bin:encode-string('ABC', 'UTF-16')", "b64:004100420043")]
    [Arguments("bin:encode-string('ABC', 'UTF-16BE')", "b64:004100420043")]
    [Arguments("bin:encode-string('ABC', 'UTF-16LE')", "b64:410042004300")]
    [Arguments("bin:encode-string(codepoints-to-string(65279) || 'ABC', 'UTF-16LE')", "b64:FFFE410042004300")]
    [Arguments("bin:encode-string(codepoints-to-string(65279) || 'A')", "b64:EFBBBF41")]
    [Arguments("bin:encode-string(codepoints-to-string(233), 'ISO-8859-1')", "b64:E9")]
    [Arguments("bin:encode-string(codepoints-to-string(233))", "b64:C3A9")]
    [Arguments("bin:encode-string('AB', 'US-ASCII')", "b64:4142")]
    [Arguments("bin:encode-string(codepoints-to-string(128512))", "b64:F09F9880")]
    [Arguments("bin:encode-string('')", "b64:")]
    [Arguments("bin:encode-string(())", "()")]
    [Arguments("bin:decode-string(bin:hex('41 42 43'))", "string:ABC")]
    [Arguments("bin:decode-string(bin:hex('EFBBBF 41 42 43'))", "string:ABC")]
    [Arguments("bin:decode-string(bin:hex('FFFE 4100 4200 4300'))", "string:ABC")]
    [Arguments("bin:decode-string(bin:hex('FEFF 0041 0042 0043'))", "string:ABC")]
    [Arguments("bin:decode-string(bin:hex('41 42 43'), offset := 1)", "string:BC")]
    [Arguments("bin:decode-string(bin:hex('41 42 43'), offset := 1, size := 1)", "string:B")]
    [Arguments("bin:decode-string(bin:hex('41 42 43'), size := 2)", "string:AB")]
    [Arguments("bin:decode-string(bin:hex('41 42 43 44'), 'UTF-8', 3)", "string:D")]
    [Arguments("bin:decode-string(bin:hex('EFBBBF 41 42 43 44'), (), 3)", "string:ABCD")]
    [Arguments("bin:decode-string(bin:hex('0041 0042'), 'UTF-16BE')", "string:AB")]
    [Arguments("bin:decode-string(bin:hex('0041 0042'), 'UTF-16')", "string:AB")]
    [Arguments("bin:decode-string(bin:hex('4100 4200'), 'UTF-16LE')", "string:AB")]
    [Arguments("bin:decode-string(bin:hex('3132'), 'US-ASCII')", "string:12")]
    [Arguments("bin:decode-string(bin:hex('E9'), 'ISO-8859-1') => string-to-codepoints()", "integer:233")]
    [Arguments("bin:decode-string(bin:hex('C3A9')) => string-to-codepoints()", "integer:233")]
    [Arguments("bin:decode-string(bin:hex('')) ", "string:")]
    [Arguments("bin:decode-string(bin:hex('09 0A 0D 20')) => string-length()", "integer:4")]
    [Arguments("bin:decode-string(xs:hexBinary('4142'))", "string:AB")]
    [Arguments("bin:decode-string((), 'UTF-8')", "()")]
    public async Task Strings_FollowTheSpecificationExamples(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("bin:encode-string('A', 'NO-SUCH-ENCODING')", "unknown-encoding")]
    [Arguments("bin:decode-string(bin:hex('41'), 'NO-SUCH-ENCODING')", "unknown-encoding")]
    [Arguments("bin:decode-string(bin:hex(''), 'X')", "unknown-encoding")]
    [Arguments("bin:infer-encoding(bin:hex('41'), 'NO-SUCH-ENCODING')", "unknown-encoding")]
    [Arguments("bin:encode-string(codepoints-to-string(233), 'US-ASCII')", "conversion-error")]
    [Arguments("bin:encode-string(codepoints-to-string(128512), 'ISO-8859-1')", "conversion-error")]
    [Arguments("bin:decode-string(bin:hex('FF'))", "conversion-error")]
    [Arguments("bin:decode-string(bin:hex('C3'))", "conversion-error")]
    [Arguments("bin:decode-string(bin:hex('80'), 'US-ASCII')", "conversion-error")]
    [Arguments("bin:decode-string(bin:hex('00'), 'UTF-16')", "conversion-error")]
    // An xs:string holds XML characters only.
    [Arguments("bin:decode-string(bin:hex('00'))", "conversion-error")]
    [Arguments("bin:decode-string(bin:hex('41 00 42'))", "conversion-error")]
    [Arguments("bin:decode-string(bin:hex('01'), 'US-ASCII')", "conversion-error")]
    [Arguments("bin:decode-string(bin:hex('0000'), 'UTF-16BE')", "conversion-error")]
    [Arguments("bin:decode-string(bin:hex('FFFF'), 'UTF-16BE')", "conversion-error")]
    [Arguments("bin:decode-string(bin:hex('FFFE'), 'UTF-16BE')", "conversion-error")]
    [Arguments("bin:decode-string(bin:hex('EFBFBE'))", "conversion-error")]
    [Arguments("bin:decode-string(bin:hex('D800 0041'), 'UTF-16BE')", "conversion-error")]
    [Arguments("bin:decode-string(bin:hex('414243'), offset := 4)", "index-out-of-range")]
    [Arguments("bin:decode-string(bin:hex('414243'), offset := -1)", "index-out-of-range")]
    [Arguments("bin:decode-string(bin:hex('414243'), offset := 2, size := 2)", "index-out-of-range")]
    [Arguments("bin:decode-string(bin:hex(''), 'UTF-8', 0, 1)", "index-out-of-range")]
    [Arguments("bin:decode-string(bin:hex('414243'), size := -1)", "negative-size")]
    public async Task Strings_OfAnInvalidEncodingOrValue_RaiseTheModuleError(
        string expression,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code(expression)).IsEqualTo(BinaryHarness.Err(code));
    }

    [Test]
    [Arguments("bin:infer-encoding(bin:hex('41 42 43'))?encoding", "string:UTF-8")]
    [Arguments("bin:infer-encoding(bin:hex('41 42 43'))?offset", "integer:0")]
    [Arguments("bin:infer-encoding(bin:hex('EFBBBF 41 42 43'))?encoding", "string:UTF-8")]
    [Arguments("bin:infer-encoding(bin:hex('EFBBBF 41 42 43'))?offset", "integer:3")]
    [Arguments("bin:infer-encoding(bin:hex('FEFF 0041 0042 0043'))?encoding", "string:UTF-16BE")]
    [Arguments("bin:infer-encoding(bin:hex('FEFF 0041 0042 0043'))?offset", "integer:2")]
    [Arguments("bin:infer-encoding(bin:hex('0041 0042 0043'), 'UTF-16BE')?encoding", "string:UTF-16BE")]
    [Arguments("bin:infer-encoding(bin:hex('0041 0042 0043'), 'UTF-16BE')?offset", "integer:0")]
    [Arguments("bin:infer-encoding(bin:hex('FFFE 4100 4200 4300'))?encoding", "string:UTF-16LE")]
    [Arguments("bin:infer-encoding(bin:hex('FFFE 4100 4200 4300'))?offset", "integer:2")]
    [Arguments("bin:infer-encoding(bin:hex('FFFE 4100 4200 4300'), 'utf-16')?encoding", "string:UTF-16LE")]
    [Arguments("bin:infer-encoding(bin:hex('FFFE 4100 4200 4300'), 'utf-16')?offset", "integer:2")]
    [Arguments("bin:infer-encoding(bin:hex('0041 0042'), 'UTF-16')?encoding", "string:UTF-16BE")]
    [Arguments("bin:infer-encoding(bin:hex('0041 0042'), 'UTF-16')?offset", "integer:0")]
    [Arguments("bin:infer-encoding(bin:hex('E9'), 'ISO-8859-1')?encoding", "string:ISO-8859-1")]
    [Arguments("bin:infer-encoding(bin:hex('EFBBBF 41'), 'UTF-16LE')?offset", "integer:0")]
    [Arguments("bin:infer-encoding(bin:hex(''))?encoding", "string:UTF-8")]
    [Arguments("bin:infer-encoding(bin:hex('FFFE 4100 4200 4300')) instance of map(*)", "boolean:True")]
    [Arguments("bin:infer-encoding(bin:hex('41')) => map:keys() => sort()", "string:encoding, string:offset")]
    public async Task InferEncoding_ReturnsTheEncodingAndTheStartOffset(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Run(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task InferEncoding_WorksWithDecodeString(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string Expression =
            "let $input := bin:hex('FFFE 4100 4200 4300') "
            + "let $found := bin:infer-encoding($input) "
            + "return bin:decode-string($input, $found?encoding, $found?offset)";

        await Assert.That(BinaryHarness.Run(Expression)).IsEqualTo("string:ABC");
    }
}
