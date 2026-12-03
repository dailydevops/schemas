namespace NetEvolve.Schemas.Xsd.Tests.Unit.Chunked;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

public class ChunkedSequenceDifferentialTests
{
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="root">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="item" type="xs:int" maxOccurs="unbounded"/>
                <xs:element name="text" type="xs:string"/>
              </xs:sequence>
              <xs:attribute name="id" type="xs:int" use="required"/>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private static readonly string[] Instances =
    [
        "<root id=\"1\"><item>1</item><item>2</item><text>café € \U0001F600</text></root>",
        "<root id=\"x\"><item>1</item><item>y</item><text>café € \U0001F600</text></root>\n<!-- trailing -->",
        "<root><item>1</item><unknown/></root>",
        "<root id=\"1\"><item>1</item>\r\n  <item>2</item>\r\n  <text>ééé</text></root",
    ];

    private static IXsdValidator Build() => SchemaValidator.ForXsd().AddSchema(Schema.AsMemory()).Build();

    private static int[] RandomCuts(Random random, int length)
    {
        var count = random.Next(1, Math.Min(length, 40));
        return [.. Enumerable.Range(0, count).Select(_ => random.Next(1, length)).Distinct().OrderBy(c => c)];
    }

    private static string Describe(ValidationResult result) =>
        string.Join("|", result.Issues.Select(i => $"{i.Code}@{i.Location.Line}:{i.Location.Column}:{i.Severity}"));

    private static ValidationResult ValidateSpan(IXsdValidator validator, byte[] bytes) =>
        validator.Validate(bytes.AsSpan());

    private static ValidationResult ValidateSpan(IXsdValidator validator, char[] chars) =>
        validator.Validate(chars.AsSpan());

    private static ValidationResult ValidateSequence(IXsdValidator validator, byte[] bytes, int[] cuts) =>
        validator.Validate(TestSegment<byte>.Split(bytes, cuts));

    private static ValidationResult ValidateSequence(IXsdValidator validator, char[] chars, int[] cuts) =>
        validator.Validate(TestSegment<char>.Split(chars, cuts));

    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    public async Task ByteSequence_RandomSplits_GiveTheVerdictOfTheSpanCore(
        int instance,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = Build();
        var bytes = new UTF8Encoding(false).GetBytes(Instances[instance]);
        var expected = Describe(ValidateSpan(validator, bytes));
        var random = new Random(398 + instance);
        var actual = new List<string>();

        for (var round = 0; round < 150; round++)
        {
            actual.Add(Describe(ValidateSequence(validator, bytes, RandomCuts(random, bytes.Length))));
        }

        await Assert.That(actual.Distinct().ToArray()).IsEquivalentTo([expected]);
    }

    [Test]
    [Arguments(0)]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    public async Task CharSequence_RandomSplits_GiveTheVerdictOfTheSpanCore(
        int instance,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = Build();
        var chars = Instances[instance].ToCharArray();
        var expected = Describe(ValidateSpan(validator, chars));
        var random = new Random(3980 + instance);
        var actual = new List<string>();

        for (var round = 0; round < 150; round++)
        {
            actual.Add(Describe(ValidateSequence(validator, chars, RandomCuts(random, chars.Length))));
        }

        await Assert.That(actual.Distinct().ToArray()).IsEquivalentTo([expected]);
    }

    [Test]
    public async Task ByteSequence_SplitAtEveryByteBoundary_GivesTheVerdictOfTheSpanCore(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = Build();
        var bytes = new UTF8Encoding(false).GetBytes(Instances[0]);
        var expected = Describe(ValidateSpan(validator, bytes));
        var mismatches = new List<int>();

        for (var cut = 1; cut < bytes.Length; cut++)
        {
            if (Describe(ValidateSequence(validator, bytes, [cut])) != expected)
            {
                mismatches.Add(cut);
            }
        }

        await Assert.That(mismatches).IsEmpty();
    }
}
