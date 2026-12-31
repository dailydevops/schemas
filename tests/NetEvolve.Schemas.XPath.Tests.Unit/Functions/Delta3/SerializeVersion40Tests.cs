namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:serialize</c> under XPath 4.0 (#2989, decision 3): the same function reads the Serialization 4.0 parameters and the
/// <c>csv</c> method, while XPath 3.1 keeps ignoring them.
/// </summary>
public class SerializeVersion40Tests
{
    [Test]
    [Arguments(1)]
    [Arguments(2)]
    public async Task Registry_ResolvesInXPath40(int arity, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Delta3Harness.TryResolve("serialize", arity, out _, XPathVersion.V40)).IsTrue();
    }

    [Test]
    public async Task V40_Csv_WritesTheRows(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var text = Text(
            Delta3Harness.Call("serialize", XPathVersion.V40, Rows(["a", "b"], ["c", "d"]), Params(("method", "csv")))
        );

        await Assert.That(text).IsEqualTo("a,b\nc,d\n");
    }

    [Test]
    public async Task V40_Csv_WithAStringInput_IsSERE0025(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Delta3Harness.ErrorOf("serialize", XPathVersion.V40, Delta3Harness.Str("a"), Params(("method", "csv")))
            )
            .IsEqualTo("SERE0025");
    }

    [Test]
    public async Task V40_Canonical_Xml_WithAStringInput_IsSERE0024(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // A string is not a well-formed XML document, so there is nothing to canonicalize.
        await Assert
            .That(
                Delta3Harness.ErrorOf(
                    "serialize",
                    XPathVersion.V40,
                    Delta3Harness.Str("a"),
                    Params(("method", "xml"), ("canonical", "true"))
                )
            )
            .IsEqualTo("SERE0024");
    }

    [Test]
    public async Task V40_Canonical_Json_WritesTheCanonicalForm(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var text = Text(
            Delta3Harness.Call(
                "serialize",
                XPathVersion.V40,
                Delta3Harness.Str("a/b"),
                Params(("method", "json"), ("canonical", "true"))
            )
        );

        await Assert.That(text).IsEqualTo("\"a/b\"");
    }

    [Test]
    public async Task V40_JsonLines_ReadsTheParameter(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var text = Text(
            Delta3Harness.Call(
                "serialize",
                XPathVersion.V40,
                Delta3Harness.Str("a", "b"),
                Params(("method", "json"), ("json-lines", "true"))
            )
        );

        await Assert.That(text).IsEqualTo("\"a\"\n\"b\"");
    }

    [Test]
    public async Task V31_Csv_IsStillAnUnknownMethod(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Delta3Harness.ErrorOf("serialize", XPathVersion.V31, Delta3Harness.Str("a"), Params(("method", "csv")))
            )
            .IsEqualTo("SESU0013");
    }

    [Test]
    public async Task V31_JsonLines_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Without json-lines a sequence of two items is not one JSON text.
        await Assert
            .That(
                Delta3Harness.ErrorOf(
                    "serialize",
                    XPathVersion.V31,
                    Delta3Harness.Str("a", "b"),
                    Params(("method", "json"), ("json-lines", "true"))
                )
            )
            .IsNotEqualTo("none");
    }

    private static XdmSequence Rows(params string[][] rows)
    {
        var items = new XdmItem[rows.Length];
        for (var i = 0; i < rows.Length; i++)
        {
            var array = XdmArray.Empty;
            foreach (var field in rows[i])
            {
                array = array.Append(Delta3Harness.Str(field));
            }

            items[i] = array.ToItem();
        }

        return XdmSequence.Create(new ReadOnlySpan<XdmItem>(items));
    }

    private static XdmSequence Params(params (string Key, string Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(
                XdmItem.FromString(key),
                value == "true" ? XdmSequence.Create(XdmItem.FromBoolean(true)) : Delta3Harness.Str(value)
            );
        }

        return map.ToSequence();
    }

    private static string Text(XdmSequence result)
    {
        _ = result[0].TryGetString(out var text);
        return text!;
    }
}
