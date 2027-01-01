namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>
/// The callback parameter of each XPath 4.0 higher-order overload declares the callback signature of the pinned draft (qt4cg/qtspecs commit
/// f0c99407), so a function test on the callback sees it: a function item that has the draft signature matches, and one with another
/// number of parameters does not. The XPath 3.1 overloads keep the declarations they had.
/// </summary>
public class Xpath4CallbackSignatureTests
{
    // Reference, the parameter types before the callback, the callback type of the draft, the parameter types after it, and a callback type that must not match.
    [Test]
    [Arguments("for-each#2", "item()*", "function(item(), xs:integer) as item()*", "", "function(item()) as item()*")]
    [Arguments(
        "filter#2",
        "item()*",
        "function(item(), xs:integer) as xs:boolean?",
        "",
        "function(item()) as xs:boolean"
    )]
    [Arguments(
        "fold-left#3",
        "item()*, item()*",
        "function(item()*, item(), xs:integer) as item()*",
        "",
        "function(item()*, item()) as item()*"
    )]
    [Arguments(
        "fold-right#3",
        "item()*, item()*",
        "function(item(), item()*, xs:integer) as item()*",
        "",
        "function(item(), item()*) as item()*"
    )]
    [Arguments(
        "for-each-pair#3",
        "item()*, item()*",
        "function(item(), item(), xs:integer) as item()*",
        "",
        "function(item(), item()) as item()*"
    )]
    [Arguments(
        "sort#3",
        "item()*, xs:string?",
        "(function(item()) as xs:anyAtomicType*)?",
        "",
        "function(item(), item()) as xs:anyAtomicType*"
    )]
    [Arguments(
        "while-do#3",
        "item()*",
        "function(item()*, xs:integer) as xs:boolean?",
        ", function(item()*, xs:integer) as item()*",
        "function(item()*) as xs:boolean"
    )]
    [Arguments(
        "while-do#3",
        "item()*, function(item()*, xs:integer) as xs:boolean?",
        "function(item()*, xs:integer) as item()*",
        "",
        "function(item()*) as item()*"
    )]
    [Arguments(
        "do-until#3",
        "item()*",
        "function(item()*, xs:integer) as item()*",
        ", function(item()*, xs:integer) as xs:boolean?",
        "function(item()*) as item()*"
    )]
    [Arguments(
        "do-until#3",
        "item()*, function(item()*, xs:integer) as item()*",
        "function(item()*, xs:integer) as xs:boolean?",
        "",
        "function(item()*) as xs:boolean"
    )]
    [Arguments(
        "every#2",
        "item()*",
        "(function(item(), xs:integer) as xs:boolean?)?",
        "",
        "function(item()) as xs:boolean"
    )]
    [Arguments(
        "some#2",
        "item()*",
        "(function(item(), xs:integer) as xs:boolean?)?",
        "",
        "function(item()) as xs:boolean"
    )]
    [Arguments(
        "index-where#2",
        "item()*",
        "function(item(), xs:integer) as xs:boolean?",
        "",
        "function(item()) as xs:boolean"
    )]
    [Arguments(
        "take-while#2",
        "item()*",
        "function(item(), xs:integer) as xs:boolean?",
        "",
        "function(item()) as xs:boolean"
    )]
    [Arguments(
        "drop-while#2",
        "item()*",
        "function(item(), xs:integer) as xs:boolean?",
        "",
        "function(item()) as xs:boolean"
    )]
    [Arguments(
        "partition#2",
        "item()*",
        "function(item()*, item(), xs:integer) as xs:boolean?",
        "",
        "function(item()*, item()) as xs:boolean"
    )]
    [Arguments(
        "scan#3",
        "item()*, item()*",
        "function(item()*, item()) as item()*",
        "",
        "function(item()*) as item()*"
    )]
    [Arguments(
        "highest#3",
        "item()*, xs:string?",
        "(function(item()) as xs:anyAtomicType*)?",
        "",
        "function(item(), item()) as xs:anyAtomicType*"
    )]
    [Arguments(
        "lowest#3",
        "item()*, xs:string?",
        "(function(item()) as xs:anyAtomicType*)?",
        "",
        "function(item(), item()) as xs:anyAtomicType*"
    )]
    [Arguments(
        "sort-with#2",
        "item()*",
        "(function(item(), item()) as xs:integer)*",
        "",
        "function(item()) as xs:integer"
    )]
    [Arguments(
        "transitive-closure#2",
        "node()?",
        "function(node()) as node()*",
        "",
        "function(node(), node()) as node()*"
    )]
    [Arguments(
        "array:for-each#2",
        "array(*)",
        "function(item()*, xs:integer) as item()*",
        "",
        "function(item()*) as item()*"
    )]
    [Arguments(
        "array:filter#2",
        "array(*)",
        "function(item()*, xs:integer) as xs:boolean?",
        "",
        "function(item()*) as xs:boolean"
    )]
    [Arguments(
        "array:fold-left#3",
        "array(*), item()*",
        "function(item()*, item()*, xs:integer) as item()*",
        "",
        "function(item()*, item()*) as item()*"
    )]
    [Arguments(
        "array:fold-right#3",
        "array(*), item()*",
        "function(item()*, item()*, xs:integer) as item()*",
        "",
        "function(item()*, item()*) as item()*"
    )]
    [Arguments(
        "array:for-each-pair#3",
        "array(*), array(*)",
        "function(item()*, item()*, xs:integer) as item()*",
        "",
        "function(item()*, item()*) as item()*"
    )]
    [Arguments(
        "array:sort#3",
        "array(*), xs:string?",
        "(function(item()*) as xs:anyAtomicType*)?",
        "",
        "function(item()*, item()*) as xs:anyAtomicType*"
    )]
    [Arguments(
        "map:for-each#2",
        "map(*)",
        "function(xs:anyAtomicType, item()*, xs:integer) as item()*",
        "",
        "function(xs:anyAtomicType, item()*) as item()*"
    )]
    public async Task CallbackParameter_DeclaresTheDraftSignature_InXPath40(
        string reference,
        string before,
        string callback,
        string after,
        string wrong,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(before);

        var prefix = before.Length == 0 ? string.Empty : before + ", ";
        var matching = $"{reference} instance of function({prefix}{callback}{after}) as item()*";
        var other = $"{reference} instance of function({prefix}{wrong}{after}) as item()*";

        await Assert.That(Run(matching)).IsEqualTo("boolean:True");
        await Assert.That(Run(other)).IsEqualTo("boolean:False");
    }

