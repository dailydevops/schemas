namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The serialization parameters of Serialization 4.0 (draft) that <see cref="SerializationParameters"/> reads under
/// <see cref="SerializationProfile.V40"/>: values, defaults, validation, and that <see cref="SerializationProfile.V31"/> ignores them.
/// </summary>
public class SerializationProfileTests
{
    private const string Output = "http://www.w3.org/2010/xslt-xquery-serialization";

    [Test]
    public async Task V40_WithoutEntries_HasTheDefaults(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(Map(), SerializationProfile.V40);

        await Assert.That(parameters.Canonical).IsFalse();
        await Assert.That(parameters.EscapeSolidus).IsTrue();
        await Assert.That(parameters.JsonLines).IsFalse();
        await Assert.That(parameters.IndentUnit).IsNull();
        await Assert.That(parameters.IndentAttributes).IsFalse();
        await Assert.That(parameters.LineEnding).IsNull();
        await Assert.That(parameters.CsvSeparator).IsEqualTo(',');
        await Assert.That(parameters.CsvQuoteCharacter).IsEqualTo('"');
        await Assert.That(parameters.CsvHeader).IsFalse();
    }

    [Test]
    public async Task V40_Map_ReadsEveryParameter(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(
            Map(
                ("method", Str("csv")),
                ("canonical", XdmItem.FromBoolean(true)),
                ("escape-solidus", XdmItem.FromBoolean(false)),
                ("json-lines", XdmItem.FromBoolean(true)),
                ("indent-unit", Str("\\t")),
                ("indent-attributes", XdmItem.FromBoolean(true)),
                ("line-ending", Str("\\r\\n")),
                ("csv-separator", Str(";")),
                ("csv-quote-character", Str("'")),
                ("csv-header", XdmItem.FromBoolean(true))
            ),
            SerializationProfile.V40
        );

        await Assert.That(parameters.Method).IsEqualTo(SerializationMethod.Csv);
        await Assert.That(parameters.Canonical).IsTrue();
        await Assert.That(parameters.EscapeSolidus).IsFalse();
        await Assert.That(parameters.JsonLines).IsTrue();
        await Assert.That(parameters.IndentUnit).IsEqualTo("\t");
        await Assert.That(parameters.IndentAttributes).IsTrue();
        await Assert.That(parameters.LineEnding).IsEqualTo("\r\n");
        await Assert.That(parameters.CsvSeparator).IsEqualTo(';');
        await Assert.That(parameters.CsvQuoteCharacter).IsEqualTo('\'');
        await Assert.That(parameters.CsvHeader).IsTrue();
    }

    [Test]
    public async Task V40_Element_ReadsEveryParameterWithXsltBooleanSpellings(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(
            Element(
                ("method", "csv"),
                ("canonical", "yes"),
                ("escape-solidus", "no"),
                ("json-lines", "1"),
                ("indent-unit", "    "),
                ("indent-attributes", "true"),
                ("line-ending", "\\n"),
                ("csv-separator", "|"),
                ("csv-quote-character", "'"),
                ("csv-header", "0")
            ),
            SerializationProfile.V40
        );

        await Assert.That(parameters.Method).IsEqualTo(SerializationMethod.Csv);
        await Assert.That(parameters.Canonical).IsTrue();
        await Assert.That(parameters.EscapeSolidus).IsFalse();
        await Assert.That(parameters.JsonLines).IsTrue();
        await Assert.That(parameters.IndentUnit).IsEqualTo("    ");
        await Assert.That(parameters.IndentAttributes).IsTrue();
        await Assert.That(parameters.LineEnding).IsEqualTo("\n");
        await Assert.That(parameters.CsvSeparator).IsEqualTo('|');
        await Assert.That(parameters.CsvQuoteCharacter).IsEqualTo('\'');
        await Assert.That(parameters.CsvHeader).IsFalse();
    }

    [Test]
    public async Task V40_EmptyIndentUnit_IsKeptAsTheEmptyString(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(Map(("indent-unit", Str(""))), SerializationProfile.V40);

        await Assert.That(parameters.IndentUnit).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("\t\t", "\t\t")]
    [Arguments("\\t\\t", "\t\t")]
    [Arguments("\t\\t", "\t\t")]
    [Arguments("  ", "  ")]
    public async Task V40_IndentUnit_AcceptsSpacesOrTabsInEitherSpelling(
        string raw,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(Map(("indent-unit", Str(raw))), SerializationProfile.V40);

        await Assert.That(parameters.IndentUnit).IsEqualTo(expected);
    }

