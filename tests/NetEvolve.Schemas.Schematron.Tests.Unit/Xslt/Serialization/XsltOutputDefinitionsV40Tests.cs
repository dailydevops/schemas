namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Serialization;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Serialization;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The serialization parameters of XSLT 4.0 on <c>xsl:output</c> reach the parameter map of the definition (#2989).</summary>
public class XsltOutputDefinitionsV40Tests
{
    private sealed class Problems : IProblemSink
    {
        internal int Count { get; private set; }

        public void Add(in SchematronProblem problem) => Count++;
    }

    private static XsltModuleDeclaration Declaration(string attributes, int precedence = 1)
    {
        var document = XmlDocumentLoader
            .Load(
                $"<xsl:stylesheet version=\"3.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:output {attributes}/></xsl:stylesheet>".AsSpan()
            )
            .Document;
        var root = new XPathNode(document).Node.FirstChild;
        while (root.Kind != XmlNodeKind.Element)
        {
            root = root.NextSibling;
        }

        return new XsltModuleDeclaration(new XPathNode(root.FirstChild), null, precedence);
    }

    private static SerializationParameters Parameters(
        XsltOutputDefinitions definitions,
        SerializationProfile profile
    ) => SerializationParameters.Read(definitions.Unnamed.ToSequence(), profile);

    private static XsltOutputDefinitions Read(params XsltModuleDeclaration[] items)
    {
        var problems = new Problems();
        var ok = XsltOutputDefinitions.TryRead(items, problems, null, CancellationToken.None, out var definitions);
        return ok && problems.Count == 0 ? definitions : throw new InvalidOperationException("Invalid declarations.");
    }

    [Test]
    public async Task Json_Parameters_ReachTheSerializationParameters(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Parameters(
            Read(
                Declaration(
                    "method=\"json\" escape-solidus=\"no\" json-lines=\"yes\" indent=\"yes\" indent-unit=\"\\t\""
                )
            ),
            SerializationProfile.V40
        );

        await Assert.That(parameters.Method).IsEqualTo(SerializationMethod.Json);
        await Assert.That(parameters.EscapeSolidus).IsFalse();
        await Assert.That(parameters.JsonLines).IsTrue();
        await Assert.That(parameters.IndentUnit).IsEqualTo("\t");
    }

    [Test]
    public async Task Xml_Parameters_ReachTheSerializationParameters(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Parameters(
            Read(Declaration("indent-attributes=\"true\" line-ending=\"\\r\\n\"")),
            SerializationProfile.V40
        );

        await Assert.That(parameters.IndentAttributes).IsTrue();
        await Assert.That(parameters.LineEnding).IsEqualTo("\r\n");
    }

    [Test]
    public async Task Csv_Parameters_ReachTheSerializationParameters(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Parameters(
            Read(Declaration("method=\"csv\" csv-separator=\";\" csv-quote-character=\"'\" csv-header=\"1\"")),
            SerializationProfile.V40
        );

        await Assert.That(parameters.Method).IsEqualTo(SerializationMethod.Csv);
        await Assert.That(parameters.CsvSeparator).IsEqualTo(';');
        await Assert.That(parameters.CsvQuoteCharacter).IsEqualTo('\'');
        await Assert.That(parameters.CsvHeader).IsTrue();
    }

    [Test]
    public async Task Csv_SeparatorThatIsASpace_IsNotTrimmed(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Parameters(Read(Declaration("method=\"csv\" csv-separator=\" \"")), SerializationProfile.V40);

        await Assert.That(parameters.CsvSeparator).IsEqualTo(' ');
    }

    [Test]
    public async Task Parameters_UnderTheV31Profile_AreIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Parameters(
            Read(
                Declaration(
                    "escape-solidus=\"no\" json-lines=\"yes\" indent-unit=\"\\t\" line-ending=\"\\r\\n\" csv-header=\"yes\""
                )
            ),
            SerializationProfile.V31
        );

        await Assert.That(parameters.EscapeSolidus).IsTrue();
        await Assert.That(parameters.JsonLines).IsFalse();
        await Assert.That(parameters.IndentUnit).IsNull();
        await Assert.That(parameters.LineEnding).IsNull();
        await Assert.That(parameters.CsvHeader).IsFalse();
    }

    [Test]
    public async Task Parameters_Absent_KeepTheDefaults(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Parameters(Read(Declaration("method=\"xml\"")), SerializationProfile.V40);

        await Assert.That(parameters.EscapeSolidus).IsTrue();
        await Assert.That(parameters.JsonLines).IsFalse();
        await Assert.That(parameters.IndentUnit).IsNull();
        await Assert.That(parameters.CsvSeparator).IsEqualTo(',');
    }

    [Test]
    public async Task Parameters_OfTwoPrecedences_TheHigherWins(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Parameters(
            Read(Declaration("json-lines=\"no\"", 1), Declaration("json-lines=\"yes\"", 2)),
            SerializationProfile.V40
        );

        await Assert.That(parameters.JsonLines).IsTrue();
    }

    [Test]
    public async Task Parameters_OfOnePrecedenceThatDiffer_AreXtse1560(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var problems = new Problems();
        var ok = XsltOutputDefinitions.TryRead(
            [Declaration("line-ending=\"\\n\""), Declaration("line-ending=\"\\r\\n\"")],
            problems,
            null,
            CancellationToken.None,
            out _
        );

        await Assert.That(ok).IsFalse();
        await Assert.That(problems.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Canonical_ReachesTheSerializationParametersUnderTheV40Profile(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var definitions = Read(Declaration("canonical=\"yes\""));

        await Assert.That(definitions.Unnamed.TryGet(XdmItem.FromString("canonical"), out _)).IsTrue();
        await Assert.That(Parameters(definitions, SerializationProfile.V40).Canonical).IsTrue();
        await Assert.That(Parameters(definitions, SerializationProfile.V31).Canonical).IsFalse();
    }

    [Test]
    public async Task Canonical_OfTwoPrecedencesThatDiffer_IsTheHigherOne(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var parameters = Parameters(
            Read(Declaration("canonical=\"yes\"", 1), Declaration("canonical=\"no\"", 2)),
            SerializationProfile.V40
        );

        await Assert.That(parameters.Canonical).IsFalse();
    }
}
