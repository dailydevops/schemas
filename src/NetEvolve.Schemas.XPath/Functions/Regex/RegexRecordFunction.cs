namespace NetEvolve.Schemas.XPath.Functions.Regex;

using System;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.AnalyzeString;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:regex($pattern as xs:string, $flags as xs:string? := "") as fn:compiled-regex-record</c> (Functions and Operators 4.0,
/// qt4cg/qtspecs commit f0c99407, 2026-12-15): it compiles the pattern and the flags once and returns a map with the fields <c>pattern</c>,
/// <c>flags</c>, <c>matches</c>, <c>tokenize</c>, <c>replace</c>, <c>analyze-string</c>, and <c>matching-segments</c>. The last five are function items that run
/// <c>fn:matches</c>, <c>fn:tokenize</c>, <c>fn:replace</c>, <c>fn:analyze-string</c>, and <c>fn:matching-segments</c> over the compiled pattern. It exists in XPath 4.0 only.
/// </summary>
/// <remarks>
/// The result is a map labeled as <c>fn:compiled-regex-record</c>. Limitations: the field <c>replace</c> takes a replacement string only, because <c>fn:replace</c> of this
/// library has no replacement function.
/// </remarks>
internal sealed class RegexRecordFunction : RegexFunction
{
    private const string AnalyzeResult = "element(Q{http://www.w3.org/2005/xpath-functions}analyze-string-result)";

    private static readonly SequenceTypeInfo String = DeclaredResultTypes.Bind("xs:string");

    // The label makes a key that the record does not declare a type error in a lookup, and so a call of it too.
    private static readonly LabeledRecordType CompiledRegexRecord = BuiltInRecordTypes.TryGet(
        new XPathQName("http://www.w3.org/2005/xpath-functions", "compiled-regex-record"),
        out var type
    )
        ? type
        : throw new InvalidOperationException("The built-in record type fn:compiled-regex-record is not defined.");

    private readonly MatchesFunction _matches;
    private readonly TokenizeFunction _tokenize;
    private readonly ReplaceFunction _replace;
    private readonly AnalyzeStringFunction _analyze;
    private readonly MatchingSegmentsFunction _segments;

    /// <summary>Initializes a new instance of the <see cref="RegexRecordFunction"/> class.</summary>
    /// <param name="cache">The cache of the compiled patterns.</param>
    /// <exception cref="ArgumentNullException"><paramref name="cache"/> is <see langword="null"/>.</exception>
    public RegexRecordFunction(PatternCache cache)
        : base("regex", 1, 2, [OneString, OptionalString], cache, XPathVersionMask.V40)
    {
        _matches = new MatchesFunction(cache, XPathVersionMask.V40);
        _tokenize = new TokenizeFunction(cache, XPathVersionMask.V40);
        _replace = new ReplaceFunction(cache, XPathVersionMask.V40);
        _analyze = new AnalyzeStringFunction(cache, XPathVersionMask.V40);
        _segments = new MatchingSegmentsFunction(cache);
    }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var pattern = Text(invocation.Arguments[0]);
        var flags = invocation.Arguments.Length > 1 ? Text(invocation.Arguments[1]) : string.Empty;

        // Compiling here raises FORX0001 and FORX0002 from the call of fn:regex, not from the first call of a field function.
        var operations = Compile(pattern, flags);
        var patternSequence = XdmSequence.Create(XdmItem.FromString(pattern));
        var flagsSequence = XdmSequence.Create(XdmItem.FromString(flags));
        XdmSequence Item(int arity, string result, Kind kind) =>
            XdmSequence.Create(
                XdmItem.FromFunction(new Field(arity, result, this, operations, patternSequence, flagsSequence, kind))
            );

        invocation.Result = XdmMap
            .Empty.Put(XdmItem.FromString("pattern"), patternSequence)
            .Put(XdmItem.FromString("flags"), flagsSequence)
            .Put(XdmItem.FromString("matches"), Item(1, "xs:boolean", Kind.Matches))
            .Put(XdmItem.FromString("tokenize"), Item(1, "xs:string*", Kind.Tokenize))
            .Put(XdmItem.FromString("replace"), Item(2, "xs:string", Kind.Replace))
            .Put(XdmItem.FromString("analyze-string"), Item(1, AnalyzeResult, Kind.Analyze))
            .Put(XdmItem.FromString("matching-segments"), Item(1, "map(xs:string, item()*)*", Kind.Segments))
            .WithLabel(CompiledRegexRecord)
            .ToSequence();
        return XPathEvaluationStatus.Ok;
    }

    private enum Kind
    {
        Matches,
        Tokenize,
        Replace,
        Analyze,
        Segments,
    }

    private sealed class Field : XdmFunction
    {
        private readonly RegexRecordFunction _owner;
        private readonly RegexOperations _operations;
        private readonly XdmSequence _pattern;
        private readonly XdmSequence _flags;
        private readonly Kind _kind;

        public Field(
            int arity,
            string result,
            RegexRecordFunction owner,
            RegexOperations operations,
            XdmSequence pattern,
            XdmSequence flags,
            Kind kind
        )
            : base(null, new FunctionSignature(Parameters(arity), DeclaredResultTypes.Bind(result)))
        {
            _owner = owner;
            _operations = operations;
            _pattern = pattern;
            _flags = flags;
            _kind = kind;
        }

        private static SequenceTypeInfo[] Parameters(int arity)
        {
            var parameters = new SequenceTypeInfo[arity];
            for (var i = 0; i < parameters.Length; i++)
            {
                parameters[i] = String;
            }

            return parameters;
        }

        public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
        {
            // Every field declares $s as xs:string, but the functions behind them also take the empty sequence.
            if (arguments[0].Count != 1)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            switch (_kind)
            {
                case Kind.Matches:
                    return _owner._matches.CallBound(context, [arguments[0], _pattern, _flags], _operations);
                case Kind.Tokenize:
                    return _owner._tokenize.CallBound(context, [arguments[0], _pattern, _flags], _operations);
                case Kind.Replace:
                    return _owner._replace.CallBound(
                        context,
                        [arguments[0], _pattern, arguments[1], _flags],
                        _operations
                    );
                case Kind.Segments:
                    return _owner._segments.CallBound(context, [arguments[0], _pattern, _flags], _operations);
                default:
                    return _owner._analyze.CallOwned(context, [arguments[0], _pattern, _flags]);
            }
        }
    }
}
