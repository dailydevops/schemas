namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Keys;

using System;
using NetEvolve.Schemas.Schematron.Xslt.Keys;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Under XPath 1.0 compatibility every key value is keyed by its <c>string()</c> form (#1920).</summary>
public class XsltKeyValueStringKeysTests
{
    private static string Key(XdmItem item, bool stringKeys)
    {
        _ = XsltKeyValue.TryGetKey(item, stringKeys, out var key);
        return key;
    }

    [Test]
    public async Task TryGetKey_NumberAndStringOfTheSameText_AreOneKeyUnderStringKeys()
    {
        await Assert.That(Key(XdmItem.FromInteger(2), true)).IsEqualTo(Key(XdmItem.FromString("2"), true));
        await Assert.That(Key(XdmItem.FromDouble(2d), true)).IsEqualTo(Key(XdmItem.FromString("2"), true));
        await Assert.That(Key(XdmItem.FromBoolean(true), true)).IsEqualTo(Key(XdmItem.FromString("true"), true));
    }

    [Test]
    public async Task TryGetKey_NumberAndStringOfTheSameText_AreDifferentKeysWithoutStringKeys() =>
        await Assert.That(Key(XdmItem.FromInteger(2), false)).IsNotEqualTo(Key(XdmItem.FromString("2"), false));

    [Test]
    public async Task TryGetKey_StringKeysOfANode_IsItsStringValue()
    {
        var node = new NetEvolve.Schemas.XPath.Xdm.Nodes.XPathNode(
            NetEvolve.Schemas.Xml.Model.Loading.XmlDocumentLoader.Load("<r>7</r>".AsSpan()).Document.FirstChild
        );

        await Assert.That(Key(XdmItem.FromNode(node), true)).IsEqualTo(Key(XdmItem.FromInteger(7), true));
    }

    [Test]
    public async Task TryGetKey_StringKeysOfAnItemWithoutAStringForm_IsUnsupported()
    {
        var status = XsltKeyValue.TryGetKey(default, true, out _);

        await Assert.That(status).IsEqualTo(XsltKeyValueStatus.Unsupported);
    }
}
