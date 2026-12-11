namespace NetEvolve.Schemas.Xml.Tests.Unit.Writer;

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Writer;
using static NetEvolve.Schemas.Xml.Tests.Unit.Writer.WriterHarness;

/// <summary>Pins the W3C canonicalization methods against the byte-for-byte rules and examples of the three recommendations.</summary>
public class W3cCanonicalizationTests
{
    private const string XmlNs = "http://www.w3.org/XML/1998/namespace";
    private const XmlCanonicalizationMethod Inclusive = XmlCanonicalizationMethod.Xml10;
    private const XmlCanonicalizationMethod Exclusive = XmlCanonicalizationMethod.Exclusive10;

    private static string Run(
        Action<XmlWriter, XmlNameTable> script,
        XmlCanonicalizationMethod method,
        params string[] inclusivePrefixes
    )
    {
        var table = NewTable();
        var buffer = new ArrayBufferWriter<byte>();
        var options = new XmlWriterOptions(
            encoding: XmlWriterEncoding.Utf16,
            canonicalization: method,
            inclusiveNamespacePrefixes: inclusivePrefixes
        );
        using (var writer = new XmlWriter(buffer, table, options))
        {
            script(writer, table);
        }

        return new UTF8Encoding(false).GetString(buffer.WrittenSpan);
    }

    private static void Prolog(XmlWriter w, XmlNameTable t)
    {
        w.StartDocument(new XmlDeclaration("1.0", "UTF-8", true));
        w.ProcessingInstruction(t.Intern("xml-stylesheet"), "href=\"doc.xsl\"\n   type=\"text/xsl\"   ");
        w.Doctype(new XmlDoctypeInfo("doc", "", "doc.dtd", ""));
        w.Start("doc");
        w.Text("Hello, world!", XmlTextKind.Text);
        w.Comment(" Comment 1 ");
        w.End("doc");
        w.ProcessingInstruction(t.Intern("pi-without-data"), "");
        w.Comment(" Comment 2 ");
        w.Comment(" Comment 3 ");
        w.EndDocument();
    }

    [Test]
    public async Task Example31_WithoutComments_DropsCommentsDeclarationAndDoctype()
    {
        var actual = Run(Prolog, Inclusive);

        await Assert
            .That(actual)
            .IsEqualTo(
                "<?xml-stylesheet href=\"doc.xsl\"\n   type=\"text/xsl\"   ?>\n<doc>Hello, world!</doc>\n<?pi-without-data?>"
            );
    }

    [Test]
    [Arguments(XmlCanonicalizationMethod.Xml10WithComments)]
    [Arguments(XmlCanonicalizationMethod.Xml11WithComments)]
    [Arguments(XmlCanonicalizationMethod.Exclusive10WithComments)]
    public async Task Example31_WithComments_KeepsCommentsWithLineFeedsAroundTheDocumentElement(
        XmlCanonicalizationMethod method
    )
    {
        var actual = Run(Prolog, method);

        await Assert
            .That(actual)
            .IsEqualTo(
                "<?xml-stylesheet href=\"doc.xsl\"\n   type=\"text/xsl\"   ?>\n<doc>Hello, world!<!-- Comment 1 --></doc>\n<?pi-without-data?>\n<!-- Comment 2 -->\n<!-- Comment 3 -->"
            );
    }

    [Test]
    [Arguments(XmlCanonicalizationMethod.Xml10)]
    [Arguments(XmlCanonicalizationMethod.Xml11)]
    [Arguments(XmlCanonicalizationMethod.Exclusive10)]
    public async Task Escaping_FollowsTheCanonicalRules(XmlCanonicalizationMethod method)
    {
        var actual = Run(
            (w, _) =>
            {
                w.Start("a", attrs: [new Att("b", ">\"\t\n\r&<'")]);
                w.Text("a>b<&\r\"'", XmlTextKind.Text);
                w.Text("<c>", XmlTextKind.CData);
                w.End("a");
            },
            method
        );

        await Assert
            .That(actual)
            .IsEqualTo("<a b=\">&quot;&#x9;&#xA;&#xD;&amp;&lt;'\">a&gt;b&lt;&amp;&#xD;\"'&lt;c&gt;</a>");
    }

