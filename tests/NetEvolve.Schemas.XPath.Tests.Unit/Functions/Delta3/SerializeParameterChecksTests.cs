namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Delta3;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The checks of the serialization parameters of <c>fn:serialize</c> (Functions and Operators 3.1, 14.8): an
/// <c>output:serialization-parameters</c> element is validated against its schema (SEPM0017, SEPM0018, SEPM0019, XPTY0004), and the
/// values of a parameter map are coerced like arguments of a function.
/// </summary>
public class SerializeParameterChecksTests
{
    private const string Output = "http://www.w3.org/2010/xslt-xquery-serialization";
    private const string Vendor = "http://vendor.example.com/";

    [Test]
    [Arguments("<other/>")]
    [Arguments("<output:serialization-parameters-wrong xmlns:output=\"" + Output + "\"/>")]
    [Arguments("<output:serialization-parameters xmlns:output=\"" + Output + "/wrong\"/>")]
    [Arguments("<serialization-parameters/>")]
    public async Task Element_WithAnotherRoot_IsXpty0004(string xml, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Error(Root(xml))).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Parameters_OfAnotherItemType_AreXpty0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Error(Delta3Harness.Str("method"))).IsEqualTo("XPTY0004");
        await Assert.That(Error(Delta3Harness.Ints(1))).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("<output:use-character-maps value=\"yes\"/><output:indent value=\"yes\"/>")]
    [Arguments("<output:indent value=\"yes\" value2=\"no\"/>")]
    [Arguments("<output:indent value=\"yes\" vendor:value=\"no\" xmlns:vendor=\"" + Vendor + "\"/>")]
    [Arguments("<output:indent xmlns:vendor=\"" + Vendor + "\" vendor:value=\"yes\"/>")]
    [Arguments("<output:indent value=\"yes\"/><output:outdent value=\"yes\"/>")]
    [Arguments("<output:xindent value=\"yes\"/>")]
    [Arguments("<indent value=\"yes\"/>")]
    [Arguments("<output:indent value=\"maybe\"/>")]
    [Arguments("<output:indent/>")]
    [Arguments("<output:indent value=\"yes\">text</output:indent>")]
    [Arguments("<output:indent value=\"yes\"><output:indent/></output:indent>")]
    [Arguments(
        "<output:method value=\"xml\"/><output:indent value=\"maybe\"/><output:suppress-indentation value=\"p\"/>"
    )]
    [Arguments("<output:omit-xml-declaration value=\"maybe\"/>")]
    [Arguments("<output:standalone value=\"maybe\"/>")]
    [Arguments("<output:html-version value=\"five\"/>")]
    [Arguments("<output:cdata-section-elements value=\"zz:e\"/>")]
    [Arguments("<output:media-type/>")]
    [Arguments("<output:media-type>a</output:media-type>")]
    [Arguments("stray text")]
    public async Task Element_NotValidAgainstTheSchema_IsSepm0017(string content, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Error(Parameters(content))).IsEqualTo("SEPM0017");
    }

    [Test]
    public async Task Element_WithAnAttributeOnTheRoot_IsSepm0017(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var element = Root(
            $"<output:serialization-parameters xmlns:output=\"{Output}\" value2=\"no\"><output:indent value=\"yes\"/></output:serialization-parameters>"
        );

        await Assert.That(Error(element)).IsEqualTo("SEPM0017");
    }

    [Test]
    [Arguments(
        "<output:use-character-maps><output:character-map character=\"$\" map-string=\"a\" exchange-rate=\"1\"/></output:use-character-maps>"
    )]
    [Arguments(
        "<output:use-character-maps><output:character-map character=\"$\" map-string=\"a\"/><output:character-mapping character=\"%\" map-string=\"b\"/></output:use-character-maps>"
    )]
    [Arguments(
        "<output:use-character-maps><output:character-map character=\"$$\" map-string=\"a\"/></output:use-character-maps>"
    )]
    [Arguments(
        "<output:use-character-maps><output:character-map character=\"\" map-string=\"a\"/></output:use-character-maps>"
    )]
    [Arguments("<output:use-character-maps><output:character-map map-string=\"a\"/></output:use-character-maps>")]
    [Arguments("<output:use-character-maps><output:character-map character=\"$\"/></output:use-character-maps>")]
    [Arguments(
        "<output:use-character-maps><output:character-map character=\"$\" map-string=\"a\"><x/></output:character-map></output:use-character-maps>"
    )]
    [Arguments("<output:use-character-maps><x/></output:use-character-maps>")]
    public async Task CharacterMapElement_NotValidAgainstTheSchema_IsSepm0017(
        string content,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Error(Parameters(content))).IsEqualTo("SEPM0017");
    }

    [Test]
    [Arguments("<output:indent value=\"yes\"/><output:indent value=\"yes\"/>")]
    [Arguments("<output:indent value=\"yes\"/><output:method value=\"xml\"/><output:indent value=\"no\"/>")]
    [Arguments(
        "<vendor:indent-spaces value=\"3\" xmlns:vendor=\""
            + Vendor
            + "\"/><vendor:indent-spaces xmlns:vendor=\""
            + Vendor
            + "\" value=\"2\"/>"
    )]
    [Arguments("<output:use-character-maps/><output:use-character-maps/>")]
    public async Task Element_WithARepeatedParameter_IsSepm0019(string content, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Error(Parameters(content))).IsEqualTo("SEPM0019");
    }

    [Test]
    public async Task Element_WithTwoMappingsOfOneCharacter_IsSepm0018(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var content =
            "<output:use-character-maps><output:character-map character=\"$\" map-string=\"a\"/>"
            + "<output:character-map character=\"$\" map-string=\"b\"/></output:use-character-maps>";

        await Assert.That(Error(Parameters(content))).IsEqualTo("SEPM0018");
    }

    [Test]
    public async Task Element_WithTheSameVendorNameInAnotherNamespace_IsNotARepetition(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var content =
            "<a:indent-spaces value=\"3\" xmlns:a=\"http://a.example/\"/><b:indent-spaces value=\"2\" xmlns:b=\"http://b.example/\"/>"
            + "<a:other xmlns:a=\"http://a.example/\" anything=\"goes\">text<child/></a:other>";

        await Assert.That(Error(Parameters(content))).IsEqualTo("none");
    }

    [Test]
    public async Task Element_ReadsAnAcceptedWhitespaceAroundTheEnumeratedValues(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(
            Parameters(
                "<output:method value=\" xml \"/><output:omit-xml-declaration value=\" no \"/><output:standalone value=\" yes \"/>"
                    + "<output:indent value=\" yes \"/><output:item-separator value=\"  \"/>"
            )
        );

        await Assert.That(parameters.Method).IsEqualTo(SerializationMethod.Xml);
        await Assert.That(parameters.OmitDeclaration).IsFalse();
        await Assert.That(parameters.Standalone).IsTrue();
        await Assert.That(parameters.Indent).IsTrue();
        await Assert.That(parameters.ItemSeparator).IsEqualTo("  ");
    }

    [Test]
    [Arguments(" no ", "standalone=\"no\"")]
    [Arguments(" yes ", "standalone=\"yes\"")]
    [Arguments(" omit ", null)]
    public async Task Element_Standalone_IsReadWithoutItsWhitespace(
        string value,
        string? expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Parameters(
            $"<output:omit-xml-declaration value=\"no\"/><output:standalone value=\"{value}\"/>"
        );
        var result = Delta3Harness.Call("serialize", Root("<a/>"), parameters);
        _ = result[0].TryGetString(out var text);

        if (expected is null)
        {
            await Assert.That(text!.Contains("standalone", StringComparison.Ordinal)).IsFalse();
        }
        else
        {
            await Assert.That(text!.Contains(expected, StringComparison.Ordinal)).IsTrue();
        }
    }

    [Test]
    public async Task Element_UnderV31_IgnoresTheParametersOfVersion40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var content = "<output:canonical value=\"maybe\"/><output:json-lines/><output:csv-header value=\"yes\"/>";

        await Assert
            .That(Capture(() => SerializationParameters.Read(Parameters(content), SerializationProfile.V31)))
            .IsEqualTo("none");
    }

    [Test]
    public async Task Element_WithAnInvalidVersion40Value_IsSepm0017UnderV40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Capture(() =>
                    SerializationParameters.Read(
                        Parameters("<output:canonical value=\"maybe\"/>"),
                        SerializationProfile.V40
                    )
                )
            )
            .IsEqualTo("SEPM0017");
    }

    [Test]
    public async Task Map_WithQNameKeys_IgnoresTheVendorKeysUnderV31(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var vendor = Map((QNameKey(Vendor, "xindent"), Bool(true)));
        var noNamespace = Map((QNameKey(string.Empty, "indent"), Bool(true)));

        await Assert.That(Capture(() => SerializationParameters.Read(vendor))).IsEqualTo("none");
        await Assert.That(Capture(() => SerializationParameters.Read(noNamespace))).IsEqualTo("none");
        await Assert.That(SerializationParameters.Read(noNamespace).Indent).IsFalse();
    }

    [Test]
    public async Task Map_WithQNameKeys_RejectsOnlyTheKeysWithoutANamespaceUnderV40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var vendor = Map((QNameKey(Vendor, "xindent"), Bool(true)));
        var noNamespace = Map((QNameKey(string.Empty, "indent"), Bool(true)));

        await Assert
            .That(Capture(() => SerializationParameters.Read(vendor, SerializationProfile.V40)))
            .IsEqualTo("none");
        await Assert
            .That(Capture(() => SerializationParameters.Read(noNamespace, SerializationProfile.V40)))
            .IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Map_WithAnUnknownStringKey_IsIgnoredUnderV31AndXpty0004UnderV40(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var map = Map(("method", Str("xml")), ("xindent", Bool(true)));

        await Assert.That(Capture(() => SerializationParameters.Read(map))).IsEqualTo("none");
        await Assert
            .That(Capture(() => SerializationParameters.Read(map, SerializationProfile.V40)))
            .IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Map_ConvertsUntypedValuesToTheTypeOfTheParameter(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(
            Map(
                ("method", Str("xml")),
                ("indent", Untyped("true")),
                ("omit-xml-declaration", Untyped(" 0 ")),
                ("item-separator", Untyped("  ")),
                ("version", Untyped("1.0")),
                ("encoding", Untyped("UTF-8"))
            )
        );

        await Assert.That(parameters.Indent).IsTrue();
        await Assert.That(parameters.OmitDeclaration).IsFalse();
        await Assert.That(parameters.ItemSeparator).IsEqualTo("  ");
        await Assert.That(parameters.Version).IsEqualTo("1.0");
    }

    [Test]
    public async Task Map_WithAnUntypedValueThatIsNotABoolean_IsForg0001(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Capture(() => SerializationParameters.Read(Map(("indent", Untyped("maybe"))))))
            .IsEqualTo("FORG0001");
    }

    [Test]
    public async Task Map_AtomizesAnArrayOfQNames(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var names = XdmArray
            .Create([QName("http://www.saxonica.com", "a"), QName("http://www.saxonica.com", "b"), QName("", "c")])
            .ToItem();

        var parameters = SerializationParameters.Read(
            Map(("method", Str("xml")), ("cdata-section-elements", Seq(names)), ("suppress-indentation", Seq(names)))
        );

        await Assert.That(parameters.CdataSectionElements!.Count).IsEqualTo(3);
        await Assert.That(parameters.CdataSectionElements.Contains("Q{}c")).IsTrue();
        await Assert.That(parameters.SuppressIndentation!.Contains("Q{http://www.saxonica.com}a")).IsTrue();
    }

    [Test]
    [Arguments("standalone")]
    [Arguments("indent")]
    public async Task Map_WithAStringWhereABooleanIsDeclared_IsXpty0004(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Capture(() => SerializationParameters.Read(Map((key, Str(" omit ")))))).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Map_Standalone_AcceptsABooleanAndTheEmptySequence(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(SerializationParameters.Read(Map(("standalone", Bool(true)))).Standalone).IsTrue();
        await Assert.That(SerializationParameters.Read(Map(("standalone", XdmSequence.Empty))).Standalone).IsNull();
    }

    [Test]
    public async Task Map_CharacterMapValues_AreAtomizedAndConvertedUnderV40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(
            Map(("use-character-maps", CharacterMapOfOtherTypes())),
            SerializationProfile.V40
        );

        await Assert.That(parameters.CharacterMap).IsNotNull();
        var result = Delta3Harness.Call(
            "serialize",
            XPathVersion.V40,
            Root("<e>[xml]</e>"),
            Map(("use-character-maps", CharacterMapOfOtherTypes()))
        );
        _ = result[0].TryGetString(out var text);

        await Assert.That(text).IsEqualTo("<e>[json]</e>");
    }

    [Test]
    public async Task Map_CharacterMapValues_MustBeStringsUnderV31(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Delta3Harness.ErrorOf(
                    "serialize",
                    Root("<e>[xml]</e>"),
                    Map(("use-character-maps", CharacterMapOfOtherTypes()))
                )
            )
            .IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Map_WithACharacterMapKeyOfSeveralCharacters_IsSepm0016(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var characters = XdmMap.Empty.Put(XdmItem.FromString("ab"), Delta3Harness.Str("c")).ToSequence();

        await Assert
            .That(Capture(() => SerializationParameters.Read(Map(("use-character-maps", characters)))))
            .IsEqualTo("SEPM0016");
    }

    [Test]
    public async Task Serialize_WithTheParametersOfTheSuite_ReturnsTheDocumentedErrors(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // serialize-xml-009, serialize-xml-019, serialize-xml-024, serialize-xml-017 of the QT3 suite.
        await Assert
            .That(
                Delta3Harness.ErrorOf(
                    "serialize",
                    Root("<a/>"),
                    Parameters("<output:indent value=\"maybe\"/><output:suppress-indentation value=\"p\"/>")
                )
            )
            .IsEqualTo("SEPM0017");
        await Assert
            .That(
                Delta3Harness.ErrorOf(
                    "serialize",
                    Root("<a/>"),
                    Parameters("<output:indent value=\"yes\"/><output:indent value=\"yes\"/>")
                )
            )
            .IsEqualTo("SEPM0019");
        await Assert
            .That(
                Delta3Harness.ErrorOf(
                    "serialize",
                    Root("<a/>"),
                    Root($"<output:serialization-parameters xmlns:output=\"{Output}/wrong\"/>")
                )
            )
            .IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Element_UndeclarePrefixes_IsCheckedAndHasNoEffect(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Error(Parameters("<output:undeclare-prefixes value=\" yes \"/>"))).IsEqualTo("none");
        await Assert.That(Error(Parameters("<output:undeclare-prefixes value=\"maybe\"/>"))).IsEqualTo("SEPM0017");
        await Assert
            .That(Capture(() => SerializationParameters.Read(Map(("undeclare-prefixes", Bool(true))))))
            .IsEqualTo("none");
        await Assert
            .That(Capture(() => SerializationParameters.Read(Map(("undeclare-prefixes", Str("yes"))))))
            .IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Element_IgnoresCommentsAndAttributesOfTheXmlNamespace(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var element = Root(
            $"<output:serialization-parameters xmlns:output=\"{Output}\" xml:lang=\"en\"><!--c--><output:indent xml:lang=\"en\" value=\"yes\"/> <?pi x?></output:serialization-parameters>"
        );

        await Assert.That(SerializationParameters.Read(element).Indent).IsTrue();
    }

    [Test]
    public async Task Element_CharacterMap_ReadsASurrogatePairAndSkipsWhitespaceAndComments(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var content =
            "<output:use-character-maps> <!--c--><output:character-map character=\"\U0001D11E\" map-string=\"G\" xml:lang=\"en\"> </output:character-map></output:use-character-maps>";

        await Assert.That(SerializationParameters.Read(Parameters(content)).CharacterMap).IsNotNull();
        await Assert
            .That(Error(Parameters("<output:use-character-maps>text</output:use-character-maps>")))
            .IsEqualTo("SEPM0017");
        await Assert
            .That(
                Error(
                    Parameters(
                        "<output:use-character-maps><output:character-map character=\"a\" map-string=\"b\">x</output:character-map></output:use-character-maps>"
                    )
                )
            )
            .IsEqualTo("SEPM0017");
        await Assert
            .That(
                Error(
                    Parameters(
                        "<output:use-character-maps><output:character-map character=\"a\" map-string=\"b\" other:x=\"1\" xmlns:other=\"http://other.example/\"/></output:use-character-maps>"
                    )
                )
            )
            .IsEqualTo("SEPM0017");
    }

    [Test]
    public async Task Map_WithAKeyThatIsNeitherAStringNorAQName_IsSepm0016(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Capture(() => SerializationParameters.Read(Map((XdmItem.FromInteger(1), Bool(true))))))
            .IsEqualTo("SEPM0016");
    }

    [Test]
    public async Task Map_ConvertsUntypedValuesOfTheOtherParameters(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(
            Map(
                ("method", Untyped("xml")),
                ("json-node-output-method", Untyped("xml")),
                ("html-version", Untyped("5.0")),
                ("omit-xml-declaration", Untyped("false")),
                ("standalone", Untyped("true")),
                ("allow-duplicate-names", Untyped("1"))
            )
        );

        await Assert.That(parameters.Html5).IsTrue();
        await Assert.That(parameters.OmitDeclaration).IsFalse();
        await Assert.That(parameters.Standalone).IsTrue();
        await Assert.That(parameters.AllowDuplicateNames).IsTrue();
        await Assert
            .That(Capture(() => SerializationParameters.Read(Map(("html-version", Untyped("five"))))))
            .IsEqualTo("FORG0001");
        await Assert
            .That(Capture(() => SerializationParameters.Read(Map(("html-version", Str("5"))))))
            .IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Map_StandaloneStrings_AreAcceptedAsAnExtension(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(SerializationParameters.Read(Map(("standalone", Str("no")))).Standalone).IsFalse();
        await Assert.That(SerializationParameters.Read(Map(("standalone", Str("omit")))).Standalone).IsNull();
        await Assert
            .That(Capture(() => SerializationParameters.Read(Map(("standalone", Str("maybe"))))))
            .IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Map_Version40_ReadsAndConvertsTheNewParametersAndUnknownVendorKeys(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = SerializationParameters.Read(
            Map(("canonical", Untyped("true")), ("json-lines", Bool(true)), ("indent-unit", Untyped("  "))),
            SerializationProfile.V40
        );

        await Assert.That(parameters.Canonical).IsTrue();
        await Assert.That(parameters.JsonLines).IsTrue();
        await Assert.That(parameters.IndentUnit).IsEqualTo("  ");
    }

    private static string Error(XdmSequence parameters) => Capture(() => _ = SerializationParameters.Read(parameters));

    private static string Capture(Action action)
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

    private static XdmSequence Parameters(string content) =>
        Root(
            $"<output:serialization-parameters xmlns:output=\"{Output}\" xmlns:vendor=\"{Vendor}\">{content}</output:serialization-parameters>"
        );

    private static XdmSequence Root(string xml)
    {
        _ = Delta3Harness.Call("parse-xml", Delta3Harness.Str(xml))[0].TryGetNode(out var document);
        return Delta3Harness.Nodes(Delta3Harness.Child(document, 0));
    }

    // The values of the QT3 case serialize-xml-140: an xs:untypedAtomic, an element, and a string.
    private static XdmSequence CharacterMapOfOtherTypes() =>
        XdmMap
            .Empty.Put(XdmItem.FromString("x"), XdmSequence.Create(XdmItem.FromUntypedAtomic("j")))
            .Put(XdmItem.FromString("m"), Root("<e>so</e>"))
            .Put(XdmItem.FromString("l"), Delta3Harness.Str("n"))
            .ToSequence();

    private static XdmSequence Str(string value) => Delta3Harness.Str(value);

    private static XdmSequence Bool(bool value) => XdmSequence.Create(XdmItem.FromBoolean(value));

    private static XdmSequence Untyped(string value) => XdmSequence.Create(XdmItem.FromUntypedAtomic(value));

    private static XdmSequence QName(string ns, string local) =>
        XdmSequence.Create(XdmItem.FromQName(new XdmQName(new XsdQName(ns, local), null)));

    private static XdmItem QNameKey(string ns, string local) =>
        XdmItem.FromQName(new XdmQName(new XsdQName(ns, local), null));

    private static XdmSequence Map(params (string Key, XdmSequence Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(XdmItem.FromString(key), value);
        }

        return map.ToSequence();
    }

    private static XdmSequence Seq(XdmItem item) => XdmSequence.Create(item);

    private static XdmSequence Map(params (XdmItem Key, XdmSequence Value)[] entries)
    {
        var map = XdmMap.Empty;
        foreach (var (key, value) in entries)
        {
            map = map.Put(key, value);
        }

        return map.ToSequence();
    }
}
