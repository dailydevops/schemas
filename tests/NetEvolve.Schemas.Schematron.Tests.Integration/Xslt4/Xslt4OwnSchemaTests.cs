namespace NetEvolve.Schemas.Schematron.Tests.Integration.Xslt4;

using System.Buffers;
using System.Text;
using System.Xml.Linq;
using NetEvolve.Schemas.Schematron.Svrl;
using NetEvolve.Schemas.Schematron.Tests.Integration.Conformance.Runner;

/// <summary>
/// The own test schemas of the <c>xslt4</c> query binding. No official suite exists for the binding, so the committed schemas, their
/// synthetic documents, and the expected SVRL are the evidence: the XSLT 3.0 subset and the XPath 4.0 syntax that is merged.
/// </summary>
/// <remarks>
/// Each case is <c>&lt;schema&gt;-&lt;verdict&gt;.xml</c> next to <c>&lt;schema&gt;.sch</c>, with the expected SVRL in
/// <c>&lt;schema&gt;-&lt;verdict&gt;.svrl</c>, where <c>{dir}</c> stands for the folder of the schemas. Whitespace between elements does not take part in the comparison.
/// </remarks>
public class Xslt4OwnSchemaTests
{
    private static readonly string Directory = Path.Combine(
        SchematronSuite.RepositoryRoot,
        "tests",
        "NetEvolve.Schemas.Schematron.Tests.Integration",
        "Xslt4"
    );

    private static readonly string[] Schemas = ["xpath4-syntax", "xslt3-subset"];
    private static readonly string[] Verdicts = ["valid", "invalid"];

    public static IEnumerable<Func<(string Schema, string Verdict)>> Cases() =>
        Schemas.SelectMany(schema => Verdicts.Select(verdict => (Func<(string, string)>)(() => (schema, verdict))));

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task Validate_OwnDocument_YieldsTheExpectedSvrl(
        string schema,
        string verdict,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schemaPath = Path.Combine(Directory, $"{schema}.sch");
        var documentPath = Path.Combine(Directory, $"{schema}-{verdict}.xml");
        var output = new ArrayBufferWriter<byte>();

        var validator = await SchemaValidator
            .ForSchematron(await File.ReadAllBytesAsync(schemaPath, cancellationToken), new Uri(schemaPath).AbsoluteUri)
            .BuildAsync(cancellationToken);
        using (var sink = new SvrlReportSink(output))
        {
            _ = await validator
                .WithReportSink(sink)
                .ValidateAsync(
                    await File.ReadAllBytesAsync(documentPath, cancellationToken),
                    new Uri(documentPath).AbsoluteUri,
                    cancellationToken
                );
        }

        var actual = Normalize(
            Encoding
                .UTF8.GetString(output.WrittenSpan)
                .Replace(new Uri(Directory + "/").AbsoluteUri, "{dir}/", StringComparison.Ordinal)
        );
        var expected = Normalize(
            await File.ReadAllTextAsync(Path.Combine(Directory, $"{schema}-{verdict}.svrl"), cancellationToken)
        );

        await Assert.That(actual).IsEqualTo(expected);
    }

    [Test]
    public async Task Schemas_DeclareTheXslt4Binding()
    {
        foreach (var path in System.IO.Directory.EnumerateFiles(Directory, "*.sch"))
        {
            await Assert.That(XDocument.Load(path).Root!.Attribute("queryBinding")?.Value).IsEqualTo("xslt4");
        }
    }

    private static string Normalize(string svrl)
    {
        var document = XDocument.Parse(svrl, LoadOptions.None);
        foreach (
            var text in document
                .DescendantNodes()
                .OfType<XText>()
                .Where(t => string.IsNullOrWhiteSpace(t.Value))
                .ToList()
        )
        {
            text.Remove();
        }

        return document.ToString(SaveOptions.DisableFormatting);
    }
}
