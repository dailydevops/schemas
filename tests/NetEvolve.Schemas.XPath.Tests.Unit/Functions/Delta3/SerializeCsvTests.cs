namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The <c>csv</c> output method (Serialization 4.0, draft), read under <see cref="SerializationProfile.V40"/>: the record of
/// <c>fn:parse-csv</c>, a sequence of arrays, or a JNode that holds one of them; every row ends with the line ending.
/// </summary>
public class SerializeCsvTests
{
    [Test]
    public async Task SequenceOfArrays_WritesOneLinePerRow(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = Many(Row("a", "b"), Row("c", "d"));

        await Assert.That(Serialize(items, V40())).IsEqualTo("a,b\nc,d\n");
    }

    [Test]
    public async Task EmptyInput_IsTheEmptyString(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(XdmSequence.Empty, V40())).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Record_WritesTheRows(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var record = Record(["x", "y"], Row("1", "2"), Row("3", "4"));

        await Assert.That(Serialize(record, V40())).IsEqualTo("1,2\n3,4\n");
    }

    [Test]
    public async Task Record_WithHeader_WritesTheColumnsFirst(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var record = Record(["x", "y"], Row("1", "2"));

        await Assert.That(Serialize(record, V40(("csv-header", Bool(true))))).IsEqualTo("x,y\n1,2\n");
    }

    [Test]
    public async Task Record_WithHeaderAndNoColumns_WritesNoHeader(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var record = Record([], Row("1", "2"));

        await Assert.That(Serialize(record, V40(("csv-header", Bool(true))))).IsEqualTo("1,2\n");
    }

