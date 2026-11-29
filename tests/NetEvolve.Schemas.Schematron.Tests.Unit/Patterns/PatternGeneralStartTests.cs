namespace NetEvolve.Schemas.Schematron.Tests.Unit.Patterns;

using System.Globalization;
using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using static PatternFixture;

/// <summary>
/// The pattern starts of XSLT 3.0 section 5.5 beyond <c>$v/a</c>, <c>id()</c>, and <c>key()</c> (#1641): a variable reference
/// with predicates and any other function call, alone or followed by a relative path. The start is compiled as a node
/// expression as a whole, so a positional predicate counts within the sequence of the variable or call.
/// </summary>
public class PatternGeneralStartTests
{
    private const string AllKinds = "Document, Element, Attribute, Text, Comment, ProcessingInstruction";

    private static string Describe(string pattern)
    {
        var binding = new PatternTestBinding(true);
        var compiled = Compile(new PatternMatcher(binding), pattern);
        var priorities = new List<string>();
        foreach (var priority in PatternMatcher.DefaultPriorities(compiled))
        {
            priorities.Add(priority.ToString(CultureInfo.InvariantCulture));
        }

        var names = new List<string>();
        foreach (var name in compiled.CandidateNames)
        {
            names.Add(name.LocalName);
        }

        return $"{string.Join(";", priorities)}|{compiled.NodeKinds}|{string.Join(",", names)}|{string.Join(";", binding.Compiled)}";
    }

    [Test]
    [Arguments("$v[@k]", "0.5|" + AllKinds + "||$v[@k]")]
    [Arguments("$v[2]", "0.5|" + AllKinds + "||$v[2]")]
    [Arguments("$v[@k]/a", "0.5|Element|a|$v[@k]")]
    [Arguments("$v[1]//a", "0.5|Element|a|$v[1]")]
    [Arguments("$v[@k][1]/a/@b", "0.5|Attribute|b|$v[@k][1]")]
    [Arguments("doc('x.xml')", "0.5|" + AllKinds + "||doc('x.xml')")]
    [Arguments("doc('x.xml')//a", "0.5|Element|a|doc('x.xml')")]
    [Arguments("root(.)/a", "0.5|Element|a|root(.)")]
    [Arguments("fn:root(.)/a[@k]", "0.5|Element|a|fn:root(.);@k")]
    [Arguments("doc('x.xml')[1]/a", "0.5|Element|a|doc('x.xml')[1]")]
    [Arguments("key('k', 'v')[1]/a", "0.5|Element|a|key('k', 'v')[1]")]
    [Arguments("$v[@k] | a", "0.5;0|" + AllKinds + "||$v[@k]")]
    public async Task TryCompile_GeneralStart_BuildsAPlanWithPriorityHalf(string pattern, string expected) =>
        await Assert.That(Describe(pattern)).IsEqualTo(expected);

    [Test]
    [Arguments("$v[@k]/ancestor::a", "axis", 1, 10)]
    [Arguments("doc('x.xml')/id('x')", "step-kind", 1, 15)]
    public async Task TryCompile_GeneralStartWithUnsupportedRest_ReportsUnsupportedPattern(
        string pattern,
        string rule,
        int line,
        int column
    )
    {
        var matcher = new PatternMatcher(new PatternTestBinding(true));

        var compiled = matcher.TryCompile(pattern, PatternUse.RuleContext, Scope, out _, out var problem);

        await Assert.That(compiled).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.PatternUnsupported);
        await Assert.That(problem.Constraint).IsEqualTo(rule);
        await Assert.That(problem.Location.Line).IsEqualTo(line);
        await Assert.That(problem.Location.Column).IsEqualTo(column);
    }

    [Test]
    [Arguments("$v[@k]/a")]
    [Arguments("root(.)/a")]
    [Arguments("doc('x.xml')//a")]
    public async Task TryCompile_GeneralStartUnderXPathBinding_ReportsUnsupportedPattern(string pattern)
    {
        var matcher = new PatternMatcher(new PatternTestBinding());

        var compiled = matcher.TryCompile(pattern, PatternUse.RuleContext, Scope, out _, out var problem);

        await Assert.That(compiled).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.PatternUnsupported);
    }
}
