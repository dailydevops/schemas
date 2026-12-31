namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Binary;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Limits;

/// <summary>
/// The availability of the EXPath Binary Module 4.0 (XPath 4.0 only, no prefix declared by default), calls by keyword argument and as
/// function items, and the resource limits that the functions check before they allocate.
/// </summary>
public class BinaryRegistrationTests
{
    private static bool TryResolve(string local, int arity, XPathVersion version) =>
        FunctionCatalog.Default.Registry.TryResolve(
            XPathStaticContext.Default.ToBuilder().WithVersion(version).Build(),
            new XPathQName(BinaryHarness.Namespace, local),
            arity,
            XPathHostRequirements.None,
            out _
        );

    [Test]
    [Arguments("to-octets", 1, 1)]
    [Arguments("from-octets", 1, 1)]
    [Arguments("to-base64url", 1, 1)]
    [Arguments("from-base64url", 1, 1)]
    [Arguments("hex", 1, 1)]
    [Arguments("bin", 1, 1)]
    [Arguments("octal", 1, 1)]
    [Arguments("part", 2, 3)]
    [Arguments("insert-before", 3, 3)]
    [Arguments("length", 1, 1)]
    [Arguments("join", 1, 1)]
    [Arguments("pad-left", 2, 3)]
    [Arguments("pad-right", 2, 3)]
    [Arguments("find", 3, 3)]
    [Arguments("infer-encoding", 1, 2)]
    [Arguments("decode-string", 1, 4)]
    [Arguments("encode-string", 1, 2)]
    [Arguments("pack-integer", 2, 3)]
    [Arguments("unpack-integer", 3, 4)]
    [Arguments("unpack-unsigned-integer", 3, 4)]
    [Arguments("unpack-double", 2, 3)]
    [Arguments("unpack-float", 2, 3)]
    [Arguments("pack-double", 1, 2)]
    [Arguments("pack-float", 1, 2)]
    [Arguments("or", 2, 2)]
    [Arguments("xor", 2, 2)]
    [Arguments("and", 2, 2)]
    [Arguments("not", 1, 1)]
    [Arguments("shift", 2, 2)]
    [Arguments("rotate", 2, 2)]
    [Arguments("is-bit-set", 2, 2)]
    [Arguments("set-bits", 3, 3)]
    [Arguments("count-bits-set", 1, 1)]
    public async Task Registry_ResolvesTheFunctionInXPath40Only(
        string local,
        int minArity,
        int maxArity,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        for (var arity = 0; arity <= 5; arity++)
        {
            var expected = arity >= minArity && arity <= maxArity;
            await Assert.That(TryResolve(local, arity, XPathVersion.V40)).IsEqualTo(expected);
            await Assert.That(TryResolve(local, arity, XPathVersion.V31)).IsFalse();
            await Assert.That(TryResolve(local, arity, XPathVersion.V30)).IsFalse();
            await Assert.That(TryResolve(local, arity, XPathVersion.V20)).IsFalse();
        }
    }

