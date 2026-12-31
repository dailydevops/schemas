namespace NetEvolve.Schemas.XPath.Tests.Integration.Functions;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// <c>fn:element-to-map</c> over the typed document of a real XSD validation: the schema-determined layout, the typed values, and the
/// mapping of nilled elements (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407, "Schema-based conversion").
/// </summary>
public class XsdElementToMapTests
{
    private const string Schema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:simpleType name="Ints"><xs:list itemType="xs:int"/></xs:simpleType>
          <xs:simpleType name="Zero"><xs:restriction base="xs:string"><xs:maxLength value="0"/></xs:restriction></xs:simpleType>
          <xs:simpleType name="Level"><xs:restriction base="xs:integer"><xs:maxInclusive value="9"/></xs:restriction></xs:simpleType>
          <xs:element name="doc">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="n" type="xs:int"/>
                <xs:element name="lv" type="Level"/>
                <xs:element name="d" type="xs:date"/>
                <xs:element name="b" type="xs:boolean"/>
                <xs:element name="f" type="xs:float"/>
                <xs:element name="s" type="xs:string"/>
                <xs:element name="ints" type="Ints"/>
                <xs:element name="z" type="Zero"/>
                <xs:element name="em"><xs:complexType/></xs:element>
                <xs:element name="ep">
                  <xs:complexType><xs:attribute name="id" type="xs:int"/><xs:attribute name="ds" type="Ints"/></xs:complexType>
                </xs:element>
                <xs:element name="sp">
                  <xs:complexType>
                    <xs:simpleContent>
                      <xs:extension base="xs:decimal"><xs:attribute name="u" type="xs:string"/></xs:extension>
                    </xs:simpleContent>
                  </xs:complexType>
                </xs:element>
                <xs:element name="sc">
                  <xs:complexType>
                    <xs:simpleContent><xs:extension base="xs:date"/></xs:simpleContent>
                  </xs:complexType>
                </xs:element>
                <xs:element name="lst">
                  <xs:complexType>
                    <xs:sequence><xs:element name="i" type="xs:int" maxOccurs="unbounded"/></xs:sequence>
                  </xs:complexType>
                </xs:element>
                <xs:element name="lp">
                  <xs:complexType>
                    <xs:sequence><xs:element name="i" type="xs:int" minOccurs="0" maxOccurs="3"/></xs:sequence>
                    <xs:attribute name="k" type="xs:string"/>
                  </xs:complexType>
                </xs:element>
                <xs:element name="rec">
                  <xs:complexType>
                    <xs:sequence><xs:element name="a" type="xs:string"/><xs:element name="c" type="xs:int"/></xs:sequence>
                  </xs:complexType>
                </xs:element>
                <xs:element name="seq">
                  <xs:complexType>
                    <xs:sequence>
                      <xs:element name="a" type="xs:string"/><xs:element name="c" type="xs:int"/><xs:element name="a" type="xs:string"/>
                    </xs:sequence>
                  </xs:complexType>
                </xs:element>
                <xs:element name="wild">
                  <xs:complexType><xs:sequence><xs:any processContents="skip"/></xs:sequence></xs:complexType>
                </xs:element>
                <xs:element name="mix">
                  <xs:complexType mixed="true">
                    <xs:sequence><xs:element name="i" type="xs:string" minOccurs="0"/></xs:sequence>
                  </xs:complexType>
                </xs:element>
                <xs:element name="nn" type="xs:int" nillable="true"/>
                <xs:element name="nz" type="Zero" nillable="true"/>
                <xs:element name="nl" type="Ints" nillable="true"/>
                <xs:element name="nep" nillable="true">
                  <xs:complexType><xs:attribute name="id" type="xs:int"/></xs:complexType>
                </xs:element>
                <xs:element name="nsp" nillable="true">
                  <xs:complexType>
                    <xs:simpleContent>
                      <xs:extension base="xs:decimal"><xs:attribute name="u" type="xs:string"/></xs:extension>
                    </xs:simpleContent>
                  </xs:complexType>
                </xs:element>
                <xs:element name="nlst" nillable="true">
                  <xs:complexType>
                    <xs:sequence><xs:element name="i" type="xs:int" minOccurs="0" maxOccurs="unbounded"/></xs:sequence>
                  </xs:complexType>
                </xs:element>
                <xs:element name="nlp" nillable="true">
                  <xs:complexType>
                    <xs:sequence><xs:element name="i" type="xs:int" minOccurs="0" maxOccurs="3"/></xs:sequence>
                    <xs:attribute name="k" type="xs:string"/>
                  </xs:complexType>
                </xs:element>
                <xs:element name="nrec" nillable="true">
                  <xs:complexType>
                    <xs:sequence><xs:element name="a" type="xs:string" minOccurs="0"/></xs:sequence>
                    <xs:attribute name="k" type="xs:string"/>
                  </xs:complexType>
                </xs:element>
                <xs:element name="nseq" nillable="true">
                  <xs:complexType>
                    <xs:sequence>
                      <xs:element name="a" type="xs:string"/><xs:element name="c" type="xs:int"/>
                      <xs:element name="a" type="xs:string"/>
                    </xs:sequence>
                    <xs:attribute name="k" type="xs:string"/>
                  </xs:complexType>
                </xs:element>
                <xs:element name="nmix" nillable="true">
                  <xs:complexType mixed="true">
                    <xs:sequence><xs:element name="i" type="xs:string" minOccurs="0"/></xs:sequence>
                    <xs:attribute name="k" type="xs:string"/>
                  </xs:complexType>
                </xs:element>
              </xs:sequence>
              <xs:attribute name="at" type="xs:date"/>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string Instance =
        "<doc xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance' at='2020-02-03'>"
        + "<n>5</n><lv>7</lv><d>2023-03-20</d><b>true</b><f>1.5</f><s>12</s><ints>1 2 3</ints><z></z><em/>"
        + "<ep id='4' ds='7 8'/><sp u='x'>1.50</sp><sc>2024-01-02</sc>"
        + "<lst><i>1</i><i>2</i></lst><lp k='q'><i>1</i><i>2</i></lp><rec><a>x</a><c>3</c></rec>"
        + "<seq><a>x</a><c>3</c><a>y</a></seq><wild><anything/></wild><mix>t<i>u</i>v</mix>"
        + "<nn xsi:nil='true'/><nz xsi:nil='true'/><nl xsi:nil='true'/><nep id='1' xsi:nil='true'/>"
        + "<nsp u='x' xsi:nil='true'/><nlst xsi:nil='true'/><nlp k='q' xsi:nil='true'/><nrec k='q' xsi:nil='true'/>"
        + "<nseq k='q' xsi:nil='true'/><nmix k='q' xsi:nil='true'/></doc>";

