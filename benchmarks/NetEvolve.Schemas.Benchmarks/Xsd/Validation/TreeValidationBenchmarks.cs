namespace NetEvolve.Schemas.Benchmarks.Xsd.Validation;

using System.Globalization;
using System.Text;
using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// Validates a loaded tree of 1000 items through the tree validator with the PSVI level off (the default) and on; the gate of #2313
/// compares the off case with main before the PSVI level existed.
/// </summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class TreeValidationBenchmarks
#pragma warning restore CA1515
{
    private const string SchemaText = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="list">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="item" maxOccurs="unbounded">
                  <xs:complexType>
                    <xs:sequence>
                      <xs:element name="name" type="xs:string"/>
                      <xs:element name="qty" type="xs:int"/>
                    </xs:sequence>
                    <xs:attribute name="id" type="xs:int" use="required"/>
                    <xs:attribute name="kind" type="xs:string" default="std"/>
                  </xs:complexType>
                </xs:element>
              </xs:sequence>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private IXsdValidator _basic = null!;
    private IXsdValidator _full = null!;
    private XmlTree _tree = null!;

    /// <summary>Compiles the schema twice and loads the instance.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _basic = SchemaValidator.ForXsd().AddSchema(SchemaText.AsMemory(), "http://benchmark.invalid/tree.xsd").Build();
        _full = SchemaValidator
            .ForXsd()
            .AddSchema(SchemaText.AsMemory(), "http://benchmark.invalid/tree.xsd")
            .WithPsviLevel(XsdPsviLevel.Full)
            .Build();

        var sb = new StringBuilder("<list>");
        for (var i = 0; i < 1000; i++)
        {
            _ = sb.Append(CultureInfo.InvariantCulture, $"<item id=\"{i}\"><name>n{i}</name><qty>{i}</qty></item>");
        }

        _ = sb.Append("</list>");
        _tree = XmlDocumentLoader.Load(sb.ToString().AsSpan(), null, new Uri("http://benchmark.invalid/i.xml"));
        if (!_basic.ValidateTree(_tree).Result.IsValid || !_full.ValidateTree(_tree).Result.IsValid)
        {
            throw new InvalidOperationException("The instance of the benchmark is not valid.");
        }
    }

    /// <summary>Validates the tree with the PSVI level off.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark(Baseline = true)]
    public int ValidateTreeBasic() => _basic.ValidateTree(_tree).Result.Issues.Count;

    /// <summary>Validates the tree with the PSVI level on.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateTreeFull() => _full.ValidateTree(_tree).Result.Issues.Count;
}
