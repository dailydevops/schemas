namespace NetEvolve.Schemas.Benchmarks.Xsd.Psvi;

using System.Text;
using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// Validates a loaded tree with the default configuration, which has the PSVI properties off (#90 phase 4). The scenario uses only the
/// API that exists before the PSVI activation, so the same file runs on main before phase 2 and on the current branch.
/// </summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
[MemoryDiagnoser]
public class TreeValidationPsviOffBenchmarks
#pragma warning restore CA1515
{
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="num"><xs:union memberTypes="xs:integer xs:boolean"/></xs:simpleType>
          <xs:element name="root">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="item" maxOccurs="unbounded">
                  <xs:complexType>
                    <xs:sequence>
                      <xs:element name="u" type="num"/>
                      <xs:element name="d" type="xs:string" default="dv" minOccurs="0"/>
                      <xs:element name="f" type="xs:int" fixed="5" minOccurs="0"/>
                    </xs:sequence>
                    <xs:attribute name="a" type="xs:int" default="7"/>
                    <xs:attribute name="c" type="xs:string"/>
                  </xs:complexType>
                </xs:element>
              </xs:sequence>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private IXsdValidator _validator = null!;
    private XmlDocumentTree _tree = null!;

    /// <summary>Gets or sets the number of items of the instance.</summary>
    [Params(100, 5000)]
    public int Items { get; set; }

    /// <summary>Builds the validator and the instance tree.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _validator = SchemaValidator.ForXsd().AddSchema(Schema.AsMemory(), "file:///s.xsd").Build();
        var xml = new StringBuilder("<root>");
        for (var i = 0; i < Items; i++)
        {
            _ = xml.Append("<item c=\"z\"><u>").Append(i).Append("</u><d/><f>5</f></item>");
        }

        _tree = XmlDocumentLoader.Load(xml.Append("</root>").ToString().AsSpan(), null, new Uri("file:///i.xml"));
        if (_validator.ValidateTree(_tree).Result.Issues.Count != 0)
        {
            throw new InvalidOperationException("The instance of the benchmark is invalid.");
        }
    }

    /// <summary>Validates the tree with the PSVI properties off.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateTree() => _validator.ValidateTree(_tree).Result.Issues.Count;
}
