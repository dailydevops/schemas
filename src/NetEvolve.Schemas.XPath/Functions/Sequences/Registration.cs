namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;

/// <summary>
/// The registration file of the sequence and aggregate group: its module initializer stages <see cref="Register"/> into the default
/// catalog (#123, AP8, option B), so no shared list names the group. The group holds the cardinality functions, the aggregates, the
/// functions that compare and select values (<c>fn:distinct-values</c>, <c>fn:index-of</c>, <c>fn:deep-equal</c>), and the functions
/// that cut and rearrange a sequence.
/// </summary>
/// <remarks>
/// Limitation: the design names the folder <c>Functions/Sequence</c>; the work package owns <c>Functions/Sequences</c>. The
/// collations other than the codepoint collation are left to XP-25 (#267).
/// </remarks>
internal static class Registration
{
    // Decision (#123, AP8, option B): a library registers its function groups through a module initializer, so CA2255 is suppressed in this file, once, and not in any other.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() => FunctionCatalog.Default.Stage(Register);
#pragma warning restore CA2255

    /// <summary>Adds the functions of the group.</summary>
    /// <param name="builder">The catalog builder.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    internal static void Register(FunctionCatalogBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add(new EmptyFunction());
        builder.Add(new ExistsFunction());
        builder.Add(new CountFunction());
        builder.Add(new ZeroOrOneFunction());
        builder.Add(new OneOrMoreFunction());
        builder.Add(new ExactlyOneFunction());
        builder.Add(new SumFunction());
        builder.Add(new AverageFunction());
        // XPath 4.0: each function of its own version comes first, because the registry takes the first match.
        builder.Add(MinFunction.CreateForXPath40());
        builder.Add(new MinFunction());
        builder.Add(new MinFunction(binaryOrdering: true));
        builder.Add(MaxFunction.CreateForXPath40());
        builder.Add(new MaxFunction());
        builder.Add(new MaxFunction(binaryOrdering: true));
        builder.Add(DistinctValuesFunction.CreateForXPath40());
        builder.Add(new DistinctValuesFunction());
        builder.Add(IndexOfFunction.CreateForXPath40());
        builder.Add(new IndexOfFunction());
        // The registry takes the first match, so the function of XPath 4.0, which the version mask of 4.0 alone admits, comes first.
        builder.Add(new Xpath4DeepEqualFunction());
        builder.Add(new DeepEqualFunction());
        builder.Add(new SubsequenceFunction(true));
        builder.Add(new SubsequenceFunction(false));
        builder.Add(new InsertBeforeFunction());
        builder.Add(new RemoveFunction(xpath4: true));
        builder.Add(new RemoveFunction());
        builder.Add(new ReverseFunction());
        builder.Add(new UnorderedFunction());
        builder.Add(new ErrorFunction(emptyCodeAllowed: true, optionalDescription: true));
        builder.Add(new ErrorFunction(emptyCodeAllowed: false));
        builder.Add(new ErrorFunction(emptyCodeAllowed: true));
        builder.Add(new TraceFunction(xpath4: true));
        builder.Add(new TraceFunction());
        builder.Add(TraceFunction.CreateWithoutLabel());

        // The functions that Functions and Operators 4.0 adds; each one is visible in XPath 4.0 only (#50, #2774).
        builder.Add(new IdentityFunction());
        builder.Add(new VoidFunction());
        builder.Add(new InsertSeparatorFunction());
        builder.Add(new SliceFunction());
        builder.Add(new AtomicEqualFunction());
        builder.Add(new DuplicateValuesFunction());
        builder.Add(new GenerateFunction());
        builder.Add(new SubsequenceMatchFunction(SubsequenceMatchFunction.Mode.Start));
        builder.Add(new SubsequenceMatchFunction(SubsequenceMatchFunction.Mode.End));
        builder.Add(new SubsequenceMatchFunction(SubsequenceMatchFunction.Mode.Contains));

        // Result types of the Functions and Operators 3.1 signatures; a function that is not listed keeps the default item()*.
        builder.Declare("empty", "xs:boolean");
        builder.Declare("exists", "xs:boolean");
        builder.Declare("count", "xs:integer");
        builder.DeclareParameter("count", 0, "item()*");
        builder.Declare("zero-or-one", "item()?");
        builder.Declare("one-or-more", "item()+");
        builder.Declare("exactly-one", "item()");
        builder.Declare("sum", "xs:anyAtomicType", 1, 1);
        builder.Declare("sum", "xs:anyAtomicType?", 2, 2);
        builder.Declare("avg", "xs:anyAtomicType?");
        builder.Declare("min", "xs:anyAtomicType?");
        builder.Declare("max", "xs:anyAtomicType?");
        builder.Declare("distinct-values", "xs:anyAtomicType*");
        builder.Declare("index-of", "xs:integer*");
        builder.Declare("deep-equal", "xs:boolean");
        builder.Declare("subsequence", "item()*");
        builder.Declare("insert-before", "item()*");
        builder.Declare("remove", "item()*");
        builder.Declare("reverse", "item()*");
        builder.Declare("unordered", "item()*");
        builder.Declare("trace", "item()*");
        builder.Declare("identity", "item()*");
        builder.Declare("void", "empty-sequence()");
        builder.Declare("insert-separator", "item()*");
        builder.Declare("slice", "item()*");
        builder.Declare("atomic-equal", "xs:boolean");
        builder.Declare("duplicate-values", "xs:anyAtomicType*");
        builder.Declare("generate", "item()*");
        builder.DeclareParameter("generate", 1, "function(item(), xs:integer) as item()?", XPathVersionMask.V40);
        builder.Declare("starts-with-subsequence", "xs:boolean");
        builder.Declare("ends-with-subsequence", "xs:boolean");
        builder.Declare("contains-subsequence", "xs:boolean");

        // fn:error returns none in the specification; the notation has no such type, so item()* is declared explicitly.
        builder.Declare("error", "item()*");
    }
}