    private const string SchemaTwo = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:group name="G">
            <xs:sequence><xs:element name="g1" type="xs:string"/><xs:element name="g2" type="xs:string"/></xs:sequence>
          </xs:group>
          <xs:complexType name="Base"><xs:sequence><xs:element name="b" type="xs:string"/></xs:sequence></xs:complexType>
          <xs:complexType name="Ext">
            <xs:complexContent>
              <xs:extension base="Base"><xs:sequence><xs:element name="e" type="xs:string"/></xs:sequence></xs:extension>
            </xs:complexContent>
          </xs:complexType>
          <xs:simpleType name="Ints"><xs:list itemType="xs:int"/></xs:simpleType>
          <xs:simpleType name="EnumEmpty">
            <xs:restriction base="xs:string"><xs:enumeration value=""/></xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="PatEmpty">
            <xs:restriction base="xs:string"><xs:pattern value=""/></xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="BinEmpty">
            <xs:restriction base="xs:hexBinary"><xs:maxLength value="0"/></xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="EnumFull">
            <xs:restriction base="xs:string"><xs:enumeration value=""/><xs:enumeration value="a"/></xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="ListEnumEmpty">
            <xs:restriction base="Ints"><xs:enumeration value=""/></xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="ListEnumFull">
            <xs:restriction base="Ints"><xs:enumeration value="1 2"/></xs:restriction>
          </xs:simpleType>
          <xs:simpleType name="PatFull">
            <xs:restriction base="xs:string"><xs:pattern value="a*"/></xs:restriction>
          </xs:simpleType>
          <xs:element name="r">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="ints" type="Ints"/>
                <xs:element name="lst">
                  <xs:complexType>
                    <xs:sequence><xs:element name="i" type="xs:int" maxOccurs="unbounded"/></xs:sequence>
                  </xs:complexType>
                </xs:element>
                <xs:element name="grp"><xs:complexType><xs:group ref="G"/></xs:complexType></xs:element>
                <xs:element name="grp2">
                  <xs:complexType><xs:sequence><xs:group ref="G" maxOccurs="2"/></xs:sequence></xs:complexType>
                </xs:element>
                <xs:element name="ch">
                  <xs:complexType>
                    <xs:choice maxOccurs="unbounded">
                      <xs:element name="p" type="xs:string"/><xs:element name="q" type="xs:string"/>
                    </xs:choice>
                  </xs:complexType>
                </xs:element>
                <xs:element name="ext" type="Ext"/>
                <xs:element name="ee" type="EnumEmpty"/>
                <xs:element name="pe" type="PatEmpty"/>
                <xs:element name="be" type="BinEmpty"/>
                <xs:element name="zero">
                  <xs:complexType>
                    <xs:sequence>
                      <xs:element name="never" type="xs:string" minOccurs="0" maxOccurs="0"/>
                      <xs:element name="only" type="xs:string" maxOccurs="3"/>
                    </xs:sequence>
                  </xs:complexType>
                </xs:element>
                <xs:element name="wz">
                  <xs:complexType>
                    <xs:sequence>
                      <xs:any minOccurs="0" maxOccurs="0" processContents="skip"/>
                      <xs:element name="k" type="xs:string"/>
                    </xs:sequence>
                  </xs:complexType>
                </xs:element>
                <xs:element name="ef" type="EnumFull"/>
                <xs:element name="le" type="ListEnumEmpty"/>
                <xs:element name="lf" type="ListEnumFull"/>
                <xs:element name="pf" type="PatFull"/>
                <xs:element name="at" type="xs:anyType"/>
                <xs:element name="x"/>
              </xs:sequence>
              <xs:attribute name="u"/>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string InstanceTwo =
        "<r u=\"12\"><ints>7</ints><lst><i>1</i></lst><grp><g1>a</g1><g2>b</g2></grp>"
        + "<grp2><g1>a</g1><g2>b</g2><g1>c</g1><g2>d</g2></grp2><ch><p>1</p><q>2</q><p>3</p></ch>"
        + "<ext><b>x</b><e>y</e></ext><ee></ee><pe></pe><be></be><zero><only>a</only></zero><wz><k>z</k></wz>"
        + "<ef></ef><le></le><lf>1 2</lf><pf></pf><at>t</at><x a=\"12\"><c>1</c></x></r>";