    [Test]
    public async Task Compile_BelowXPath40_FailsWithAnUnknownFunction(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code("bin:hex('00')", XPathVersion.V31)).IsEqualTo("XPST0017");
    }

    [Test]
    public async Task Compile_WithoutABinding_DoesNotKnowThePrefix(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V40).Build();

        await Assert.That(XPathExpression.TryCompile("bin:hex('00')", statics).Success).IsFalse();
    }

    [Test]
    [Arguments("bin:decode-string(bin:hex('414243'), offset := 1)", "string:BC")]
    [Arguments("bin:decode-string(value := bin:hex('414243'), size := 2)", "string:AB")]
    [Arguments("bin:decode-string(bin:hex('414243'), encoding := 'UTF-8', offset := 2)", "string:C")]
    [Arguments("bin:pad-left(bin:hex('FF'), 2, octet := 1)", "b64:0101FF")]
    [Arguments("bin:pad-left(bin:hex('FF'), count := 2)", "b64:0000FF")]
    [Arguments("bin:part(bin:hex('112233'), offset := 1, size := 1)", "b64:22")]
    [Arguments("bin:pack-integer(256, 2, order := 'LE')", "b64:0001")]
    [Arguments("bin:unpack-integer(bin:hex('0100'), 0, 2, order := 'LE')", "integer:1")]
    [Arguments("bin:infer-encoding(bin:hex('41'), encoding := 'UTF-16BE')?encoding", "string:UTF-16BE")]
    public async Task KeywordArguments_BindByTheParameterNamesOfTheSpecification(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("bin:hex#1('41')", "b64:41")]
    [Arguments("for-each(('41', '4242'), bin:hex#1) ! bin:length(.)", "integer:1, integer:2")]
    [Arguments("bin:join#1((bin:hex('41'), bin:hex('42')))", "b64:4142")]
    [Arguments("bin:decode-string#2(bin:hex('41'), 'UTF-8')", "string:A")]
    [Arguments("function-arity(bin:decode-string#2)", "integer:2")]
    [Arguments("bin:hex('4142') => bin:decode-string()", "string:AB")]
    public async Task FunctionItems_CallTheFunctions(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Run(expression)).IsEqualTo(expected);
    }

    private const string SequenceSize = "{urn:netevolve:schemas:xpath}XP0004";
    private const string StringLength = "{urn:netevolve:schemas:xpath}XP0006";

    private static readonly XPathLimits Small = XPathLimits.Default.WithMaxSequenceSize(16).WithMaxStringLength(8);

    [Test]
    // Every result that would be larger than the budget is refused, and the size is checked as a big integer before any allocation.
    [Arguments("bin:pad-left(bin:hex('00'), 16)")]
    [Arguments("bin:pad-right(bin:hex('00'), 16)")]
    [Arguments("bin:pad-left(bin:hex('00'), 1000000000000)")]
    [Arguments("bin:pad-right(bin:hex('00'), 99999999999999999999999)")]
    [Arguments("bin:pack-integer(1, 17)")]
    [Arguments("bin:pack-integer(1, 99999999999999999999999)")]
    [Arguments("bin:insert-before(bin:pad-left(bin:hex(''), 10), 0, bin:pad-left(bin:hex(''), 10))")]
    [Arguments("bin:join((bin:pad-left(bin:hex(''), 10), bin:pad-left(bin:hex(''), 10)))")]
    [Arguments("bin:pad-right(bin:pad-left(bin:hex(''), 16), 1)")]
    [Arguments("bin:from-base64url('AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA')")]
    [Arguments("bin:hex('0000000000000000000000000000000000')")]
    [Arguments(
        "bin:bin('00000000_00000000_00000000_00000000_00000000_00000000_00000000_00000000_00000000_00000000_00000000_00000000_00000000_00000000_00000000_00000000_00000000')"
    )]
    public async Task Results_BeyondTheSequenceSizeBudget_AreRefused(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Code(expression, limits: Small)).IsEqualTo(SequenceSize);
    }

    [Test]
    [Arguments("bin:pad-left(bin:hex('00'), 15) => bin:length()", "integer:16")]
    [Arguments("bin:pack-integer(1, 16) => bin:length()", "integer:16")]
    [Arguments("bin:to-octets(bin:pad-left(bin:hex(''), 16)) => count()", "integer:16")]
    [Arguments("bin:join((bin:pad-left(bin:hex(''), 8), bin:pad-left(bin:hex(''), 8))) => bin:length()", "integer:16")]
    public async Task Results_WithinTheSequenceSizeBudget_AreProduced(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BinaryHarness.Run(expression, limits: Small)).IsEqualTo(expected);
    }

    [Test]
    public async Task EncodeString_OfAResultBeyondTheBudget_IsRefused(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Seven characters are 14 octets in UTF-16.
        var limits = XPathLimits.Default.WithMaxSequenceSize(10);

        await Assert
            .That(BinaryHarness.Code("bin:encode-string('aaaaaaa', 'UTF-16')", limits: limits))
            .IsEqualTo(SequenceSize);
        await Assert
            .That(BinaryHarness.Run("bin:encode-string('aaaaa', 'UTF-16') => bin:length()", limits: limits))
            .IsEqualTo("integer:10");
    }

    [Test]
    public async Task To_Octets_OfAValueBeyondTheBudget_IsRefused(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var limits = XPathLimits.Default.WithMaxSequenceSize(4);

        await Assert
            .That(BinaryHarness.Code("bin:to-octets(xs:hexBinary('0102030405'))", limits: limits))
            .IsEqualTo(SequenceSize);
    }

    [Test]
    public async Task DecodeString_OfAStringBeyondTheLengthBudget_IsRefused(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(BinaryHarness.Code("bin:decode-string(bin:hex('414141414141414141'))", limits: Small))
            .IsEqualTo(StringLength);
        await Assert
            .That(BinaryHarness.Run("bin:decode-string(bin:hex('4141414141414141'))", limits: Small))
            .IsEqualTo("string:AAAAAAAA");
    }

    [Test]
    public async Task Unpack_OfAnIntegerBeyondTheIntegerBudget_IsRefused(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var limits = XPathLimits.Default.WithMaxIntegerBits(64);

        await Assert
            .That(
                BinaryHarness.Code(
                    "bin:unpack-unsigned-integer(bin:hex('0100000000000000000000'), 0, 11)",
                    limits: limits
                )
            )
            .IsEqualTo("{urn:netevolve:schemas:xpath}XP0008");
    }

    [Test]
    public async Task LargeValues_WithinTheDefaultBudgets_AreProduced(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(BinaryHarness.Run("bin:pad-left(bin:hex('00'), 100000) => bin:length()"))
            .IsEqualTo("integer:100001");
        await Assert
            .That(BinaryHarness.Run("bin:pad-left(bin:hex('01'), 100000) => bin:count-bits-set()"))
            .IsEqualTo("integer:1");
    }
}