    [Test]
    public async Task Output_IsUtf8WithoutByteOrderMark_EvenWhenUtf16IsRequested()
    {
        var table = NewTable();
        var buffer = new ArrayBufferWriter<byte>();
        using (
            var writer = new XmlWriter(
                buffer,
                table,
                new XmlWriterOptions(encoding: XmlWriterEncoding.Utf16, canonicalization: Inclusive)
            )
        )
        {
            writer.Start("a");
            writer.Text("é", XmlTextKind.Text);
            writer.End("a");
        }

        await Assert.That(buffer.WrittenSpan.ToArray()).IsEquivalentTo(Encoding.UTF8.GetBytes("<a>é</a>"));
    }

    [Test]
    public async Task Attributes_SortByNamespaceUriThenLocalName_AfterTheNamespaceDeclarations()
    {
        var actual = Run(
            (w, _) =>
            {
                w.Start(
                    "e",
                    uri: "urn:d",
                    decls: [("z", "http://a"), ("a", "http://b"), ("", "urn:d")],
                    attrs:
                    [
                        new Att("x", "1", "a", "http://b"),
                        new Att("y", "2", "z", "http://a"),
                        new Att("w", "3"),
                        new Att("x", "4", "z", "http://a"),
                    ]
                );
                w.End("e", uri: "urn:d");
            },
            Inclusive
        );

        await Assert
            .That(actual)
            .IsEqualTo(
                "<e xmlns=\"urn:d\" xmlns:a=\"http://b\" xmlns:z=\"http://a\" w=\"3\" z:x=\"4\" z:y=\"2\" a:x=\"1\"></e>"
            );
    }

    [Test]
    public async Task Inclusive_RendersDeclarationsOnlyWhenTheyChangeTheScope()
    {
        var actual = Run(
            (w, _) =>
            {
                w.Start("r", "", "urn:d", decls: [("", "urn:d"), ("p", "urn:p")]);
                w.Start("c", "", "urn:d", decls: [("", "urn:d"), ("p", "urn:p")]);
                w.Start("u", decls: [("", "")]);
                w.End("u");
                w.Start("v", decls: [("", "")]);
                w.End("v");
                w.End("c", "", "urn:d");
                w.End("r", "", "urn:d");
            },
            Inclusive
        );

        await Assert
            .That(actual)
            .IsEqualTo("<r xmlns=\"urn:d\" xmlns:p=\"urn:p\"><c><u xmlns=\"\"></u><v xmlns=\"\"></v></c></r>");
    }

    private static void ExclusiveExample(XmlWriter w, XmlNameTable t)
    {
        w.Start("local", "n0", "foo:bar", decls: [("n0", "foo:bar"), ("n3", "ftp://example.org")]);
        w.Start(
            "elem2",
            "n1",
            "http://example.net",
            decls: [("n1", "http://example.net")],
            attrs: [new Att("lang", "en", "xml", XmlNs)]
        );
        w.Start("stuff", "n3", "ftp://example.org", decls: [("n3", "ftp://example.org")]);
        w.End("stuff", "n3", "ftp://example.org");
        w.End("elem2", "n1", "http://example.net");
        w.End("local", "n0", "foo:bar");
    }

    [Test]
    public async Task Inclusive_ExampleOfTheExclusiveRecommendation_KeepsAncestorDeclarationsOnTheRoot()
    {
        var actual = Run(ExclusiveExample, Inclusive);

        await Assert
            .That(actual)
            .IsEqualTo(
                "<n0:local xmlns:n0=\"foo:bar\" xmlns:n3=\"ftp://example.org\"><n1:elem2 xmlns:n1=\"http://example.net\" xml:lang=\"en\"><n3:stuff></n3:stuff></n1:elem2></n0:local>"
            );
    }

    [Test]
    public async Task Exclusive_ExampleOfTheRecommendation_RendersDeclarationsWhereTheyAreVisiblyUsed()
    {
        var actual = Run(ExclusiveExample, Exclusive);

        await Assert
            .That(actual)
            .IsEqualTo(
                "<n0:local xmlns:n0=\"foo:bar\"><n1:elem2 xmlns:n1=\"http://example.net\" xml:lang=\"en\"><n3:stuff xmlns:n3=\"ftp://example.org\"></n3:stuff></n1:elem2></n0:local>"
            );
    }

