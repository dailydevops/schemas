namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.TryCatch;

using System.Globalization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;

public class TryFinallyTests
{
    private const string Errors = "declare namespace err = \"http://www.w3.org/2005/xqt-errors\"; ";

    [Test]
    [Arguments("try { 42 } finally {}", "42")]
    [Arguments("try { 42 } finally { () }", "42")]
    [Arguments("try { 1, 2 } finally { () }", "1 2")]
    [Arguments("try { 42 } catch * { 97 } finally { () }", "42")]
    [Arguments("try { 1 div 0 } catch * { 97 } finally { () }", "97")]
    [Arguments("try {} finally {}", "")]
    [Arguments("try {} catch * { 1 }", "")]
    [Arguments("try { 1 div 0 } catch * {}", "")]
    [Arguments("for $i in 1 to 3 return try { 10 idiv ($i - 2) } catch * { 0 } finally {}", "-10 0 10")]
    [Arguments("(1, 2, 3)[(try { . idiv (. - 2) } catch * { 0 } finally { () }) = 0]", "2")]
    public async Task Finally_Success_KeepsTheResult(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("try { 42 } finally { error() }", "FOER0000")]
    [Arguments("try { 1 div 0 } finally {}", "FOAR0001")]
    [Arguments("try { 1 div 0 } catch err:FOER0000 { 1 } finally {}", "FOAR0001")]
    [Arguments("try { 1 div 0 } catch err:FOER0000 { 1 } finally { error() }", "FOER0000")]
    [Arguments("try { 1 } catch * { 2 } finally { 1 div 0 }", "FOAR0001")]
    [Arguments("try { 1 div 0 } catch * { error() } finally { () }", "FOER0000")]
    [Arguments("try { error() } catch * { 1 } finally { 1 div 0 }", "FOAR0001")]
    [Arguments("try { 42 } finally { 99 }", "XQTY0153")]
    [Arguments("try { 1 div 0 } finally { 99 }", "XQTY0153")]
    [Arguments("declare variable $x := 1 div 0; try { $x } catch * { 0 } finally { error() }", "FOER0000")]
    public async Task Finally_Errors_ReplaceThePendingOutcome(string query, string code) =>
        await Assert.That(Run(Errors + query)).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("try { try { 1 div 0 } finally {} } catch err:FOAR0001 { \"caught\" }", "caught")]
    [Arguments("try { try { 1 div 0 } finally { error() } } catch * { local-name-from-QName($err:code) }", "FOER0000")]
    [Arguments(
        "try { try { error() } catch * { 1 div 0 } finally {} } catch * { local-name-from-QName($err:code) }",
        "FOAR0001"
    )]
    [Arguments(
        "declare function local:f() { 1 div 0 }; try { try { error() } catch * { local:f() } finally { error((), \"f\") } } catch * { $err:description }",
        "f"
    )]
    [Arguments(
        "declare function local:f() { 1 div 0 }; try { try { 1 div 0 } catch * { local:f() } finally {} } catch * { \"outer\" }",
        "outer"
    )]
    public async Task Finally_Nested(string query, string expected) =>
        await Assert.That(Run(Errors + query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("try { 1 } catch * { 2 } finally { $err:code }")]
    [Arguments("try { 1 } finally { $err:map }")]
    public async Task Finally_DoesNotSeeTheErrorVariables(string query) =>
        await Assert.That(Run(Errors + query)).IsEqualTo((string.Empty, "XPST0008"));

    [Test]
    [Arguments("try { 1 } finally {} finally {}")]
    [Arguments("try { 1 } finally {} catch * { 2 }")]
    [Arguments("try { 1 } finally")]
    [Arguments("try { 1 }")]
    public async Task Finally_MalformedForms_FailToParse(string query) =>
        await Assert.That(Run(query)).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    [Arguments("try { 1 } finally {}", "XPST0003")]
    [Arguments("try { 1 } catch * { 2 } finally {}", "XPST0003")]
    [Arguments("try { 1 } catch * { $err:map }", "XPST0008")]
    [Arguments("try { 1 } catch * { $err:stack-trace }", "XPST0008")]
    public async Task Xquery31_HasNeitherFinallyNorTheNewVariables(string query, string code) =>
        await Assert.That(Run(Errors + query, version: XQueryVersion.V31)).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("count($err:stack-trace)", "0")]
    [Arguments("map:size($err:map)", "8")]
    [Arguments(
        "string-join(map:keys($err:map), \" \")",
        "code description value module line-number column-number stack-trace additional"
    )]
    [Arguments("local-name-from-QName($err:map?code)", "boom")]
    [Arguments("$err:map?description", "broke")]
    [Arguments("$err:map?value", "1 2")]
    [Arguments(
        "count(($err:map?module, $err:map?line-number, $err:map?column-number, $err:map?stack-trace, $err:map?additional))",
        "0"
    )]
    [Arguments("$err:map instance of fn:error-details-record", "true")]
    public async Task ErrMap_HoldsTheErrorInformation(string body, string expected) =>
        await Assert
            .That(
                Run(Errors + "try { error(QName(\"urn:x\", \"x:boom\"), \"broke\", (1, 2)) } catch * { " + body + " }")
            )
            .IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare function local:f($n) { local:f($n + 1) + 1 }; ", "local:f(1)", "XP0003")]
    public async Task Finally_RecursionLimit_PassesThroughCatchAllAndFinally(string prolog, string body, string code)
    {
        await Assert
            .That(Run(prolog + "try { " + body + " } catch * { 0 } finally { error() }"))
            .IsEqualTo((string.Empty, "{urn:netevolve:schemas:xpath}" + code));
        await Assert
            .That(Run(prolog + "try { try { " + body + " } finally { 99 } } catch * { 0 }"))
            .IsEqualTo((string.Empty, "{urn:netevolve:schemas:xpath}" + code));
    }

    [Test]
    public async Task Finally_RecursingAfterTheRecursionLimit_StaysBounded() =>
        await Assert
            .That(
                Run(
                    "declare function local:f($n) { try { local:f($n + 1) } finally { local:f($n + 1) } }; try { local:f(1) } catch * { 0 }"
                )
            )
            .IsEqualTo((string.Empty, "{urn:netevolve:schemas:xpath}XP0003"));

    [Test]
    public async Task Finally_WorkBudget_PassesThroughCatchAll() =>
        await Assert
            .That(
                Run("try { count(for $i in 1 to 10000 return $i) } catch * { 0 } finally { error() }", static context =>
                    context.WorkBudget = new XPathWorkBudget(50)
                )
            )
            .IsEqualTo((string.Empty, "{urn:netevolve:schemas:xpath}XP0010"));

    [Test]
    public async Task Finally_RunsWhenALimitIsBreached()
    {
        var messages = 0;

        var result = Run("try { count((1 to 100) ! (., .)) } finally { message(\"done\") }", context =>
        {
            context.Limits = XPathLimits.Default.WithMaxSequenceSize(10);
            context.Host.Trace = (_, _) => messages++;
        });

        await Assert.That(result).IsEqualTo((string.Empty, "{urn:netevolve:schemas:xpath}XP0004"));
        await Assert.That(messages).IsEqualTo(1);
    }

    [Test]
    public async Task Finally_Cancellation_IsNotReplaced(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await source.CancelAsync();
        var compiled = XQueryCompiler.TryCompile(
            "try { try { count(for $i in 1 to 5000 return $i) } finally { error() } } catch * { 0 }",
            version: XQueryVersion.V40
        );
        using var context = new XPathEvaluationContext { CancellationToken = source.Token };

        await Assert.That(() => compiled.Program!.Evaluate(context)).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Finally_HostException_IsNotReplaced() =>
        await Assert
            .That(() =>
                Run(
                    "try { try { message(\"x\") } finally { error() } } catch * { 0 }",
                    static context => context.Host.Trace = static (_, _) => throw new InvalidOperationException("host")
                )
            )
            .Throws<InvalidOperationException>();

    private static (string Value, string Code) Run(
        string query,
        Action<XPathEvaluationContext>? configure = null,
        XQueryVersion version = XQueryVersion.V40
    )
    {
        var compiled = XQueryCompiler.TryCompile(query, version: version);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            configure?.Invoke(context);
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    private static string Render(XdmSequence value)
    {
        var parts = new string[value.Count];
        for (var i = 0; i < parts.Length; i++)
        {
            var item = value[i];
            parts[i] =
                item.TryGetString(out var text) ? text!
                : item.TryGetInteger(out var integer) ? integer.ToString(CultureInfo.InvariantCulture)
                : item.TryGetBoolean(out var boolean) ? (boolean ? "true" : "false")
                : item.ToString()!;
        }

        return string.Join(" ", parts);
    }
}
