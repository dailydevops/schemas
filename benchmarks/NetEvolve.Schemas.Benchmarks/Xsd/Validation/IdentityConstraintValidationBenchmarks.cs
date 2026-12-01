namespace NetEvolve.Schemas.Benchmarks.Xsd.Validation;

using System.Text;
using BenchmarkDotNet.Attributes;

/// <summary>Validates a small instance of a schema with xs:key and xs:keyref with this library and <c>System.Xml.Schema</c>.</summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class IdentityConstraintValidationBenchmarks
#pragma warning restore CA1515
{
    private const string SchemaText = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="orders">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="customer" maxOccurs="unbounded">
                  <xs:complexType>
                    <xs:attribute name="id" type="xs:string" use="required"/>
                    <xs:attribute name="region" type="xs:string" use="required"/>
                  </xs:complexType>
                </xs:element>
                <xs:element name="order" maxOccurs="unbounded">
                  <xs:complexType>
                    <xs:attribute name="no" type="xs:string" use="required"/>
                    <xs:attribute name="customer" type="xs:string" use="required"/>
                    <xs:attribute name="region" type="xs:string" use="required"/>
                  </xs:complexType>
                </xs:element>
              </xs:sequence>
            </xs:complexType>
            <xs:key name="customerKey">
              <xs:selector xpath="customer"/>
              <xs:field xpath="@id"/>
              <xs:field xpath="@region"/>
            </xs:key>
            <xs:unique name="orderNo">
              <xs:selector xpath="order"/>
              <xs:field xpath="@no"/>
            </xs:unique>
            <xs:keyref name="orderCustomer" refer="customerKey">
              <xs:selector xpath="order"/>
              <xs:field xpath="@customer"/>
              <xs:field xpath="@region"/>
            </xs:keyref>
          </xs:element>
        </xs:schema>
        """;

    private const string InstanceText = """
        <orders>
          <customer id="c1" region="eu"/>
          <customer id="c2" region="us"/>
          <order no="1" customer="c1" region="eu"/>
          <order no="2" customer="c2" region="us"/>
        </orders>
        """;

    private XsdScenario _scenario = null!;

    /// <summary>Compiles both engines and proves that both accept the instance.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var uri = new Uri("http://benchmark.invalid/identity.xsd");
        var schema = Encoding.UTF8.GetBytes(SchemaText);
        var corpus = new XsdBenchmarkInput.Corpus(uri, new Dictionary<Uri, byte[]> { [uri] = schema }, []);
        _scenario = new XsdScenario(corpus, Encoding.UTF8.GetBytes(InstanceText));
    }

    /// <summary>Baseline: <c>System.Xml</c> validates through a stream.</summary>
    /// <returns>The number of validation events.</returns>
    [Benchmark(Baseline = true)]
    public int ValidateStreamSystemXml() => _scenario.ValidateSystemXml();

    /// <summary>Validates through a stream.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateStream() => _scenario.ValidateStream();

    /// <summary>Validates through a span.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int ValidateSpan() => _scenario.ValidateSpan();
}