    [Test]
    public async Task SequenceOfArrays_WithHeader_WritesNoHeader(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(Many(Row("a")), V40(("csv-header", Bool(true))))).IsEqualTo("a\n");
    }

    [Test]
    public async Task JNode_WithARecord_IsSerializedByItsValue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Record(["x"], Row("1"));
        var jnode = XPathJNode.Create(in value);

        await Assert.That(Serialize(XdmSequence.Create(XdmItem.FromJNode(in jnode)), V40())).IsEqualTo("1\n");
    }

    [Test]
    public async Task JNode_WithArrays_IsSerializedByItsValue(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = Many(Row("a", "b"), Row("c"));
        var jnode = XPathJNode.Create(in value);

        await Assert.That(Serialize(XdmSequence.Create(XdmItem.FromJNode(in jnode)), V40())).IsEqualTo("a,b\nc\n");
    }

    [Test]
    public async Task Fields_AreCastToStrings(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var row = XdmSequence.Create(
            XdmArray
                .Empty.Append(XdmSequence.Create(XdmItem.FromInteger(42)))
                .Append(XdmSequence.Create(XdmItem.FromBoolean(true)))
                .ToItem()
        );

        await Assert.That(Serialize(row, V40())).IsEqualTo("42,true\n");
    }

    [Test]
    [Arguments("a,b", "\"a,b\"")]
    [Arguments("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [Arguments("one\ntwo", "\"one\ntwo\"")]
    [Arguments("one\rtwo", "\"one\ntwo\"")]
    [Arguments("one\r\ntwo", "\"one\ntwo\"")]
    [Arguments("plain", "plain")]
    [Arguments("", "")]
    public async Task Field_IsQuotedWhenItNeedsIt(string field, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Serialize(Many(Row(field)), V40())).IsEqualTo(expected + "\n");
    }

    [Test]
    public async Task SeparatorAndQuoteCharacter_AreConfigurable(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("csv-separator", Str(";")), ("csv-quote-character", Str("'")));

        await Assert.That(Serialize(Many(Row("a,b", "c;d", "it's")), parameters)).IsEqualTo("a,b;'c;d';'it''s'\n");
    }

    [Test]
    public async Task LineEnding_EndsEveryRowAndReplacesTheLineEndingsOfAField(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("line-ending", Str("\\r\\n")));

        await Assert.That(Serialize(Many(Row("a\r\nb", "c"), Row("d")), parameters)).IsEqualTo("\"a\r\nb\",c\r\nd\r\n");
    }

    [Test]
    public async Task NormalizationForm_IsAppliedToEachField(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("normalization-form", Str("NFC")));

        await Assert.That(Serialize(Many(Row("e\u0301")), parameters)).IsEqualTo("\u00E9\n");
    }

    [Test]
    public async Task CharacterMap_IsAppliedBeforeQuoting(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap.Empty.Put(XdmItem.FromString("#"), Str(","));
        var parameters = V40(("use-character-maps", map.ToSequence()));

        await Assert.That(Serialize(Many(Row("a#b")), parameters)).IsEqualTo("\"a,b\"\n");
    }

    [Test]
    public async Task Encoding_WithAnUnrepresentableCharacter_IsSere0008(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = V40(("encoding", Str("US-ASCII")));

        await Assert.That(Capture(() => Serialize(Many(Row("\u00E9")), parameters))).IsEqualTo("SERE0008");
    }

    [Test]
    public async Task Input_WithoutAnArrayOrRecord_IsSere0025(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Capture(() => Serialize(Str("text"), V40()))).IsEqualTo("SERE0025");
    }

    [Test]
    public async Task Input_MixingArraysAndOtherItems_IsSere0025(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = Many(Row("a")[0], XdmItem.FromString("b"));

        await Assert.That(Capture(() => Serialize(items, V40()))).IsEqualTo("SERE0025");
    }

    [Test]
    public async Task Map_WithoutRowsAndColumns_IsSere0025(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap.Empty.Put(XdmItem.FromString("other"), XdmSequence.Empty);

        await Assert.That(Capture(() => Serialize(map.ToSequence(), V40()))).IsEqualTo("SERE0025");
    }

    [Test]
    public async Task Record_WithoutRows_WritesTheHeaderOnly(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap.Empty.Put(XdmItem.FromString("columns"), Str("a"));

        await Assert.That(Serialize(map.ToSequence(), V40(("csv-header", Bool(true))))).IsEqualTo("a\n");
    }

    [Test]
    public async Task Record_WithoutColumns_WritesTheRows(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = XdmMap.Empty.Put(XdmItem.FromString("rows"), Row("1"));

        await Assert.That(Serialize(map.ToSequence(), V40(("csv-header", Bool(true))))).IsEqualTo("1\n");
    }

    // The fields of a row are the concatenation of the strings of its members; a nested array is atomized.
    [Test]
    public async Task Fields_AreTheConcatenationOfTheMembers(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var two = Many(XdmItem.FromString("a"), XdmItem.FromString("b"));
        var row = XdmSequence.Create(
            XdmArray.Empty.Append(two).Append(XdmSequence.Empty).Append(Row("c", "d")).ToItem()
        );

        await Assert.That(Serialize(row, V40())).IsEqualTo("a,b,c,d\n");
    }

    [Test]
    public async Task Field_WithAMap_IsSere0025(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var row = XdmSequence.Create(XdmArray.Empty.Append(XdmMap.Empty.ToSequence()).ToItem());

        await Assert.That(Capture(() => Serialize(row, V40()))).IsEqualTo("SERE0025");
    }

    [Test]
    public async Task Csv_UnderV31_IsRejectedAsAnUnknownMethod(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var error = Capture(() => SerializationParameters.Read(Map(("method", Str("csv")))));

        await Assert.That(error).IsEqualTo("SESU0013");
    }

    private static string Serialize(XdmSequence items, SerializationParameters parameters) =>
        SerializeFunction.SerializeItems(in items, parameters, XPathLimits.Default);

    private static string Capture(Func<string> action)
    {
        try
        {
            _ = action();
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.Code;
        }

        return "none";
    }

    private static string Capture(Action action) =>
        Capture(() =>
        {
            action();
            return string.Empty;
        });

    private static SerializationParameters V40(params (string Key, XdmSequence Value)[] entries)
    {
        var all = new (string Key, XdmSequence Value)[entries.Length + 1];
        all[0] = ("method", Str("csv"));
        Array.Copy(entries, 0, all, 1, entries.Length);
        return SerializationParameters.Read(Map(all), SerializationProfile.V40);
    }

    private static XdmSequence Map(params (string Key, XdmSequence Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(XdmItem.FromString(key), value);
        }

        return map.ToSequence();
    }

    // One row: an array with one string member per field.
    private static XdmSequence Row(params string[] fields)
    {
        var array = XdmArray.Empty;
        foreach (var field in fields)
        {
            array = array.Append(Str(field));
        }

        return XdmSequence.Create(array.ToItem());
    }

    private static XdmSequence Record(string[] columns, params XdmSequence[] rows)
    {
        var names = new XdmItem[columns.Length];
        for (var i = 0; i < columns.Length; i++)
        {
            names[i] = XdmItem.FromString(columns[i]);
        }

        var items = new XdmItem[rows.Length];
        for (var i = 0; i < rows.Length; i++)
        {
            items[i] = rows[i][0];
        }

        return XdmMap
            .Empty.Put(XdmItem.FromString("columns"), XdmSequence.Create(new ReadOnlySpan<XdmItem>(names)))
            .Put(XdmItem.FromString("rows"), XdmSequence.Create(new ReadOnlySpan<XdmItem>(items)))
            .ToSequence();
    }

    private static XdmSequence Many(params XdmSequence[] rows)
    {
        var items = new XdmItem[rows.Length];
        for (var i = 0; i < rows.Length; i++)
        {
            items[i] = rows[i][0];
        }

        return XdmSequence.Create(new ReadOnlySpan<XdmItem>(items));
    }

    private static XdmSequence Many(params XdmItem[] items) => XdmSequence.Create(new ReadOnlySpan<XdmItem>(items));

    private static XdmSequence Str(string value) => XdmSequence.Create(XdmItem.FromString(value));

    private static XdmSequence Bool(bool value) => XdmSequence.Create(XdmItem.FromBoolean(value));
}