    private static readonly IXsdValidator ValidatorTwo = SchemaValidator
        .ForXsd()
        .AddSchema(SchemaTwo.AsMemory(), "file:///element-map-two.xsd")
        .Build();

    private static readonly IXsdValidator Validator = SchemaValidator
        .ForXsd()
        .AddSchema(Schema.AsMemory(), "file:///element-map.xsd")
        .Build();

    private static XsdAnnotatedResult Annotated()
    {
        var tree = XmlDocumentLoader.Load(Instance.AsSpan(), null, new Uri("file:///element-map.xml"));
        var result = Validator.ValidateTree(tree, CancellationToken.None);
        return result.Result.IsValid ? result : throw new InvalidOperationException("The fixture must be valid.");
    }

    private static bool Boolean(string expression, bool typed = true)
    {
        var annotated = Annotated();
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithSchemaProvider(Validator.ToXPathSchemaProvider())
            .Build();
        using var evaluation = new XPathEvaluationContext { TypedDocument = typed ? annotated : null };
        evaluation.SetContextItem(XdmItem.FromNode(new XPathNode(annotated.Document.Document)));
        var compiled = XPathExpression.TryCompile(expression, statics, XPathEngine.AllSlots);
        var value = (compiled.Success ? compiled.Expression! : throw new XPathException(compiled.Diagnostic)).Evaluate(
            evaluation
        );
        return value.Count == 1 && value[0].TryGetBoolean(out var flag) && flag;
    }