    // The XPath 3.1 overloads keep the declaration they had: the callback has no position parameter there.
    [Test]
    [Arguments("for-each#2", "function(item()) as item()*", "function(item(), xs:integer) as item()*")]
    [Arguments("filter#2", "function(item()) as xs:boolean", "function(item(), xs:integer) as xs:boolean?")]
    [Arguments(
        "for-each-pair#3",
        "function(item(), item()) as item()*",
        "function(item(), item(), xs:integer) as item()*"
    )]
    public async Task CallbackParameter_KeepsTheXPath31Declaration_InXPath31(
        string reference,
        string callback,
        string draft,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(reference);

        var prefix = reference.EndsWith("#3", StringComparison.Ordinal) ? "item()*, item()*, " : "item()*, ";
        await Assert
            .That(Run($"{reference} instance of function({prefix}{callback}) as item()*", XPathVersion.V31))
            .IsEqualTo("boolean:True");
        await Assert
            .That(Run($"{reference} instance of function({prefix}{draft}) as item()*", XPathVersion.V31))
            .IsEqualTo("boolean:False");
    }

    // The documented deviation of #3706: the QT4 keyword cases spell callback types that differ from the pinned draft, which the engine follows.
    // The function test on the suite's spelling is false for the partial application, and true for the draft's spelling.
    [Test]
    [Arguments(
        "fold-left(input := ?, init := ?, action := ?)",
        "item()*, item()*, fn($acc as item()*, $item as item()) as item()*",
        "item()*, item()*, fn($acc as item()*, $item as item(), $pos as xs:integer) as item()*"
    )]
    [Arguments(
        "fold-right(input := ?, init := ?, action := ?)",
        "item()*, item()*, fn($item as item(), $acc as item()*) as item()*",
        "item()*, item()*, fn($item as item(), $acc as item()*, $pos as xs:integer) as item()*"
    )]
    [Arguments(
        "scan(input := ?, init := ?, action := ?)",
        "item()*, item()*, fn($acc as item()*, $item as item(), $pos as xs:integer) as item()*",
        "item()*, item()*, fn($acc as item()*, $item as item()) as item()*"
    )]
    public async Task KeywordPartialApplication_DeviatesFromTheQt4SuiteSpelling_InXPath40(
        string partial,
        string suiteParameters,
        string draftParameters,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(partial);

        await Assert
            .That(Run($"{partial} instance of function({suiteParameters}) as item()*"))
            .IsEqualTo("boolean:False");
        await Assert
            .That(Run($"{partial} instance of function({draftParameters}) as item()*"))
            .IsEqualTo("boolean:True");
    }
}
