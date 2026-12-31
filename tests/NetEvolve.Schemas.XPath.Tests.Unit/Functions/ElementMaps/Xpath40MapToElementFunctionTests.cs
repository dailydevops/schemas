namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.ElementMaps;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;

/// <summary><c>fn:map-to-element</c> (Functions and Operators 4.0).</summary>
public class Xpath40MapToElementFunctionTests
{
    private const string Nil = "xs:QName('fn:null')";

    [Test]
    [Arguments("empty(map-to-element(()))")]
    [Arguments("serialize(map-to-element(map{'a':'x'})) eq '<a>x</a>'")]
    [Arguments("serialize(map-to-element(map{'a':''})) eq '<a/>'")]
    [Arguments("serialize(map-to-element(map{'a':()})) eq '<a/>'")]
    [Arguments("serialize(map-to-element(map{'a':[]})) eq '<a/>'")]
    [Arguments("serialize(map-to-element(map{'a':map{}})) eq '<a/>'")]
    [Arguments("serialize(map-to-element(map{'a':12.16})) eq '<a>12.16</a>'")]
    [Arguments("serialize(map-to-element(map{'a':true()})) eq '<a>true</a>'")]
    [Arguments("serialize(map-to-element(map{'a':xs:date('2023-03-20')})) eq '<a>2023-03-20</a>'")]
    [Arguments("serialize(map-to-element(map{'a':'<'||char(38)})) eq '<a>&lt;&amp;</a>'")]
    [Arguments(
        "serialize(map-to-element(map{'price':map{'@currency':'USD','#content':12.16}})) eq '<price currency=\"USD\">12.16</price>'"
    )]
    [Arguments("serialize(map-to-element(map{'a':map{'@b':'1','b':'2'}})) eq '<a b=\"1\"><b>2</b></a>'")]
    [Arguments("serialize(map-to-element(map{'a':map{'b':map{'@x':'1'}}})) eq '<a><b x=\"1\"/></a>'")]
    [Arguments(
        "serialize(map-to-element(map{'n':map{'first':'Jane','middle':['Elizabeth','Mary'],'last':'Smith'}})) eq '<n><first>Jane</first><middle>Elizabeth</middle><middle>Mary</middle><last>Smith</last></n>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'b':[map{'c':'1'},map{'c':'2'}]}})) eq '<a><b><c>1</c></b><b><c>2</c></b></a>'"
    )]
    [Arguments("serialize(map-to-element(map{'a':map{'b':[[],[]]}})) eq '<a><b/><b/></a>'")]
    [Arguments("serialize(map-to-element(map{'a':map{'b':[]}})) eq '<a><b/></a>'")]
    [Arguments("serialize(map-to-element(map{'a':map{'b':['x',map{'c':'1'}]}})) eq '<a><b>x</b><b><c>1</c></b></a>'")]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'b':['x',map{'c':'1'}]}}, map{'plan':map{'b':map{'layout':'mixed'}}})) eq '<a><b>x<c>1</c></b></a>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'para':[map{'@id':'x'},'A ',map{'i':'fine'},' mess!']})) eq '<para id=\"x\">A <i>fine</i> mess!</para>'"
    )]
    [Arguments("serialize(map-to-element(map{'a':['x']})) eq '<a>x</a>'")]
    [Arguments(
        "serialize(map-to-element(map{'a':[map{'b':'1'},map{'c':'2'},map{'b':'3'}]})) eq '<a><b>1</b><c>2</c><b>3</b></a>'"
    )]
    [Arguments("serialize(map-to-element(map{'a':[map{'#comment':'c'},map{'b':'1'}]})) eq '<a><!--c--><b>1</b></a>'")]
    [Arguments("serialize(map-to-element(map{'a':[map{'#comment':''}]})) eq '<a><!----></a>'")]
    [Arguments(
        "serialize(map-to-element(map{'a':['x',map{'#processing-instruction':map{'#target':'p','#data':'d'}},map{'b':'y'}]})) eq '<a>x<?p d?><b>y</b></a>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':[map{'#processing-instruction':map{'#target':'p','#data':''}}]})) eq '<a><?p?></a>'"
    )]
    [Arguments("serialize(map-to-element(map{'a':[(),map{'b':'1'}]})) eq '<a><b>1</b></a>'")]
    [Arguments("serialize(map-to-element(map{'a':[xs:untypedAtomic('x'),map{'b':'1'}]})) eq '<a>x<b>1</b></a>'")]
    [Arguments("serialize(map-to-element(map{'a':'x'}, ())) eq '<a>x</a>'")]
    [Arguments("serialize(map-to-element(map{'a':' '})) eq '<a> </a>'")]
    [Arguments("serialize(map-to-element(map{'a':map{'@x':()}})) eq '<a x=\"\"/>'")]
    [Arguments("serialize(map-to-element(map{'root':parse-json('null')})) eq '<root/>'")]
    [Arguments(
        "serialize(map-to-element(map{'root':parse-json('{\"a\":1,\"b\":[1,2]}')})) eq '<root><a>1</a><b>1</b><b>2</b></root>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'root':parse-json('[1,2]')}, map{'plan':map{'root':map{'layout':'list','child':'item'}}})) eq '<root><item>1</item><item>2</item></root>'"
    )]
    public async Task TheFunction_BuildsTheElementOfTheDraft(string expression) =>
        await Assert.That(Run(expression)).IsEqualTo(Run("true()"));

    [Test]
    [Arguments("map-to-element(map{'a':'x'}) instance of element()")]
    [Arguments("map-to-element(()) instance of element()?")]
    [Arguments("not(map-to-element(map{'a':'x'}) is map-to-element(map{'a':'x'}))")]
    [Arguments("empty(map-to-element(map{'a':'x'})/..)")]
    [Arguments("map-to-element(map{'a':map{'b':'1','c':'2'}})/c/string() eq '2'")]
    [Arguments("count(map-to-element(map{'a':map{'b':array:build(1 to 1000)}})/b) eq 1000")]
    [Arguments("count(map-to-element(fold-left(1 to 100, map{'a':'x'}, fn($m, $i) { map{'a':$m} }))//*) eq 100")]
    [Arguments("map-to-element#1(map{'a':'x'})/string() eq 'x'")]
    [Arguments("map-to-element#2(map{'a':'x'}, map{})/string() eq 'x'")]
    [Arguments("map-to-element(?, map{})(map{'a':'x'})/string() eq 'x'")]
    [Arguments("map-to-element(options := map{}, map := map{'a':'x'})/string() eq 'x'")]
    [Arguments("function-lookup(xs:QName('fn:map-to-element'), 1)(map{'a':'x'})/string() eq 'x'")]
    [Arguments("string-to-codepoints(name(map-to-element(map{codepoints-to-string(119070):'x'}))) eq 119070")]
    public async Task TheFunction_ReturnsAnElementNode(string expression) =>
        await Assert.That(Run(expression)).IsEqualTo(Run("true()"));

    [Test]
    [Arguments("name(map-to-element(map{'Q{}a':'x'})) eq 'a'")]
    [Arguments("namespace-uri(map-to-element(map{'Q{urn:a}a':'x'})) eq 'urn:a'")]
    [Arguments("namespace-uri(map-to-element(map{'Q{urn:a}a':map{'b':'x'}})/*) eq 'urn:a'")]
    [Arguments("namespace-uri(map-to-element(map{'Q{urn:a}a':map{'b':'x'}}, map{'name-format':'eqname'})/*) eq ''")]
    [Arguments("namespace-uri(map-to-element(map{'Q{urn:a}a':'x'}, map{'name-format':'local'})) eq 'urn:a'")]
    [Arguments("namespace-uri(map-to-element(map{'a':map{'@Q{urn:u}x':'1'}})/@*) eq 'urn:u'")]
    [Arguments(
        "namespace-uri(map-to-element(map{'a':map{'@xml:id':'v'}})/@*) eq 'http://www.w3.org/XML/1998/namespace'"
    )]
    [Arguments("name(map-to-element(map{'p:x':'v'})) eq 'p:x'")]
    [Arguments("namespace-uri(map-to-element(map{'p:x':'v'}, map{'name-format':'lexical'})) eq 'urn:p'")]
    [Arguments("name(map-to-element(map{'first name':'Jane'}, map{'escape-names':true()})) eq 'first_x0020_name'")]
    [Arguments("name(map-to-element(map{'a:b':'x'}, map{'escape-names':true()})) eq 'a_x003A_b'")]
    [Arguments("name(map-to-element(map{'':'x'}, map{'escape-names':true()})) eq '_x_'")]
    [Arguments("name(map-to-element(map{'_x_':'x'}, map{'escape-names':true()})) eq '_x005F_x_'")]
    [Arguments(
        "name(map-to-element(map{'a'||codepoints-to-string(983040):'x'}, map{'escape-names':true()})) eq 'a_x0F0000_'"
    )]
    [Arguments(
        "name(map-to-element(map{'p:a b':'x'}, map{'name-format':'lexical','escape-names':true()})) eq 'p:a_x0020_b'"
    )]
    [Arguments(
        "name(map-to-element(map{'p:a:b':'x'}, map{'name-format':'lexical','escape-names':true()})) eq 'p:a_x003A_b'"
    )]
    [Arguments("name(map-to-element(map{'xml:a b':'x'}, map{'escape-names':true()})) eq 'xml:a_x0020_b'")]
    [Arguments("local-name(map-to-element(map{'Q{urn:u}a b':'x'}, map{'escape-names':true()})) eq 'a_x0020_b'")]
    [Arguments("local-name(map-to-element(map{'Q{urn:u}':'x'}, map{'escape-names':true()})) eq '_x_'")]
    [Arguments("name(map-to-element(map{'a':map{'@p:x':'1'}}, map{'escape-names':true()})/@*) eq 'p_x003A_x'")]
    [Arguments("name(map-to-element(map{'a':map{'@':'1'}}, map{'escape-names':true()})/@*) eq '_x_'")]
    public async Task TheKeys_AreDecodedIntoNames(string expression) =>
        await Assert.That(Run(expression)).IsEqualTo(Run("true()"));

    [Test]
    [Arguments(
        "serialize(map-to-element(map{'a':map{':x':'1','#content':'t'}}, map{'attribute-marker':':'})) eq '<a x=\"1\">t</a>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'attr:x':'1'}}, map{'attribute-marker':'attr:'})) eq '<a x=\"1\"/>'"
    )]
    [Arguments("serialize(map-to-element(map{'a':map{'x':'1'}}, map{'attribute-marker':''})) eq '<a x=\"1\"/>'")]
    [Arguments("serialize(map-to-element(map{'a':map{'@x':'1'}}, map{'attribute-marker':'attr:'})) eq '<a x=\"1\"/>'")]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'@x':'1','y':'2'}}, map{'attribute-marker':':'})) eq '<a x=\"1\"><y>2</y></a>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'@v':'t',':x':'1'}}, map{'attribute-marker':':','content-key':'@v'})) eq '<a x=\"1\">t</a>'"
    )]
    [Arguments("serialize(map-to-element(map{'a':[map{'@x':'1'}]}, map{'attribute-marker':':'})) eq '<a x=\"1\"/>'")]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'@x':'1','value':'t'}}, map{'content-key':'value'})) eq '<a x=\"1\">t</a>'"
    )]
    [Arguments("serialize(map-to-element(map{'a':map{'@v':'t'}}, map{'content-key':'@v'})) eq '<a>t</a>'")]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'v':'x'}}, map{'attribute-marker':'v','content-key':'v'})) eq '<a>x</a>'"
    )]
    [Arguments("serialize(map-to-element(map{'a':map{'@x':'1','##content':'t'}})) eq '<a x=\"1\">t</a>'")]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'v':'1','#v':'t'}}, map{'attribute-marker':'','content-key':'v'})) eq '<a v=\"1\">t</a>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'v w':'1'}}, map{'escape-names':true(),'content-key':'v w'})) eq '<a>1</a>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'-x':'1'}}, map{'escape-names':true(),'attribute-marker':'-'})) eq '<a x=\"1\"/>'"
    )]
    public async Task TheKeys_GetTheirRoleFromTheOptions(string expression) =>
        await Assert.That(Run(expression)).IsEqualTo(Run("true()"));

    [Test]
    [Arguments(
        "serialize(map-to-element(map{'years':['2023','2024']}, map{'plan':map{'years':map{'layout':'list','child':'year'}}})) eq '<years><year>2023</year><year>2024</year></years>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':[map{'x':'1'},map{'x':'2'}]}, map{'plan':map{'a':map{'layout':'list','child':'b'}}})) eq '<a><b><x>1</x></b><b><x>2</x></b></a>'"
    )]
    [Arguments(
        "namespace-uri(map-to-element(map{'a':['x','y']}, map{'plan':map{'a':map{'layout':'list','child':'Q{urn:u}b'}}})/*[1]) eq 'urn:u'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':'x'}, map{'plan':map{'a':map{'layout':'list','child':'b'},'*':map{'layout':'simple'}}})) eq '<a>x</a>'"
    )]
    [Arguments("serialize(map-to-element(map{'a':''}, map{'plan':map{'a':map{'layout':'empty'}}})) eq '<a/>'")]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'@x':'1'}}, map{'plan':map{'a':map{'layout':'empty-plus'}}})) eq '<a x=\"1\"/>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'@x':'1','#content':'t'}}, map{'plan':map{'a':map{'layout':'simple-plus'}}})) eq '<a x=\"1\">t</a>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'@x':'1','b':['1','2']}}, map{'plan':map{'a':map{'layout':'list-plus','child':'b'}}})) eq '<a x=\"1\"><b>1</b><b>2</b></a>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'b':[]}}, map{'plan':map{'a':map{'layout':'list-plus','child':'b'}}})) eq '<a/>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'@x':'1'}}, map{'plan':map{'a':map{'layout':'list-plus','child':'b'}}})) eq '<a x=\"1\"/>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':[map{'b':'1'},map{'c':'2'}]}, map{'plan':map{'a':map{'layout':'sequence'}}})) eq '<a><b>1</b><c>2</c></a>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':'<b x=\"1\">t</b>'}, map{'plan':map{'a':map{'layout':'xml'}}})) eq '<b x=\"1\">t</b>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':'<b><c/></b>'}, map{'plan':map{'a':map{'layout':'xml'}}})) eq '<b><c/></b>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':'<b x=\"1\"/>'}, map{'plan':map{'*':map{'layout':'xml'}}})) eq '<b x=\"1\"/>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':'<b/>'}, map{'plan':map{'a':map{'layout':'simple'},'*':map{'layout':'xml'}}})) eq '<a>&lt;b/&gt;</a>'"
    )]
    [Arguments("serialize(map-to-element(map{'a':'x'}, map{'plan':map{'a':map{'layout':'deep-skip'}}})) eq '<a>x</a>'")]
    [Arguments("serialize(map-to-element(map{'a':'x'}, map{'plan':map{'a':map{'layout':'error'}}})) eq '<a>x</a>'")]
    [Arguments(
        "serialize(map-to-element(map{'a':'x'}, map{'plan':map{'a':map{'layout':'simple','type':'integer'}}})) eq '<a>x</a>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a':map{'@x':'1'}}, map{'plan':map{'@x':map{'type':'skip'}}})) eq '<a x=\"1\"/>'"
    )]
    [Arguments(
        "serialize(map-to-element(map{'a b':['x','y']}, map{'escape-names':true(),'plan':map{'a_x0020_b':map{'layout':'list','child':'c_x0020_d'}}})) eq '<a_x0020_b><c_x0020_d>x</c_x0020_d><c_x0020_d>y</c_x0020_d></a_x0020_b>'"
    )]
    public async Task ThePlan_SelectsTheLayout(string expression) =>
        await Assert.That(Run(expression)).IsEqualTo(Run("true()"));

    [Test]
    [Arguments(
        "deep-equal(map-to-element(map{'a':"
            + Nil
            + "}), parse-xml('<a xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:nil=\"true\"/>')/*)"
    )]
    [Arguments(
        "deep-equal(map-to-element(map{'a':map{'@x':'1','#content':"
            + Nil
            + "}}), parse-xml('<a xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" x=\"1\" xsi:nil=\"true\"/>')/*)"
    )]
    [Arguments(
        "deep-equal(map-to-element(map{'a':map{'b':"
            + Nil
            + "}}), parse-xml('<a xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"><b xsi:nil=\"true\"/></a>')/*)"
    )]
    [Arguments(
        "deep-equal(map-to-element(map{'a':[map{'b':"
            + Nil
            + "}]}), parse-xml('<a xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"><b xsi:nil=\"true\"/></a>')/*)"
    )]
    [Arguments(
        "deep-equal(map-to-element(map{'a':[map{'#content':"
            + Nil
            + "}]}), parse-xml('<a xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:nil=\"true\"/>')/*)"
    )]
    [Arguments(
        "deep-equal(map-to-element(map{'a':"
            + Nil
            + "}, map{'plan':map{'a':map{'layout':'xml'}}}), parse-xml('<a xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:nil=\"true\"/>')/*)"
    )]
    [Arguments(
        "deep-equal(map-to-element(map{'a':'<p:b xmlns:p=\"urn:u\">t</p:b>'}, map{'plan':map{'a':map{'layout':'xml'}}}), parse-xml('<q:b xmlns:q=\"urn:u\">t</q:b>')/*)"
    )]
    [Arguments(
        "deep-equal(map-to-element(map{'a':map{'@Q{urn:u}x':'1'}}), parse-xml('<a xmlns:p=\"urn:u\" p:x=\"1\"/>')/*)"
    )]
    [Arguments(
        "deep-equal(map-to-element(map{'Q{urn:u}a':map{'@x':'1','b':'2'}}), parse-xml('<a xmlns=\"urn:u\" x=\"1\"><b>2</b></a>')/*)"
    )]
    public async Task TheNilledMarker_AndTheNamespaces_RoundTrip(string expression) =>
        await Assert.That(Run(expression)).IsEqualTo(Run("true()"));

    [Test]
    [Arguments("let $e := parse-xml('<a/>')/* return deep-equal($e, map-to-element(element-to-map($e)))")]
    [Arguments(
        "let $e := parse-xml('<a x=\"1\" y=\"2\">t</a>')/* return deep-equal($e, map-to-element(element-to-map($e)))"
    )]
    [Arguments(
        "let $e := parse-xml('<a><b>1</b><c>2</c></a>')/* return deep-equal($e, map-to-element(element-to-map($e)))"
    )]
    [Arguments(
        "let $e := parse-xml('<a><b>1</b><c>2</c><b>3</b></a>')/* return deep-equal($e, map-to-element(element-to-map($e)))"
    )]
    [Arguments(
        "let $e := parse-xml('<a x=\"1\"><b>2</b><b>3</b></a>')/* return deep-equal($e, map-to-element(element-to-map($e)))"
    )]
    [Arguments(
        "let $e := parse-xml('<p id=\"x\">a<i>b</i>c</p>')/* return deep-equal($e, map-to-element(element-to-map($e)))"
    )]
    [Arguments(
        "let $e := parse-xml('<x xmlns=\"http://e\"><y>1</y></x>')/* return deep-equal($e, map-to-element(element-to-map($e)))"
    )]
    [Arguments(
        "let $e := parse-xml('<p:x xmlns:p=\"http://p\"><y>1</y></p:x>')/* return deep-equal($e, map-to-element(element-to-map($e)))"
    )]
    [Arguments(
        "let $e := parse-xml('<a xmlns:p=\"http://p\" p:x=\"1\"/>')/* return deep-equal($e, map-to-element(element-to-map($e)))"
    )]
    [Arguments(
        "let $e := parse-xml('<a xml:lang=\"en\"/>')/* return deep-equal($e, map-to-element(element-to-map($e)))"
    )]
    [Arguments("let $e := parse-xml('<a>10</a>')/* return deep-equal($e, map-to-element(element-to-map($e)))")]
    [Arguments(
        "let $e := parse-xml('<a x=\"1\">t</a>')/* let $o := map{'name-format':'eqname'} return deep-equal($e, map-to-element(element-to-map($e, $o), $o))"
    )]
    [Arguments(
        "let $e := parse-xml('<a x=\"1\">t</a>')/* let $o := map{'attribute-marker':':'} return deep-equal($e, map-to-element(element-to-map($e, $o), $o))"
    )]
    [Arguments(
        "let $e := parse-xml('<a v=\"1\">t</a>')/* let $o := map{'attribute-marker':'','content-key':'v'} return deep-equal($e, map-to-element(element-to-map($e, $o), $o))"
    )]
    [Arguments(
        "let $e := parse-xml('<a><b><c>1</c><c>2</c></b></a>')/* let $o := map{'plan':element-to-map-plan($e)} return deep-equal($e, map-to-element(element-to-map($e, $o), $o))"
    )]
    [Arguments(
        "let $e := parse-xml('<a x=\"1\"><b>1</b><b>2</b></a>')/* let $o := map{'plan':element-to-map-plan($e)} return deep-equal($e, map-to-element(element-to-map($e, $o), $o))"
    )]
    [Arguments(
        "let $e := parse-xml('<a><b x=\"1\">t</b></a>')/* let $o := map{'plan':map{'a':map{'layout':'xml'}}} return deep-equal($e, map-to-element(element-to-map($e, $o), $o))"
    )]
    [Arguments(
        "serialize(map-to-element(element-to-map(parse-xml('<a>x<!--c--><b/>y</a>')))) eq '<a>x<!--c--><b/>y</a>'"
    )]
    public async Task TheFunction_InvertsElementToMap(string expression) =>
        await Assert.That(Run(expression)).IsEqualTo(Run("true()"));

    [Test]
    [Arguments("map-to-element(map{'a':[1,2]})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':['x','y']})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':['x',map{'b':'y'},'z','w']})", "FOJS0009")]
    [Arguments("map-to-element(map{'':'x'})", "FOJS0009")]
    [Arguments("map-to-element(map{'a b':'x'})", "FOJS0009")]
    [Arguments("map-to-element(map{'Q{urn:u}':'x'})", "FOJS0009")]
    [Arguments("map-to-element(map{'y:a':'x'})", "FOJS0009")]
    [Arguments("map-to-element(map{'y:a':'x'}, map{'name-format':'lexical'})", "FOJS0009")]
    [Arguments("map-to-element(map{'xmlns:a':'x'})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'@xmlns':'urn:u'}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'@y:x':'1'}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'#content':'x'}}, map{'content-key':'v'})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'@x':" + Nil + "}})", "FOJS0009")]
    [Arguments("map-to-element(map{})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':1,'b':2})", "FOJS0009")]
    [Arguments("map-to-element(map{1:'x'})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':('x','y')})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'@id':(1,2)}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'b':(1,2)}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':[('x','y')]})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'#content':[1,2]}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'#content':'x','b':'y'}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':true#0})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':[map{}]})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':[map{'b':1,'c':2}]})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':[map{'@x':'1'},map{'@x':'2'}]})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'#comment':'c'}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':[map{'#comment':'a--b'}]})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':[map{'#comment':'ab-'}]})", "FOJS0009")]
    [Arguments(
        "map-to-element(map{'a':[map{'#processing-instruction':map{'#target':'a b','#data':'d'}}]})",
        "FOJS0009"
    )]
    [Arguments(
        "map-to-element(map{'a':[map{'#processing-instruction':map{'#target':'xml','#data':'d'}}]})",
        "FOJS0009"
    )]
    [Arguments(
        "map-to-element(map{'a':[map{'#processing-instruction':map{'#target':'p','#data':'a?>b'}}]})",
        "FOJS0009"
    )]
    [Arguments("map-to-element(map{'a':map{'#processing-instruction':map{'#target':'p','#data':'d'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':'<b/><c/>'}, map{'plan':map{'a':map{'layout':'xml'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':'hi<b/>'}, map{'plan':map{'a':map{'layout':'xml'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':'<b>'}, map{'plan':map{'a':map{'layout':'xml'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':'<!--c-->'}, map{'plan':map{'a':map{'layout':'xml'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':'<b/><!--c-->'}, map{'plan':map{'a':map{'layout':'xml'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':'<?p?><b/>'}, map{'plan':map{'a':map{'layout':'xml'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':1}, map{'plan':map{'a':map{'layout':'xml'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':'x'}, map{'plan':map{'a':map{'layout':'empty'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'b':'1'}}, map{'plan':map{'a':map{'layout':'empty-plus'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'@x':'1'}}, map{'plan':map{'a':map{'layout':'simple-plus'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'#content':'t'}}, map{'plan':map{'a':map{'layout':'record'}}})", "FOJS0009")]
    [Arguments(
        "map-to-element(map{'a':map{'c':['1']}}, map{'plan':map{'a':map{'layout':'list-plus','child':'b'}}})",
        "FOJS0009"
    )]
    [Arguments(
        "map-to-element(map{'a':map{'b':'1'}}, map{'plan':map{'a':map{'layout':'list-plus','child':'b'}}})",
        "FOJS0009"
    )]
    [Arguments("map-to-element(map{'a':['x']}, map{'plan':map{'a':map{'layout':'sequence'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':'x'}, map{'plan':map{'a':map{'layout':'list','child':'b'}}})", "FOJS0009")]
    [Arguments(
        "map-to-element(map{'a':['x']}, map{'plan':map{'a':map{'layout':'list','child':'b'},'b':map{'layout':'empty'}}})",
        "FOJS0009"
    )]
    [Arguments("map-to-element(map{'a':['1','2']}, map{'plan':map{'*':map{'layout':'list','child':'b'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'b':'x'}}, map{'plan':map{'*':map{'layout':'simple'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':['x',map{'@y':'1'}]})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':[map{'#content':" + Nil + "},map{'@y':'1'}]})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':[map{'b':'1'},map{'#content':" + Nil + "}]})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':[map{'#content':'x'}]})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':[map{'##content':" + Nil + "}]})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':['x',()]})", "FOJS0009")]
    [Arguments("map-to-element(map{'Q{http://www.w3.org/2000/xmlns/}a':'x'})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'@x':'1','@Q{}x':'2'}})", "FOJS0009")]
    [Arguments(
        "map-to-element(map{'a':map{'@Q{http://www.w3.org/2001/XMLSchema-instance}nil':'true','#content':"
            + Nil
            + "}})",
        "FOJS0009"
    )]
    [Arguments("map-to-element(map{'a':map{'@':'1'}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'#content':'x'}}, map{'content-key':'#comment'})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':'x'}, map{'unknown':1})", "XPTY0004")]
    [Arguments("map-to-element(map{'a':'x'}, map{'name-format':'x'})", "XPTY0004")]
    [Arguments("map-to-element(map{'a':'x'}, map{'name-format':1})", "XPTY0004")]
    [Arguments("map-to-element(map{'a':'x'}, map{'attribute-marker':1})", "XPTY0004")]
    [Arguments("map-to-element(map{'a':'x'}, map{'plan':map{'a':map{'layout':'x'}}})", "XPTY0004")]
    [Arguments("map-to-element(map{'a':'x'}, map{'plan':map{'a':map{'layout':'simple','type':'x'}}})", "XPTY0004")]
    [Arguments("map-to-element(map{'a':'x'}, map{'plan':map{'a':map{'layout':'simple','x':1}}})", "XPTY0004")]
    [Arguments(
        "map-to-element(map{'a':['1','2']}, map{'plan':map{'a':map{'layout':'list','child':'x y'}}})",
        "XPTY0004"
    )]
    [Arguments("map-to-element(map{'a':['1','2']}, map{'plan':map{'a':map{'layout':'list'}}})", "XPTY0004")]
    [Arguments("map-to-element(map{'a':'x'}, map{'plan':'x'})", "XPTY0004")]
    [Arguments("map-to-element('x')", "XPTY0004")]
    [Arguments("map-to-element(map{'a':'x'}, 'x')", "XPTY0004")]
    [Arguments("map-to-element(map{'Q{urn:a':'x'})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':map{'x#content':'1'}})", "FOJS0009")]
    [Arguments("map-to-element(map{'Q{{}a':'x'})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':['x','y']}, map{'plan':map{'a':map{'layout':'sequence'}}})", "FOJS0009")]
    [Arguments(
        "map-to-element(map{'a':[map{'b':'1','c':'2'}]}, map{'plan':map{'a':map{'layout':'mixed'}}})",
        "FOJS0009"
    )]
    [Arguments("map-to-element(map{'a':[map{'#processing-instruction':'x'}]})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':'not well formed'}, map{'plan':map{'a':map{'layout':'xml'}}})", "FOJS0009")]
    [Arguments("map-to-element(map{'a':'<!--c-->'}, map{'plan':map{'a':map{'layout':'xml'}}})", "FOJS0009")]
    [Arguments(
        "map-to-element(map{'a':map{'b':'x'}}, map{'plan':map{'a':map{'layout':'list-plus','child':'b'}}})",
        "FOJS0009"
    )]
    [Arguments(
        "map-to-element(map{'a':map{'b b':['x']}}, map{'plan':map{'a':map{'layout':'list-plus','child':'b'}}})",
        "FOJS0009"
    )]
    public async Task AnInvalidArgument_RaisesTheErrorOfTheDraft(string expression, string code) =>
        await Assert.That(Code(expression)).IsEqualTo(code);

    [Test]
    [Arguments("serialize(map-to-element(map{'a':'x'}, map{'plan':map{'*':map{'layout':'deep-skip'}}})) eq '<a>x</a>'")]
    [Arguments(
        "serialize(map-to-element(map{'a':["
            + Nil
            + "]}, map{'plan':map{'a':map{'layout':'list','child':'b'}}})) instance of xs:string"
    )]
    [Arguments("string-to-codepoints(map-to-element(map{'a':'x' || codepoints-to-string((119070, 120))})) = 119070")]
    public async Task TheLessCommonForms_AreAccepted(string expression) =>
        await Assert.That(Run(expression)).IsEqualTo(Run("true()"));

    [Test]
    public async Task TheFunction_HonoursTheResourceLimits(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        const string Expression = "map-to-element(map{'a':map{'b':array:build(1 to 100)}})";
        var compiled = Compile(Expression, XPathVersion.V40, out _)!;

        using var small = new XPathEvaluationContext { Limits = XPathLimits.Default.WithMaxSequenceSize(10) };
        using var poor = new XPathEvaluationContext { WorkBudget = new XPathWorkBudget(150) };

        await Assert.That(() => compiled.Evaluate(small)).Throws<XPathException>();
        await Assert.That(() => compiled.Evaluate(poor)).Throws<XPathException>();
    }

    [Test]
    public async Task TheFunction_IsUnknownBeforeXPath40(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Assert.That(Code("map-to-element(())", XPathVersion.V31)).IsEqualTo("XPST0017");
        await Assert.That(Code("map-to-element(())", XPathVersion.V40)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task TheXmlLayout_DoesNotReadExternalResources(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        await File.WriteAllTextAsync(file, "external-marker-content", cancellationToken);
        try
        {
            var uri = new Uri(file).AbsoluteUri;
            var plan = "map{'plan':map{'a':map{'layout':'xml'}}}";

            // An external entity and an external subset are refused, whatever the host allows.
            await Assert
                .That(
                    Code($"map-to-element(map{{'a':'<!DOCTYPE b [<!ENTITY e SYSTEM \"{uri}\">]><b>&e;</b>'}}, {plan})")
                )
                .IsEqualTo("FOJS0009");
            await Assert
                .That(Code($"map-to-element(map{{'a':'<!DOCTYPE b SYSTEM \"{uri}\"><b/>'}}, {plan})"))
                .IsEqualTo("FOJS0009");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Test]
    public async Task TheXmlLayout_ExpandsAnInternalEntity() =>
        await Assert
            .That(
                Run(
                    "map-to-element(map{'a':'<!DOCTYPE b [<!ENTITY e \"text\">]><b>&e;</b>'}, map{'plan':map{'a':map{'layout':'xml'}}})/string()"
                )
            )
            .IsEqualTo(Run("'text'"));

    [Test]
    public async Task AFailingMatch_IsNotTriedOnceMorePerCandidateAndLevel(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Both entries are lists of the other one's name, so every level has two candidates that both recurse and both fail.
        var expression =
            "map-to-element(map{'a':fold-left(1 to 60, ['x'], fn($m, $i) { [$m] })}, "
            + "map{'plan':map{"
            + "'a':map{'layout':'list','child':'b'},'b':map{'layout':'list','child':'a'},"
            + "'*':map{'layout':'list','child':'a'}}})";

        await Assert.That(Code(expression)).IsEqualTo("FOJS0009");
    }

    private static string Run(string expression)
    {
        var compiled = Compile(expression, XPathVersion.V40, out var diagnostic)
            ?? throw new InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(compiled.Evaluate(context));
    }

    private static string Code(string expression, XPathVersion version = XPathVersion.V40)
    {
        var compiled = Compile(expression, version, out var diagnostic);
        if (compiled is null)
        {
            return diagnostic.QName.LocalName;
        }

        using var context = new XPathEvaluationContext();
        try
        {
            _ = compiled.Evaluate(context);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    private static CompiledExpression? Compile(string expression, XPathVersion version, out XPathDiagnostic diagnostic)
    {
        if (!XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out diagnostic))
        {
            throw new InvalidOperationException($"The test expression does not parse: {diagnostic.Code}");
        }

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
            .WithNamespace("array", "http://www.w3.org/2005/xpath-functions/array")
            .WithNamespace("p", "urn:p")
            .Build();
        _ = ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out diagnostic
        );
        return compiled;
    }
}