    private const string Nil = "xs:QName('fn:null')";

    [Test]
    [Arguments("deep-equal(element-to-map(/doc/n), map{'n':5}) and element-to-map(/doc/n)?n instance of xs:integer")]
    [Arguments(
        "deep-equal(element-to-map(/doc/lv), map{'lv':7}) and element-to-map(/doc/lv)?lv instance of xs:integer"
    )]
    [Arguments("element-to-map(/doc/d)?d instance of xs:date")]
    [Arguments("element-to-map(/doc/b)?b instance of xs:boolean and element-to-map(/doc/b)?b")]
    [Arguments("element-to-map(/doc/f)?f instance of xs:double")]
    [Arguments("element-to-map(/doc/s)?s instance of xs:string and element-to-map(/doc/s)?s eq '12'")]
    [Arguments(
        "deep-equal(element-to-map(/doc/ints), map{'ints':[1,2,3]}) and element-to-map(/doc/ints)?ints?1 instance of xs:int"
    )]
    [Arguments("deep-equal(element-to-map(/doc/z), map{'z':''})")]
    [Arguments("deep-equal(element-to-map(/doc/em), map{'em':''})")]
    [Arguments("deep-equal(element-to-map(/doc/ep), map{'ep':map{'@id':4,'@ds':[7,8]}})")]
    [Arguments("deep-equal(element-to-map(/doc/sp), map{'sp':map{'@u':'x','#content':1.5}})")]
    [Arguments("element-to-map(/doc/sp)?sp?('#content') instance of xs:decimal")]
    [Arguments("element-to-map(/doc/sc)?sc instance of xs:date")]
    [Arguments("deep-equal(element-to-map(/doc/lst), map{'lst':[1,2]})")]
    [Arguments("deep-equal(element-to-map(/doc/lp), map{'lp':map{'@k':'q','i':[1,2]}})")]
    [Arguments("deep-equal(element-to-map(/doc/rec), map{'rec':map{'a':'x','c':3}})")]
    [Arguments("deep-equal(element-to-map(/doc/seq), map{'seq':[map{'a':'x'},map{'c':3},map{'a':'y'}]})")]
    [Arguments("deep-equal(element-to-map(/doc/wild), map{'wild':[map{'anything':''}]})")]
    [Arguments(
        "deep-equal(element-to-map(/doc/mix), map{'mix':[xs:untypedAtomic('t'),map{'i':'u'},xs:untypedAtomic('v')]})"
    )]
    [Arguments("element-to-map(/doc)?doc?('@at') instance of xs:date")]
    [Arguments("element-to-map(/doc)?doc?n instance of xs:integer")]
    public async Task SchemaValidatedInput_GetsTheSchemaDeterminedLayoutAndTypedValues(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Boolean(expression)).IsTrue().Because(expression);
    }

    [Test]
    [Arguments("deep-equal(element-to-map(/doc/nn), map{'nn':" + Nil + "})")]
    [Arguments("deep-equal(element-to-map(/doc/nz), map{'nz':" + Nil + "})")]
    [Arguments("deep-equal(element-to-map(/doc/nl), map{'nl':" + Nil + "})")]
    [Arguments("deep-equal(element-to-map(/doc/nep), map{'nep':map{'@id':1,'#content':" + Nil + "}})")]
    [Arguments("deep-equal(element-to-map(/doc/nsp), map{'nsp':map{'@u':'x','#content':" + Nil + "}})")]
    [Arguments("deep-equal(element-to-map(/doc/nlst), map{'nlst':" + Nil + "})")]
    [Arguments("deep-equal(element-to-map(/doc/nlp), map{'nlp':map{'@k':'q','#content':" + Nil + "}})")]
    [Arguments("deep-equal(element-to-map(/doc/nrec), map{'nrec':map{'@k':'q','#content':" + Nil + "}})")]
    [Arguments("deep-equal(element-to-map(/doc/nseq), map{'nseq':[map{'@k':'q'},map{'#content':" + Nil + "}]})")]
    [Arguments("deep-equal(element-to-map(/doc/nmix), map{'nmix':[map{'@k':'q'},map{'#content':" + Nil + "}]})")]
    [Arguments(
        "deep-equal(element-to-map(/doc/nn, map{'plan':map{'nn':map{'layout':'xml'}}}), map{'nn':'<nn xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:nil=\"true\"/>'})"
    )]
    public async Task ANilledElement_IsMappedByItsLayout(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Boolean(expression)).IsTrue().Because(expression);
    }

    [Test]
    [Arguments(
        "deep-equal(element-to-map(/doc/n, map{'plan':map{'n':map{'layout':'simple','type':'string'}}}), map{'n':5})"
    )]
    [Arguments(
        "element-to-map(/doc/n, map{'plan':map{'n':map{'layout':'simple','type':'string'}}})?n instance of xs:int"
    )]
    [Arguments(
        "element-to-map(/doc/s, map{'plan':map{'s':map{'layout':'simple','type':'integer'}}})?s instance of xs:integer"
    )]
    [Arguments("deep-equal(element-to-map(/doc/em, map{'plan':map{'em':map{'layout':'simple'}}}), map{'em':''})")]
    [Arguments(
        "deep-equal(element-to-map(/doc/rec, map{'plan':map{'*':map{'layout':'mixed'}}}), map{'rec':map{'a':'x','c':3}})"
    )]
    [Arguments(
        "deep-equal(element-to-map(/doc/rec, map{'plan':map{'rec':map{'layout':'mixed'}}})?rec, [map{'a':'x'},map{'c':3}])"
    )]
    public async Task AnExplicitPlanEntry_TakesPrecedenceOverTheSchema(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Boolean(expression)).IsTrue().Because(expression);
    }

    [Test]
    [Arguments("deep-equal(element-to-map(/doc/ints), map{'ints':xs:untypedAtomic('1 2 3')})")]
    [Arguments("element-to-map(/doc/n)?n instance of xs:integer and deep-equal(element-to-map(/doc/nn), map{'nn':[]})")]
    public async Task WithoutTheTypedDocument_TheInputIsConvertedAsUntypedInput(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Boolean(expression, typed: false)).IsTrue().Because(expression);
    }

    private static bool BooleanTwo(string expression, bool inExpression)
    {
        var tree = XmlDocumentLoader.Load(InstanceTwo.AsSpan(), null, new Uri("file:///element-map-two.xml"));
        var annotated = ValidatorTwo.ValidateTree(tree, CancellationToken.None);
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
            .WithSchemaProvider(ValidatorTwo.ToXPathSchemaProvider())
            .Build();
        using var evaluation = new XPathEvaluationContext { TypedDocument = inExpression ? null : annotated };
        if (inExpression)
        {
            evaluation.Host.DocumentValidator = ValidatorTwo.ToXPathDocumentValidator();
            expression = expression.Replace(
                "$doc",
                $"parse-xml('{InstanceTwo}', map{{'xsd-validation':'strict'}})",
                StringComparison.Ordinal
            );
        }
        else
        {
            evaluation.SetContextItem(XdmItem.FromNode(new XPathNode(annotated.Document.Document)));
            expression = expression.Replace("$doc", ".", StringComparison.Ordinal);
        }

        var compiled = XPathExpression.TryCompile(expression, statics, XPathEngine.AllSlots);
        var value = (compiled.Success ? compiled.Expression! : throw new XPathException(compiled.Diagnostic)).Evaluate(
            evaluation
        );
        return value.Count == 1 && value[0].TryGetBoolean(out var flag) && flag;
    }

    [Test]
    [Arguments("deep-equal(element-to-map($doc/r/ints), map{'ints':[7]})")]
    [Arguments("deep-equal(element-to-map($doc/r/lst), map{'lst':[1]})")]
    [Arguments("deep-equal(element-to-map($doc/r/grp), map{'grp':map{'g1':'a','g2':'b'}})")]
    [Arguments(
        "deep-equal(element-to-map($doc/r/grp2), map{'grp2':[map{'g1':'a'},map{'g2':'b'},map{'g1':'c'},map{'g2':'d'}]})"
    )]
    [Arguments("deep-equal(element-to-map($doc/r/ch), map{'ch':[map{'p':'1'},map{'q':'2'},map{'p':'3'}]})")]
    [Arguments("deep-equal(element-to-map($doc/r/ext), map{'ext':map{'b':'x','e':'y'}})")]
    [Arguments("deep-equal(element-to-map($doc/r/ee), map{'ee':''})")]
    [Arguments("deep-equal(element-to-map($doc/r/pe), map{'pe':''})")]
    [Arguments("deep-equal(element-to-map($doc/r/be), map{'be':''})")]
    [Arguments("deep-equal(element-to-map($doc/r/ef), map{'ef':''})")]
    [Arguments("map:contains(element-to-map($doc/r/le), 'le')")]
    [Arguments("deep-equal(element-to-map($doc/r/lf), map{'lf':[1,2]})")]
    [Arguments("deep-equal(element-to-map($doc/r/pf), map{'pf':''})")]
    [Arguments("deep-equal(element-to-map($doc/r/at), map{'at':'t'})")]
    [Arguments("deep-equal(element-to-map($doc/r/zero), map{'zero':['a']})")]
    [Arguments("deep-equal(element-to-map($doc/r/wz), map{'wz':map{'k':'z'}})")]
    [Arguments("deep-equal(element-to-map($doc/r/x), map{'x':map{'@a':12,'c':1}})")]
    [Arguments("element-to-map($doc/r)?r?('@u') instance of xs:untypedAtomic")]
    [Arguments("element-to-map($doc/r)?r?x?('@a') instance of xs:integer")]
    public async Task TheContentModel_AndTheTypesOfAnXsdTree_GiveTheLayout(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BooleanTwo(expression, inExpression: false)).IsTrue().Because(expression);
    }

    [Test]
    [Arguments("deep-equal(element-to-map($doc/r/ints), map{'ints':[7]})")]
    [Arguments("deep-equal(element-to-map($doc/r/lst), map{'lst':[1]})")]
    [Arguments(
        "deep-equal(element-to-map($doc/r/grp2), map{'grp2':[map{'g1':'a'},map{'g2':'b'},map{'g1':'c'},map{'g2':'d'}]})"
    )]
    [Arguments("deep-equal(element-to-map($doc/r/zero), map{'zero':['a']})")]
    [Arguments("deep-equal(element-to-map($doc/r/x), map{'x':map{'@a':12,'c':1}})")]
    public async Task ADocumentValidatedInTheExpression_IsConvertedLikeATypedDocument(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(BooleanTwo(expression, inExpression: true)).IsTrue().Because(expression);
    }
}
