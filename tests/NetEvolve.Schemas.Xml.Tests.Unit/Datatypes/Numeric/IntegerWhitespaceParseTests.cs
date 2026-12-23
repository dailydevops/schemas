namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Numeric;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.Numeric;

/// <summary>Characterization of integer span parsing around whitespace, malformed forms and error offsets.</summary>
public class IntegerWhitespaceParseTests
{
    private static IDatatypeDescriptor<XsdInteger> Integer(string name) =>
        (IDatatypeDescriptor<XsdInteger>)BuiltInDatatypes.For(XsdVersion.V11).Get(name);

    [Test]
    [Arguments(" 42", 42L)]
    [Arguments("42 ", 42L)]
    [Arguments("  42  ", 42L)]
    [Arguments("\t42", 42L)]
    [Arguments("42\n", 42L)]
    [Arguments("\r\n 42 \t", 42L)]
    [Arguments(" -7 ", -7L)]
    [Arguments(" +0 ", 0L)]
    [Arguments("42", 42L)]
    [Arguments("-0", 0L)]
    [Arguments("+007", 7L)]
    [Arguments("922337203685477580", 922337203685477580L)]
    public async Task Parse_SurroundingWhitespace_IsCollapsed(string lexical, long expected)
    {
        var result = Integer("integer").Parse(lexical.AsSpan());
        await Assert.That(result.Success).IsTrue();
        await Assert.That(result.Value).IsEqualTo(new XsdInteger(expected));
    }

    [Test]
    public async Task Parse_NineteenDigitsWithSpaces_IsCollapsedAndExact()
    {
        var result = Integer("integer").Parse(" 9223372036854775808 ".AsSpan());
        await Assert.That(result.Success).IsTrue();
        await Assert.That(result.Value.ToString()).IsEqualTo("9223372036854775808");
    }

    [Test]
    [Arguments("", DatatypeError.InvalidLexicalForm, 0)]
    [Arguments("+", DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("-", DatatypeError.InvalidLexicalForm, 1)]
    [Arguments(" ", DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("1 2", DatatypeError.InvalidCharacter, 1)]
    [Arguments(" 1 2 ", DatatypeError.InvalidCharacter, 2)]
    [Arguments("1\t2", DatatypeError.InvalidCharacter, 1)]
    [Arguments("12a", DatatypeError.InvalidCharacter, 2)]
    [Arguments(" 12a", DatatypeError.InvalidCharacter, 3)]
    [Arguments("1.5", DatatypeError.InvalidCharacter, 1)]
    [Arguments("--1", DatatypeError.InvalidCharacter, 1)]
    [Arguments("+ 1", DatatypeError.InvalidCharacter, 1)]
    public async Task Parse_Malformed_ReportsKindAndOffset(string lexical, DatatypeError error, int offset)
    {
        var result = Integer("integer").Parse(lexical.AsSpan());
        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(error);
        await Assert.That(result.ErrorOffset).IsEqualTo(offset);
    }

    [Test]
    [Arguments(" 2147483647 ", true)]
    [Arguments("\t-2147483648\n", true)]
    [Arguments(" 2147483648 ", false)]
    [Arguments(" -2147483649 ", false)]
    [Arguments("2147483648", false)]
    public async Task Parse_BoundedTypeWithWhitespace_AppliesFacets(string lexical, bool accepted)
    {
        var result = Integer("int").Parse(lexical.AsSpan());
        await Assert.That(result.Success).IsEqualTo(accepted);
        if (!accepted)
        {
            await Assert.That(result.Error).IsEqualTo(DatatypeError.FacetViolation);
        }
    }

    [Test]
    [Arguments("42 ")]
    [Arguments(" 42")]
    [Arguments("4 2")]
    [Arguments("+42")]
    [Arguments("x")]
    public async Task Validate_AgreesWithParse(string lexical)
    {
        var descriptor = Integer("int");
        await Assert
            .That(descriptor.Validate(lexical.AsSpan()).IsValid)
            .IsEqualTo(descriptor.Parse(lexical.AsSpan()).Success);
    }
}