    [Test]
    [Arguments("\\")]
    [Arguments("\t\\")]
    [Arguments("\\x")]
    public async Task V40_IndentUnit_WithABrokenEscape_IsSepm0016(string raw, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var error = Capture(() =>
            SerializationParameters.Read(Map(("indent-unit", Str(raw))), SerializationProfile.V40)
        );

        await Assert.That(error).IsEqualTo("SEPM0016");
    }

    [Test]
    [Arguments("\n", "\n")]
    [Arguments("\\n", "\n")]
    [Arguments("\r", "\r")]
    [Arguments("\\r", "\r")]
    [Arguments("\r\n", "\r\n")]
    [Arguments("\\r\\n", "\r\n")]
    public async Task V40_LineEnding_AcceptsEverySpelling(
        string raw,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(Map(("line-ending", Str(raw))), SerializationProfile.V40);

        await Assert.That(parameters.LineEnding).IsEqualTo(expected);
    }

    [Test]
    public async Task V40_EmptySequence_StandsForTheDefault(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap.Empty.Put(Str("csv-separator"), XdmSequence.Empty).Put(Str("json-lines"), XdmSequence.Empty);
        var parameters = SerializationParameters.Read(map.ToSequence(), SerializationProfile.V40);

        await Assert.That(parameters.CsvSeparator).IsEqualTo(',');
        await Assert.That(parameters.JsonLines).IsFalse();
    }

    [Test]
    [Arguments("indent-unit", " \t")]
    [Arguments("indent-unit", "ab")]
    [Arguments("indent-unit", "\\t ")]
    [Arguments("line-ending", "\r\r")]
    [Arguments("line-ending", "\\n\\r")]
    [Arguments("line-ending", "")]
    [Arguments("csv-separator", "")]
    [Arguments("csv-separator", ";;")]
    [Arguments("csv-separator", "\n")]
    [Arguments("csv-separator", "\r")]
    [Arguments("csv-quote-character", "")]
    [Arguments("csv-quote-character", "''")]
    [Arguments("csv-quote-character", "\n")]
    public async Task V40_InvalidMapString_IsSepm0016(string key, string value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var error = Capture(() => SerializationParameters.Read(Map((key, Str(value))), SerializationProfile.V40));

        await Assert.That(error).IsEqualTo("SEPM0016");
    }

    [Test]
    [Arguments("indent-unit", "ab")]
    [Arguments("line-ending", "\\x")]
    [Arguments("csv-separator", "ab")]
    [Arguments("csv-quote-character", "")]
    [Arguments("canonical", "maybe")]
    [Arguments("escape-solidus", "2")]
    [Arguments("json-lines", "")]
    [Arguments("indent-attributes", "on")]
    [Arguments("csv-header", "Yes")]
    public async Task V40_InvalidElementValue_IsSepm0016(string name, string value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var error = Capture(() => SerializationParameters.Read(Element((name, value)), SerializationProfile.V40));

        await Assert.That(error).IsEqualTo("SEPM0016");
    }

    [Test]
    public async Task V40_ElementWithoutValue_IsSepm0016(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var element = Root(
            $"<output:serialization-parameters xmlns:output=\"{Output}\"><output:json-lines/></output:serialization-parameters>"
        );

        var error = Capture(() => SerializationParameters.Read(element, SerializationProfile.V40));

        await Assert.That(error).IsEqualTo("SEPM0016");
    }

