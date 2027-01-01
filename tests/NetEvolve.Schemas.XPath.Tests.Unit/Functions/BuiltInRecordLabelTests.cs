namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps.MapFixture;

/// <summary>
/// The built-in functions that return a built-in record label their map with it, and their function items report it (Functions and Operators
/// 4.0, qt4cg/qtspecs commit f0c99407, "Built-in labeled record types").
/// </summary>
public class BuiltInRecordLabelTests
{
    [Test]
    [Arguments("parse-uri('http://example.com/') instance of fn:uri-structure-record")]
    [Arguments(
        "type-of(parse-uri('http://example.com/')) eq 'Q{http://www.w3.org/2005/xpath-functions}uri-structure-record'"
    )]
    [Arguments("parse-csv('a,b,c') instance of fn:parsed-csv-structure-record")]
    [Arguments("random-number-generator(0.5) instance of fn:random-number-generator-record")]
    [Arguments("random-number-generator() instance of fn:random-number-generator-record")]
    [Arguments("random-number-generator(1)?next() instance of fn:random-number-generator-record")]
    [Arguments("random-number-generator(1)?next instance of function() as fn:random-number-generator-record")]
    [Arguments("fn:regex('a') instance of fn:compiled-regex-record")]
    [Arguments(
        "fn:build-dateTime(value := ?) instance of function(fn:dateTime-record) as (xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?"
    )]
    [Arguments(
        "fn:build-uri(parts := ?, options := ?) instance of function(fn:uri-structure-record, map(*)?) as xs:string"
    )]
    [Arguments(
        "fn:csv-doc(source := ?, options := ?) instance of function(xs:string?, map(*)?) as fn:parsed-csv-structure-record?"
    )]
    [Arguments(
        "fn:divide-decimals(value := ?, divisor := ?, precision := ?) instance of function(xs:decimal, xs:decimal, xs:integer?) as fn:division-record"
    )]
    [Arguments(
        "fn:error(code := ?, description := ?, value := ?) instance of function(xs:QName?, xs:string?, item()*) as xs:error"
    )]
    [Arguments(
        "fn:load-xquery-module(module-uri := ?, options := ?) instance of function(xs:string, map(*)?) as fn:load-xquery-module-record"
    )]
    [Arguments("fn:location(node := ?) instance of function(xnode()?) as fn:location-record?")]
    [Arguments(
        "fn:matching-segments(value := ?, pattern := ?, flags := ?) instance of function(xs:string?, xs:string, xs:string?) as fn:matching-segment-record*"
    )]
    [Arguments(
        "fn:parse-csv(value := ?, options := ?) instance of function(xs:string?, map(*)?) as fn:parsed-csv-structure-record?"
    )]
    [Arguments(
        "fn:parse-uri(value := ?, options := ?) instance of function(xs:string?, map(*)?) as fn:uri-structure-record?"
    )]
    [Arguments(
        "fn:parts-of-dateTime(value := ?) instance of function((xs:dateTime | xs:date | xs:time | xs:gYear | xs:gYearMonth | xs:gMonth | xs:gMonthDay | xs:gDay)?) as fn:dateTime-record?"
    )]
    [Arguments(
        "fn:random-number-generator(seed := ?) instance of function(xs:anyAtomicType?) as fn:random-number-generator-record"
    )]
    [Arguments(
        "fn:regex(pattern := ?, flags := ?) instance of function(xs:string, xs:string?) as fn:compiled-regex-record"
    )]
    public async Task Record_IsReported_InXPath40(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query, XPathVersion.V40)).IsEqualTo("boolean:True");
    }

    [Test]
    [Arguments(
        "element-to-map-plan(parse-xml('<a id=\"x\"><b>1</b></a>'))?a instance of fn:element-conversion-plan-record"
    )]
    [Arguments(
        "element-to-map-plan(parse-xml('<a id=\"x\"><b>1</b></a>'))?b instance of fn:element-conversion-plan-record"
    )]
    [Arguments(
        "element-to-map-plan(parse-xml('<a id=\"x\"/>'))?('@id') instance of fn:attribute-conversion-plan-record"
    )]
    [Arguments(
        "not(element-to-map-plan(parse-xml('<a id=\"x\"/>'))?a instance of fn:attribute-conversion-plan-record)"
    )]
    [Arguments(
        "deep-equal(element-to-map(parse-xml('<a><b/><b id=\"x\"/></a>')/*, map{'plan':element-to-map-plan(parse-xml('<a><b/><b id=\"x\"/></a>'))}), map{'a':[map{}, map{'@id':'x'}]})"
    )]
    [Arguments(
        "element-to-map-plan#1 instance of function((document-node() | element())*) as map(xs:string, (fn:element-conversion-plan-record | fn:attribute-conversion-plan-record))"
    )]
    public async Task ElementToMapPlan_LabelsItsValues_InXPath40(string query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query, XPathVersion.V40)).IsEqualTo("boolean:True");
    }

    [Test]
    [Arguments("fn:regex('a', 'i')?matches(())")]
    [Arguments("fn:regex('|', 'q')?tokenize(())")]
    [Arguments("fn:regex('a')?replace((), 'b')")]
    [Arguments("fn:regex('a')?analyze-string(())")]
    [Arguments("fn:regex('a')?matching-segments(('a', 'b'))")]
    public async Task RegexRecordFunction_WithoutExactlyOneString_IsATypeError(
        string query,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(query, XPathVersion.V40)).IsEqualTo("XPTY0004");
    }

    [Test]
    [Arguments("random-number-generator(1) instance of map(xs:string, item())", "boolean:True")]
    [Arguments("map:size(random-number-generator(1))", "integer:3")]
    [Arguments("empty(random-number-generator(1)?unknown)", "boolean:True")]
    [Arguments("random-number-generator(1)?next instance of function() as map(xs:string, item())", "boolean:True")]
    [Arguments("error#3 instance of function(xs:QName?, xs:string, item()*) as item()*", "boolean:True")]
    public async Task RandomNumberGeneratorAndError_AreUnchanged_InXPath31(
        string query,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(query)).IsEqualTo(expected);
    }
}
