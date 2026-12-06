namespace NetEvolve.Schemas.Xsd.Tests.Unit.SimpleTypes.Compilation;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// Pins the effective facets of restriction chains with three or more steps (#1959): single-valued facets resolve to the nearest
/// step, patterns are ANDed across steps and ORed within one, enumerations restrict as they are declared.
/// </summary>
public sealed class RestrictionChainFacetResolutionTests
{
    private const string Header = "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">";

    private static string Type(string name, string baseType, string facets = "") =>
        $"<xs:simpleType name=\"{name}\"><xs:restriction base=\"{baseType}\">{facets}</xs:restriction></xs:simpleType>";

    private static async Task<bool> IsValidAsync(
        string types,
        string root,
        string instance,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = $"{Header}{types}<xs:element name=\"r\" type=\"{root}\"/></xs:schema>";
        var validator = await SchemaValidator
            .ForXsd()
            .AddSchema(schema.AsMemory(), "urn:test:c.xsd")
            .BuildAsync(cancellationToken);
        var result = await validator.ValidateAsync(instance.AsMemory(), "file:///i.xml", cancellationToken);
        return result.IsValid;
    }

    private static readonly string Bounds =
        Type("a", "xs:int", "<xs:minInclusive value=\"0\"/><xs:maxInclusive value=\"100\"/>")
        + Type("b", "a", "<xs:maxInclusive value=\"80\"/>")
        + Type("c", "b")
        + Type("d", "c", "<xs:minInclusive value=\"10\"/><xs:maxInclusive value=\"60\"/>")
        + Type("e", "d", "<xs:minExclusive value=\"10\"/>");

    [Test]
    [Arguments("<r>9</r>", false)]
    [Arguments("<r>10</r>", false)]
    [Arguments("<r>11</r>", true)]
    [Arguments("<r>60</r>", true)]
    [Arguments("<r>61</r>", false)]
    [Arguments("<r>-1</r>", false)]
    public async Task Bounds_ResolveToTheNearestStepAcrossAnEmptyMiddleStep(
        string instance,
        bool valid,
        CancellationToken cancellationToken
    ) => await Assert.That(await IsValidAsync(Bounds, "e", instance, cancellationToken)).IsEqualTo(valid);

    private static readonly string Patterns =
        Type("a", "xs:string", "<xs:pattern value=\"[a-z]+\"/><xs:pattern value=\"[0-9]+\"/>")
        + Type("b", "a", "<xs:pattern value=\".{2,4}\"/>")
        + Type("c", "b")
        + Type("d", "c", "<xs:pattern value=\"[a-m0-4]+\"/><xs:pattern value=\"x.*\"/>");

    [Test]
    [Arguments("<r>ab</r>", true)]
    [Arguments("<r>12</r>", true)]
    [Arguments("<r>abcd</r>", true)]
    [Arguments("<r>a</r>", false)]
    [Arguments("<r>abcde</r>", false)]
    [Arguments("<r>ax</r>", false)]
    [Arguments("<r>zz</r>", false)]
    [Arguments("<r>56</r>", false)]
    [Arguments("<r>xx</r>", true)]
    public async Task Patterns_AreAndedAcrossStepsAndOredWithinOne(
        string instance,
        bool valid,
        CancellationToken cancellationToken
    ) => await Assert.That(await IsValidAsync(Patterns, "d", instance, cancellationToken)).IsEqualTo(valid);

    private static readonly string Enumerations =
        Type(
            "a",
            "xs:string",
            "<xs:enumeration value=\"p\"/><xs:enumeration value=\"q\"/><xs:enumeration value=\"r\"/><xs:enumeration value=\"s\"/>"
        )
        + Type("b", "a", "<xs:enumeration value=\"p\"/><xs:enumeration value=\"q\"/><xs:enumeration value=\"r\"/>")
        + Type("c", "b")
        + Type("d", "c", "<xs:enumeration value=\"q\"/><xs:enumeration value=\"r\"/>");