    [Test]
    [Arguments("canonical")]
    [Arguments("escape-solidus")]
    [Arguments("json-lines")]
    [Arguments("indent-attributes")]
    [Arguments("csv-header")]
    public async Task V40_BooleanParameterOfAnotherType_IsXpty0004(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var error = Capture(() => SerializationParameters.Read(Map((key, Str("yes"))), SerializationProfile.V40));

        await Assert.That(error).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task V40_SeparatorEqualToTheQuoteCharacter_IsSepm0016InEitherOrder(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var separator = Capture(() =>
            SerializationParameters.Read(Map(("csv-separator", Str("\""))), SerializationProfile.V40)
        );
        var quote = Capture(() =>
            SerializationParameters.Read(Map(("csv-quote-character", Str(","))), SerializationProfile.V40)
        );
        var element = Capture(() =>
            SerializationParameters.Read(
                Element(("csv-quote-character", ";"), ("csv-separator", ";")),
                SerializationProfile.V40
            )
        );

        await Assert.That(separator).IsEqualTo("SEPM0016");
        await Assert.That(quote).IsEqualTo("SEPM0016");
        await Assert.That(element).IsEqualTo("SEPM0016");
    }

    [Test]
    public async Task V40_SwappedSeparatorAndQuote_IsAccepted(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(
            Map(("csv-separator", Str("\"")), ("csv-quote-character", Str(","))),
            SerializationProfile.V40
        );

        await Assert.That(parameters.CsvSeparator).IsEqualTo('"');
        await Assert.That(parameters.CsvQuoteCharacter).IsEqualTo(',');
    }

    [Test]
    public async Task V40_CsvMethodWithAnUnknownMethod_StaysSesu0013(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var error = Capture(() => SerializationParameters.Read(Map(("method", Str("yaml"))), SerializationProfile.V40));

        await Assert.That(error).IsEqualTo("SESU0013");
    }

    [Test]
    public async Task V31_IgnoresTheNewParametersAndRejectsTheCsvMethod(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(
            Map(
                ("canonical", XdmItem.FromBoolean(true)),
                ("escape-solidus", XdmItem.FromBoolean(false)),
                ("json-lines", XdmItem.FromBoolean(true)),
                ("indent-unit", Str("bad value")),
                ("indent-attributes", Str("not a boolean")),
                ("line-ending", Str("bad")),
                ("csv-separator", Str("ab")),
                ("csv-quote-character", Str("ab")),
                ("csv-header", XdmItem.FromBoolean(true))
            ),
            SerializationProfile.V31
        );

        await Assert.That(parameters.Canonical).IsFalse();
        await Assert.That(parameters.EscapeSolidus).IsTrue();
        await Assert.That(parameters.JsonLines).IsFalse();
        await Assert.That(parameters.IndentUnit).IsNull();
        await Assert.That(parameters.IndentAttributes).IsFalse();
        await Assert.That(parameters.LineEnding).IsNull();
        await Assert.That(parameters.CsvSeparator).IsEqualTo(',');
        await Assert.That(parameters.CsvQuoteCharacter).IsEqualTo('"');
        await Assert.That(parameters.CsvHeader).IsFalse();
        await Assert
            .That(Capture(() => SerializationParameters.Read(Map(("method", Str("csv"))), SerializationProfile.V31)))
            .IsEqualTo("SESU0013");
    }

    [Test]
    public async Task V31_ElementIgnoresTheNewParameters(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(
            Element(("json-lines", "yes"), ("csv-separator", "ab")),
            SerializationProfile.V31
        );

        await Assert.That(parameters.JsonLines).IsFalse();
        await Assert.That(parameters.CsvSeparator).IsEqualTo(',');
    }

    [Test]
    public async Task ReadWithoutProfile_MeansV31(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(Map(("json-lines", XdmItem.FromBoolean(true))));

        await Assert.That(parameters.JsonLines).IsFalse();
    }

    [Test]
    public async Task CsvMethod_BeforeItsOutputExists_IsSesu0013InSerialize(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(Map(("method", Str("csv"))), SerializationProfile.V40);
        var error = Capture(() => SerializeFunction.SerializeItems(XdmSequence.Empty, parameters, XPathLimits.Default));

        await Assert.That(error).IsEqualTo("SESU0013");
    }

    private static string Capture(System.Action action)
    {
        try
        {
            action();
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.Code;
        }

        return "none";
    }

    private static XdmItem Str(string value) => XdmItem.FromString(value);

    private static XdmSequence Map(params (string Key, XdmItem Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(XdmItem.FromString(key), XdmSequence.Create(value));
        }

        return map.ToSequence();
    }

    private static XdmSequence Element(params (string Name, string Value)[] entries)
    {
        var children = string.Concat(entries.Select(e => $"<output:{e.Name} value=\"{e.Value}\"/>"));
        return Root(
            $"<output:serialization-parameters xmlns:output=\"{Output}\">{children}</output:serialization-parameters>"
        );
    }

    private static XdmSequence Root(string xml)
    {
        _ = Delta3Harness.Call("parse-xml", Delta3Harness.Str(xml))[0].TryGetNode(out var document);
        return Delta3Harness.Nodes(Delta3Harness.Child(document, 0));
    }
}
