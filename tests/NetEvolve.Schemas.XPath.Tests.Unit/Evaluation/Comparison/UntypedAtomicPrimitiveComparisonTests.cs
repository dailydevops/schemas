namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Comparison;

using System.Threading;
using System.Threading.Tasks;
using static Functions.Maps.MapFixture;

/// <summary>An <c>xs:untypedAtomic</c> operand of a general comparison is cast to the type of the other operand (XPath 2.0, 3.5.2).</summary>
public class UntypedAtomicPrimitiveComparisonTests
{
    [Test]
    [Arguments("xs:untypedAtomic('2020') = xs:gYear('2020')", "boolean:True")]
    [Arguments("xs:gYear('2020') = xs:untypedAtomic('2020')", "boolean:True")]
    [Arguments("xs:untypedAtomic('2021') = xs:gYear('2020')", "boolean:False")]
    [Arguments("xs:untypedAtomic('2020-05') = xs:gYearMonth('2020-05')", "boolean:True")]
    [Arguments("xs:untypedAtomic('--05') = xs:gMonth('--05')", "boolean:True")]
    [Arguments("xs:untypedAtomic('--05-17') = xs:gMonthDay('--05-17')", "boolean:True")]
    [Arguments("xs:untypedAtomic('---17') = xs:gDay('---17')", "boolean:True")]
    [Arguments("xs:untypedAtomic('0A') = xs:hexBinary('0A')", "boolean:True")]
    [Arguments("xs:hexBinary('0B') = xs:untypedAtomic('0A')", "boolean:False")]
    [Arguments("xs:untypedAtomic('Cg==') = xs:base64Binary('Cg==')", "boolean:True")]
    public async Task UntypedAtomic_AgainstAGregorianOrBinaryValue_IsCastToThatType(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    public async Task UntypedAtomic_ThatIsNotLexicallyThatType_RaisesForg0001(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var exception = await Assert
            .That(() => Evaluate("xs:untypedAtomic('zz') = xs:hexBinary('0A')"))
            .Throws<NetEvolve.Schemas.XPath.Errors.XPathException>();
        await Assert.That(exception!.Diagnostic.Code).IsEqualTo("FORG0001");
    }
}