    [Test]
    [Arguments("<r>p</r>", false)]
    [Arguments("<r>q</r>", true)]
    [Arguments("<r>r</r>", true)]
    [Arguments("<r>s</r>", false)]
    [Arguments("<r>t</r>", false)]
    public async Task Enumerations_OfASubsetChain_AcceptTheOwnStepValues(
        string instance,
        bool valid,
        CancellationToken cancellationToken
    ) => await Assert.That(await IsValidAsync(Enumerations, "d", instance, cancellationToken)).IsEqualTo(valid);

    private static readonly string Lengths =
        Type("a", "xs:string", "<xs:maxLength value=\"10\"/>")
        + Type("b", "a", "<xs:minLength value=\"2\"/>")
        + Type("c", "b", "<xs:maxLength value=\"6\"/>")
        + Type("d", "c", "<xs:minLength value=\"3\"/>");

    [Test]
    [Arguments("<r>ab</r>", false)]
    [Arguments("<r>abc</r>", true)]
    [Arguments("<r>abcdef</r>", true)]
    [Arguments("<r>abcdefg</r>", false)]
    public async Task Lengths_SpreadOverSteps_ResolveEachKindToItsNearestStep(
        string instance,
        bool valid,
        CancellationToken cancellationToken
    ) => await Assert.That(await IsValidAsync(Lengths, "d", instance, cancellationToken)).IsEqualTo(valid);

    private static readonly string Exact =
        Type("a", "xs:string", "<xs:minLength value=\"1\"/><xs:maxLength value=\"9\"/>")
        + Type("b", "a")
        + Type("c", "b", "<xs:length value=\"4\"/>");

    [Test]
    [Arguments("<r>abcd</r>", true)]
    [Arguments("<r>abc</r>", false)]
    [Arguments("<r>abcde</r>", false)]
    public async Task Length_AfterMinAndMaxLengthSteps_AppliesAlongsideThem(
        string instance,
        bool valid,
        CancellationToken cancellationToken
    ) => await Assert.That(await IsValidAsync(Exact, "c", instance, cancellationToken)).IsEqualTo(valid);

    private static readonly string Digits =
        Type("a", "xs:decimal", "<xs:totalDigits value=\"8\"/><xs:fractionDigits value=\"4\"/>")
        + Type("b", "a", "<xs:fractionDigits value=\"3\"/>")
        + Type("c", "b")
        + Type("d", "c", "<xs:totalDigits value=\"5\"/>");

    [Test]
    [Arguments("<r>12.345</r>", true)]
    [Arguments("<r>12.3456</r>", false)]
    [Arguments("<r>123456</r>", false)]
    [Arguments("<r>1.5</r>", true)]
    public async Task Digits_ResolveToTheNearestStep(
        string instance,
        bool valid,
        CancellationToken cancellationToken
    ) => await Assert.That(await IsValidAsync(Digits, "d", instance, cancellationToken)).IsEqualTo(valid);

    private static readonly string Space =
        Type("a", "xs:string", "<xs:whiteSpace value=\"collapse\"/>")
        + Type("b", "a", "<xs:pattern value=\"[a-z]+( [a-z]+)*\"/>")
        + Type("c", "b")
        + Type("d", "c", "<xs:maxLength value=\"5\"/>");

    [Test]
    [Arguments("<r>  ab   cd </r>", true)]
    [Arguments("<r>ab cdef</r>", false)]
    public async Task WhiteSpace_FromAnEarlierStep_StillNormalizesBeforeLaterFacets(
        string instance,
        bool valid,
        CancellationToken cancellationToken
    ) => await Assert.That(await IsValidAsync(Space, "d", instance, cancellationToken)).IsEqualTo(valid);

    private static readonly string Lists =
        "<xs:simpleType name=\"l\"><xs:list itemType=\"xs:int\"/></xs:simpleType>"
        + Type("a", "l", "<xs:maxLength value=\"5\"/>")
        + Type("b", "a", "<xs:minLength value=\"2\"/>")
        + Type("c", "b", "<xs:maxLength value=\"3\"/>");