    [Test]
    public async Task Exclusive_InclusiveNamespacePrefixes_RenderTheNamedPrefixesOnTheirFirstElement()
    {
        var actual = Run(ExclusiveExample, Exclusive, "n3");

        await Assert
            .That(actual)
            .IsEqualTo(
                "<n0:local xmlns:n0=\"foo:bar\" xmlns:n3=\"ftp://example.org\"><n1:elem2 xmlns:n1=\"http://example.net\" xml:lang=\"en\"><n3:stuff></n3:stuff></n1:elem2></n0:local>"
            );
    }

    private static void DefaultNamespace(XmlWriter w, XmlNameTable t)
    {
        w.Start("a", "p", "urn:p", decls: [("", "urn:d"), ("p", "urn:p")]);
        w.Start("b", "", "urn:d");
        w.Start("c", "", "");
        w.End("c");
        w.End("b", "", "urn:d");
        w.End("a", "p", "urn:p");
    }

    [Test]
    public async Task Exclusive_UnusedDefaultNamespace_IsOmittedUntilItIsUsed()
    {
        var actual = Run(DefaultNamespace, Exclusive);

        await Assert.That(actual).IsEqualTo("<p:a xmlns:p=\"urn:p\"><b xmlns=\"urn:d\"><c xmlns=\"\"></c></b></p:a>");
    }

    [Test]
    public async Task Exclusive_DefaultInInclusivePrefixList_IsRenderedOnTheFirstElement()
    {
        var actual = Run(DefaultNamespace, Exclusive, "#default");

        await Assert.That(actual).IsEqualTo("<p:a xmlns=\"urn:d\" xmlns:p=\"urn:p\"><b><c xmlns=\"\"></c></b></p:a>");
    }

    [Test]
    public async Task Exclusive_AttributePrefix_IsVisiblyUtilized()
    {
        var actual = Run(
            (w, _) =>
            {
                w.Start("a", decls: [("q", "urn:q"), ("unused", "urn:u")], attrs: [new Att("x", "1", "q", "urn:q")]);
                w.End("a");
            },
            Exclusive
        );

        await Assert.That(actual).IsEqualTo("<a xmlns:q=\"urn:q\" q:x=\"1\"></a>");
    }

    [Test]
    public async Task Options_DefaultsAndValues_AreExposed()
    {
        var options = new XmlWriterOptions(
            canonicalization: XmlCanonicalizationMethod.Exclusive10WithComments,
            inclusiveNamespacePrefixes: ["a", "#default"]
        );

        await Assert.That(XmlWriterOptions.Default.Canonicalization).IsEqualTo(XmlCanonicalizationMethod.None);
        await Assert.That(XmlWriterOptions.Default.InclusiveNamespacePrefixes).IsEmpty();
        await Assert.That(options.Canonicalization).IsEqualTo(XmlCanonicalizationMethod.Exclusive10WithComments);
        await Assert.That(options.InclusiveNamespacePrefixes).IsEquivalentTo(new List<string> { "a", "#default" });
    }

    [Test]
    public async Task Options_InclusivePrefixesWithoutExclusiveMethod_Throw()
    {
        await Assert
            .That(() => new XmlWriterOptions(canonicalization: Inclusive, inclusiveNamespacePrefixes: ["a"]))
            .Throws<ArgumentException>();
        await Assert
            .That(() => new XmlWriterOptions(canonicalization: (XmlCanonicalizationMethod)99))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    [Arguments(XmlCanonicalizationMethod.Xml10)]
    [Arguments(XmlCanonicalizationMethod.Xml10WithComments)]
    public async Task Comments_AreValidatedWhetherOrNotTheyAreWritten(XmlCanonicalizationMethod method) =>
        await Assert
            .That(() =>
                Run(
                    (w, _) =>
                    {
                        w.Start("a");
                        w.Comment("--");
                    },
                    method
                )
            )
            .Throws<XmlWriteException>();
}