    [Test]
    [Arguments("<r>1</r>", false)]
    [Arguments("<r>1 2</r>", true)]
    [Arguments("<r>1 2 3</r>", true)]
    [Arguments("<r>1 2 3 4</r>", false)]
    [Arguments("<r>1 x</r>", false)]
    public async Task ListRestrictions_ResolveLengthPerKind(
        string instance,
        bool valid,
        CancellationToken cancellationToken
    ) => await Assert.That(await IsValidAsync(Lists, "c", instance, cancellationToken)).IsEqualTo(valid);

    private static readonly string Unions =
        "<xs:simpleType name=\"u\"><xs:union memberTypes=\"xs:int xs:boolean\"/></xs:simpleType>"
        + Type("a", "u", "<xs:pattern value=\"[0-9a-z]+\"/>")
        + Type("b", "a")
        + Type("c", "b", "<xs:pattern value=\"[1tf]+.*\"/>");

    [Test]
    [Arguments("<r>1</r>", true)]
    [Arguments("<r>true</r>", true)]
    [Arguments("<r>0</r>", false)]
    [Arguments("<r>x</r>", false)]
    public async Task UnionRestrictions_AndPatternsAcrossSteps(
        string instance,
        bool valid,
        CancellationToken cancellationToken
    ) => await Assert.That(await IsValidAsync(Unions, "c", instance, cancellationToken)).IsEqualTo(valid);

    private static readonly string Uris =
        Type("a", "xs:anyURI", "<xs:maxLength value=\"20\"/>")
        + Type("b", "a", "<xs:pattern value=\"http:.*\"/>")
        + Type("c", "b", "<xs:minLength value=\"10\"/>");

    [Test]
    [Arguments("<r>http://example.org</r>", true)]
    [Arguments("<r>http://a</r>", false)]
    [Arguments("<r>http:/</r>", false)]
    [Arguments("<r>ftp://example.org</r>", false)]
    [Arguments("<r>http://example.org/very/long/path</r>", false)]
    public async Task AnyUri_ChecksLexicalFacetsOfAllSteps(
        string instance,
        bool valid,
        CancellationToken cancellationToken
    ) => await Assert.That(await IsValidAsync(Uris, "c", instance, cancellationToken)).IsEqualTo(valid);

    private static readonly string QNames =
        Type("a", "xs:QName", "<xs:minLength value=\"20\"/>")
        + Type("b", "a")
        + Type("c", "b", "<xs:maxLength value=\"30\"/>");

    [Test]
    public async Task QName_LengthFacetsInAChain_AreNoOps(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var valid = await IsValidAsync(QNames, "c", "<r xmlns:p=\"urn:p\">p:name</r>", cancellationToken);

        await Assert.That(valid).IsTrue();
    }

    [Test]
    public async Task Facets_OfAChainWithoutOwnFacetsInTheMiddle_ShareTheValidatorResult(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // b and c add nothing to a: the type of c validates exactly as a does.
        var types = Type("a", "xs:int", "<xs:maxInclusive value=\"7\"/>") + Type("b", "a") + Type("c", "b");

        await Assert.That(await IsValidAsync(types, "c", "<r>7</r>", cancellationToken)).IsTrue();
        await Assert.That(await IsValidAsync(types, "c", "<r>8</r>", cancellationToken)).IsFalse();
    }

    [Test]
    public async Task Compile_InvalidTighteningThreeStepsDown_ReportsAnIssueAndKeepsBuilding(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // c widens the maxInclusive of b, which Datatypes 4.3.7 forbids.
        var types =
            Type("a", "xs:int", "<xs:maxInclusive value=\"10\"/>")
            + Type("b", "a", "<xs:maxInclusive value=\"5\"/>")
            + Type("c", "b", "<xs:maxInclusive value=\"9\"/>");
        var schema = $"{Header}{types}<xs:element name=\"r\" type=\"c\"/></xs:schema>";

        var codes = new List<string>();
        try
        {
            _ = await SchemaValidator
                .ForXsd()
                .AddSchema(schema.AsMemory(), "urn:test:c.xsd")
                .BuildAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            codes.Add(ex.GetType().Name + ":" + ex.Message);
        }

        await Assert.That(codes).Count().IsEqualTo(1);
    }
}
