namespace NetEvolve.Schemas.XPath.Syntax.Parser;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Recursive descent over the lexer tokens for the expression productions of XPath 2.0 (Second Edition) A.1, [2] to
/// [19], plus the XPath 3.0 additions. The binary levels share one precedence-climbing loop that follows the
/// precedence order of A.4; the paths, steps, and primaries are in <c>ExpressionParser.Steps.cs</c>, the types and
/// kind tests in <c>ExpressionParser.Types.cs</c>.
/// </summary>
/// <remarks>
/// The first syntax error ends the parse with XPST0003 and the range of the offending token. The parser holds one
/// token of lookahead and copies the lexer for a second one; the text is never copied except for names and the values
/// stored in the tree.
/// </remarks>
internal ref partial struct ExpressionParser
{
    private const int OrLevel = 1;
    private const int AndLevel = 2;
    private const int ComparisonLevel = 3;
    private const int OtherwiseLevel = 4;
    private const int ConcatLevel = 5;
    private const int RangeLevel = 6;
    private const int AdditiveLevel = 7;
    private const int MultiplicativeLevel = 8;
    private const int UnionLevel = 9;
    private const int IntersectLevel = 10;
    private const int ButWithLevel = 11;

    private readonly ReadOnlySpan<char> _text;
    private readonly bool _v30;
    private readonly bool _v31;
    private readonly bool _v40;
    private readonly XPathVersion _version;
    private readonly IExpressionParserExtension? _extension;
    private XPathLexer _lexer;
    private XPathToken _current;
    private XPathToken _peeked;
    private XPathLexer _peekedLexer;
    private bool _hasPeeked;
    private int _lastEnd;
    private int _depth;
    private int _destructurings;

    // The temporary variable of a destructuring binding lives in a private namespace, so no query can name it.
    private const string DestructuringNamespace = "urn:netevolve:schemas:xpath:destructuring";
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";
    private List<Expression>? _scratch;
    private readonly int _maxNestingDepth;

    // Child lists are built on one shared scratch stack; parsing is strictly nested, so each list owns the range from
    // its mark to the top and truncates back to the mark when it is taken.
    private int Mark() => (_scratch ??= new List<Expression>(16)).Count;

    private void Push(Expression expression) => (_scratch ??= new List<Expression>(16)).Add(expression);

    private OwnedList<Expression> Take(int start)
    {
        var scratch = _scratch!;
        var count = scratch.Count - start;
        if (count == 0)
        {
            return new OwnedList<Expression>(Array.Empty<Expression>());
        }

        var items = new Expression[count];
        scratch.CopyTo(start, items, 0, count);
        scratch.RemoveRange(start, count);
        return new OwnedList<Expression>(items);
    }

    /// <summary>Initializes a new instance of the <see cref="ExpressionParser"/> struct.</summary>
    /// <param name="text">The expression; it must outlive the parser.</param>
    /// <param name="version">
    /// The language version; the productions of XPath 3.0 apply from <see cref="XPathVersion.V30"/> on.
    /// </param>
    /// <param name="maxNestingDepth">The deepest nesting accepted.</param>
    /// <param name="extension">The host language handlers; <see langword="null"/> for plain XPath.</param>
    /// <param name="startOffset">The offset in <paramref name="text"/> where parsing starts.</param>
    public ExpressionParser(
        ReadOnlySpan<char> text,
        XPathVersion version = XPathVersion.V20,
        int maxNestingDepth = XPathParser.MaxNestingDepth,
        IExpressionParserExtension? extension = null,
        int startOffset = 0
    )
    {
        _text = text;
        _version = version;
        _extension = extension;
        _v30 = version >= XPathVersion.V30;
        _v31 = version >= XPathVersion.V31;
        _v40 = version >= XPathVersion.V40;
        _lexer = new XPathLexer(text, version, startOffset);
        _current = _lexer.Next();
        _lastEnd = startOffset;
        _depth = 0;
        _maxNestingDepth = maxNestingDepth;
    }

    /// <summary>Parses the whole input as one expression.</summary>
    /// <returns>The tree.</returns>
    /// <exception cref="XPathException">The input is not a valid expression (XPST0003).</exception>
    public Expression ParseExpression()
    {
        // One parse owns the scratch list of the thread from here to the end, whether it succeeds or throws.
        var scratch = _scratch = ParserScratch.Rent();
        try
        {
            var start = _current.Span.Offset;
            string? defaultElementNamespace = null;
            List<NamespaceDeclaration>? declarations = null;
            var hasDeclarations = _v40 && TryParseNamespaceDeclarations(out defaultElementNamespace, out declarations);
            var expression = ParseExpr();
            if (_current.Kind != XPathTokenKind.EndOfInput)
            {
                throw Unexpected();
            }

            return hasDeclarations
                ? new NamespaceDeclarationsExpression(
                    Span(start),
                    defaultElementNamespace,
                    declarations ?? (IReadOnlyList<NamespaceDeclaration>)[],
                    expression
                )
                : expression;
        }
        finally
        {
            _scratch = null;
            ParserScratch.Return(scratch);
        }
    }

    // [2] Expr
    private Expression ParseExpr()
    {
        var start = _current.Span.Offset;
        var first = ParseExprSingle();
        if (_current.Kind != XPathTokenKind.Comma)
        {
            return first;
        }

        List<Expression> items = [first];
        while (_current.Kind == XPathTokenKind.Comma)
        {
            _ = Advance();
            items.Add(ParseExprSingle());
        }

        return new SequenceExpression(Span(start), items);
    }

    // [3] ExprSingle
    private Expression ParseExprSingle()
    {
        Enter();
        var begin = _current.Span.Offset;
        var expression =
            _extension is not null && _extension.TryParseExprSingle(ref this, out var hosted)
                ? hosted!
                : _current.Kind switch
                {
                    XPathTokenKind.For => ParseFor(),
                    XPathTokenKind.Let => ParseLet(),
                    XPathTokenKind.Some or XPathTokenKind.Every => ParseQuantified(),
                    XPathTokenKind.If => ParseIf(),
                    _ => ParseBinary(OrLevel),
                };

        // XPath 4.0: C ?? T !! E is if (C) then T else E; the branches are ExprSingle, so the chain nests to the right.
        if (_v40 && _current.Kind == XPathTokenKind.TernaryThen && expression is not IfExpression)
        {
            _ = Advance();
            var then = ParseExprSingle();
            Expect(XPathTokenKind.TernaryElse);
            expression = new IfExpression(Span(begin), expression, then, ParseExprSingle());
        }

        _depth--;
        return expression;
    }

    // [4] ForExpr
    private ForExpression ParseFor()
    {
        var start = Advance().Span.Offset;
        var bindings = _v40 ? ParseForBindings() : ParseBindings(XPathTokenKind.In, true);
        var result = ParseForLetReturn();
        return new ForExpression(Span(start), bindings, result);
    }

    // XPath 4.0 [ForLetReturn]: a clause is followed by "return" and an ExprSingle, or under V40 by another for or let
    // clause. The chain is the nested expression "for ... return for ...", so the later clause sees the earlier variables.
    private Expression ParseForLetReturn()
    {
        if (_v40 && _current.Kind is XPathTokenKind.For or XPathTokenKind.Let)
        {
            Enter();
            var chained = _current.Kind == XPathTokenKind.For ? (Expression)ParseFor() : ParseLet();
            _depth--;
            return chained;
        }

        Expect(XPathTokenKind.Return);
        return ParseExprSingle();
    }

    // XPath 4.0 [ForClause]: each binding is an item binding, "member $m" over an array, or "key $k" and "value $v" over a map.
    private List<VariableBinding> ParseForBindings()
    {
        List<VariableBinding> bindings = [];
        do
        {
            var start = _current.Span.Offset;
            var kind = BindingKeyword();
            if (kind is null)
            {
                bindings.Add(ParseItemBinding(start));
                continue;
            }

            _ = Advance();
            var (name, type, position) = ParseBoundVariable();
            QualifiedName? valueName = null;
            SequenceType? valueType = null;
            QualifiedName? valuePosition = null;
            if (kind == ForBindingKind.Key && BindingKeyword() == ForBindingKind.Value)
            {
                _ = Advance();
                (valueName, valueType, valuePosition) = ParseBoundVariable();
                kind = ForBindingKind.KeyValue;
            }

            Expect(XPathTokenKind.In);
            var source = ParseExprSingle();
            bindings.Add(
                new VariableBinding(
                    Span(start),
                    name,
                    source,
                    type,
                    position,
                    kind,
                    valueName,
                    valueType,
                    valuePosition
                )
            );
        } while (Accept(XPathTokenKind.Comma));

        return bindings;
    }

    private VariableBinding ParseItemBinding(int start)
    {
        var (name, type, position) = ParseBoundVariable();
        Expect(XPathTokenKind.In);
        var source = ParseExprSingle();
        return new VariableBinding(Span(start), name, source, type, position);
    }

    // The keyword member, key, or value of a for binding: a name that is followed by a variable.
    private ForBindingKind? BindingKeyword()
    {
        if (_current.Kind != XPathTokenKind.Name || PeekKind() != XPathTokenKind.Dollar)
        {
            return null;
        }

        var text = TextOf(_current);
        return text.SequenceEqual("member") ? ForBindingKind.Member
            : text.SequenceEqual("key") ? ForBindingKind.Key
            : text.SequenceEqual("value") ? ForBindingKind.Value
            : null;
    }

    // VarNameAndType PositionalVar?
    private (QualifiedName Name, SequenceType? Type, QualifiedName? Position) ParseBoundVariable()
    {
        Expect(XPathTokenKind.Dollar);
        var name = ParseVariableName();
        var type = Accept(XPathTokenKind.As) ? ParseSequenceType() : null;
        QualifiedName? position = null;
        if (Accept(XPathTokenKind.AtKeyword))
        {
            Expect(XPathTokenKind.Dollar);
            position = ParseVariableName();
        }

        return (name, type, position);
    }

    // XPath 3.0 [LetExpr]: the bindings use ":=" instead of "in".
    private LetExpression ParseLet()
    {
        var start = Advance().Span.Offset;
        var bindings = ParseLetBindings();

        // XPath 4.0: a following let clause means the same as a comma. Its bindings join this expression, so a long chain of clauses
        // does not nest and does not use up the nesting depth.
        while (_v40 && _current.Kind == XPathTokenKind.Let)
        {
            _ = Advance();
            bindings.AddRange(ParseLetBindings());
        }

        var result = ParseForLetReturn();
        return new LetExpression(Span(start), bindings, result);
    }

    // XPath 3.0 LetValueBinding, and under XPath 4.0 also LetSequenceBinding "$(a, b)", LetArrayBinding "$[a, b]", and
    // LetMapBinding "${a, b}". A destructuring binding is expanded as the specification describes: the whole value is bound to a
    // temporary variable that no query can name, then each variable is bound from it in order, so a later variable of the same
    // name hides an earlier one.
    private List<VariableBinding> ParseLetBindings()
    {
        List<VariableBinding> bindings = [];
        do
        {
            if (_v40 && _current.Kind == XPathTokenKind.Dollar && IsDestructuringOpener(PeekKind()))
            {
                ParseDestructuring(bindings);
                continue;
            }

            bindings.AddRange(ParseBindings(XPathTokenKind.ColonEqual, false, single: true));
        } while (Accept(XPathTokenKind.Comma));

        return bindings;
    }

    private static bool IsDestructuringOpener(XPathTokenKind kind) =>
        kind is XPathTokenKind.LeftParen or XPathTokenKind.LeftBracket or XPathTokenKind.LeftBrace;

    private void ParseDestructuring(List<VariableBinding> bindings)
    {
        var start = _current.Span.Offset;
        _ = Advance();
        var opener = Advance().Kind;
        var closer = opener switch
        {
            XPathTokenKind.LeftParen => XPathTokenKind.RightParen,
            XPathTokenKind.LeftBracket => XPathTokenKind.RightBracket,
            _ => XPathTokenKind.RightBrace,
        };
        List<(QualifiedName Name, SequenceType? Type, int Offset)> targets = [];
        do
        {
            var targetStart = _current.Span.Offset;
            Expect(XPathTokenKind.Dollar);
            var name = ParseVariableName();
            var type = Accept(XPathTokenKind.As) ? ParseSequenceType() : null;
            targets.Add((name, type, targetStart));
        } while (Accept(XPathTokenKind.Comma));

        Expect(closer);
        var declared = Accept(XPathTokenKind.As) ? ParseSequenceType() : null;
        Expect(XPathTokenKind.ColonEqual);
        var source = ParseExprSingle();

        var span = Span(start);
        var temporary = NextTemporary(span);
        var container = opener switch
        {
            XPathTokenKind.LeftBracket => new SequenceType(span, new AnyArrayTest(span), Occurrence.ExactlyOne),
            XPathTokenKind.LeftBrace => new SequenceType(span, new AnyMapTest(span), Occurrence.ExactlyOne),
            _ => null,
        };
        bindings.Add(new VariableBinding(span, temporary, source, declared ?? container));
        if (declared is not null && container is not null)
        {
            // The value coerced to the declared type has to be a single array or map, whatever that type allows.
            var coerced = new VariableReference(span, temporary);
            temporary = NextTemporary(span);
            bindings.Add(new VariableBinding(span, temporary, coerced, container));
        }

        for (var i = 0; i < targets.Count; i++)
        {
            var (name, type, offset) = targets[i];
            var targetSpan = Span(offset);
            var ordinal = (i + 1).ToString(CultureInfo.InvariantCulture);
            var holder = new VariableReference(targetSpan, temporary);
            Expression value;
            if (opener == XPathTokenKind.LeftParen)
            {
                // The last variable takes the rest of the sequence, every other one the single item at its position.
                var function = i == targets.Count - 1 ? "subsequence" : "items-at";
                value = new FunctionCall(
                    targetSpan,
                    new QualifiedName(targetSpan, null, function, FunctionNamespace),
                    [holder, new IntegerLiteral(targetSpan, ordinal)]
                );
            }
            else if (opener == XPathTokenKind.LeftBracket)
            {
                value = new LookupExpression(
                    targetSpan,
                    holder,
                    LookupKeyKind.Integer,
                    null,
                    new IntegerLiteral(targetSpan, ordinal)
                );
            }
            else
            {
                value = new LookupExpression(targetSpan, holder, LookupKeyKind.Name, name.LocalName, null);
            }

            bindings.Add(new VariableBinding(targetSpan, name, value, type));
        }
    }

    private QualifiedName NextTemporary(SourceSpan span) =>
        new(span, null, "destructuring-" + _destructurings++, DestructuringNamespace);

    // [6] QuantifiedExpr
    private QuantifiedExpression ParseQuantified()
    {
        var keyword = Advance();
        var bindings = ParseBindings(XPathTokenKind.In, typed: _extension is ITypesQuantifiedBindings);
        Expect(XPathTokenKind.Satisfies);
        var satisfies = ParseExprSingle();
        return new QuantifiedExpression(
            Span(keyword.Span.Offset),
            keyword.Kind == XPathTokenKind.Some ? Quantifier.Some : Quantifier.Every,
            bindings,
            satisfies
        );
    }

    // [5] SimpleForClause and the binding list of [6]. XPath 4.0 adds "as SequenceType" to every binding (VarNameAndType) and
    // "at $position" to the binding of a for expression (PositionalVar). A typed host has the declaration in every version.
    private List<VariableBinding> ParseBindings(
        XPathTokenKind separator,
        bool allowPosition = false,
        bool single = false,
        bool typed = false
    )
    {
        List<VariableBinding> bindings = [];
        do
        {
            var start = _current.Span.Offset;
            Expect(XPathTokenKind.Dollar);
            var name = ParseVariableName();
            var type = _v40 || typed ? ParseDeclaredType() : null;
            QualifiedName? position = null;
            if (allowPosition && _v40 && Accept(XPathTokenKind.AtKeyword))
            {
                Expect(XPathTokenKind.Dollar);
                position = ParseVariableName();
            }

            Expect(separator);
            var source = ParseExprSingle();
            bindings.Add(new VariableBinding(Span(start), name, source, type, position));
        } while (!single && Accept(XPathTokenKind.Comma));

        return bindings;
    }

    // Before XPath 3.0 the lexer reads "as" after a variable as a name, so it restarts there to read it as in "cast as".
    private SequenceType? ParseDeclaredType()
    {
        if (IsName(_current, "as"))
        {
            _lexer = new XPathLexer(_text, _version, _current.Span.Offset, afterOperand: true);
            _lexer.ExpectTypeKeyword();
            _hasPeeked = false;
            _current = _lexer.Next();
        }

        return Accept(XPathTokenKind.As) ? ParseSequenceType() : null;
    }

    // [7] IfExpr
    private IfExpression ParseIf()
    {
        var start = Advance().Span.Offset;
        Expect(XPathTokenKind.LeftParen);
        var condition = ParseExpr();
        Expect(XPathTokenKind.RightParen);

        // XPath 4.0 (BracedAction ::= EnclosedExpr): if (C) { T } is if (C) then T else ().
        if (_v40 && _current.Kind == XPathTokenKind.LeftBrace)
        {
            var bodyStart = Advance().Span.Offset;
            var body =
                _current.Kind == XPathTokenKind.RightBrace
                    ? new ParenthesizedExpression(Span(bodyStart), null)
                    : ParseExpr();
            Expect(XPathTokenKind.RightBrace);
            return new IfExpression(Span(start), condition, body, new ParenthesizedExpression(Span(bodyStart), null));
        }

        Expect(XPathTokenKind.Then);
        var then = ParseExprSingle();
        Expect(XPathTokenKind.Else);
        var otherwise = ParseExprSingle();
        return new IfExpression(Span(start), condition, then, otherwise);
    }

    // [8] to [15]: or, and, comparison, range, additive, multiplicative, union, intersect and except. The levels are
    // left associative except comparison and range, which allow one operator.
    private Expression ParseBinary(int minimum)
    {
        var start = _current.Span.Offset;
        var left = ParseTypeOperators();
        while (true)
        {
            var level = LevelOf(_current.Kind);
            if (level == 0 || level < minimum)
            {
                return left;
            }

            // XQuery 4.0 reads "<?" as the start of a processing instruction constructor even after an operand.
            if (_current.Kind == XPathTokenKind.Less && StartsProcessingInstruction())
            {
                throw Unexpected();
            }

            var token = Advance();
            var right = ParseBinary(level + 1);
            left = CreateBinary(token.Kind, Span(start), left, right);
            if (level is ComparisonLevel or RangeLevel && LevelOf(_current.Kind) == level)
            {
                throw Unexpected();
            }
        }
    }

    private readonly bool StartsProcessingInstruction()
    {
        var next = _current.Span.Offset + 1;
        return _extension is IReadsProcessingInstructionStart { ReadsProcessingInstructionStart: true }
            && next < Text.Length
            && Text[next] == '?';
    }

    // [16] to [19]: instance of, treat as, (XPath 4.0) coerce as, castable as, cast as; each at most once, in this order.
    private Expression ParseTypeOperators()
    {
        var start = _current.Span.Offset;
        var expression = ParsePipeline();
        if (_current.Kind == XPathTokenKind.Cast)
        {
            _ = Advance();
            Expect(XPathTokenKind.As);
            expression =
                _v40 && IsStructuredCastTarget()
                    ? ParseTypedCast(start, expression, castable: false)
                    : new CastExpression(Span(start), expression, ParseSingleType());
        }

        if (_current.Kind == XPathTokenKind.Castable)
        {
            _ = Advance();
            Expect(XPathTokenKind.As);
            expression =
                _v40 && IsStructuredCastTarget()
                    ? ParseTypedCast(start, expression, castable: true)
                    : new CastableExpression(Span(start), expression, ParseSingleType());
        }

        // XPath 4.0 [CoerceExpr]: the coercion rules applied explicitly; the keyword is a token under V40 only.
        if (_current.Kind == XPathTokenKind.Coerce)
        {
            _ = Advance();
            Expect(XPathTokenKind.As);
            expression = new CoerceExpression(Span(start), expression, ParseSequenceType());
        }

        if (_current.Kind == XPathTokenKind.Treat)
        {
            _ = Advance();
            Expect(XPathTokenKind.As);
            expression = new TreatExpression(Span(start), expression, ParseSequenceType());
        }

        if (_current.Kind == XPathTokenKind.Instance)
        {
            _ = Advance();
            Expect(XPathTokenKind.Of);
            expression = new InstanceOfExpression(Span(start), expression, ParseSequenceType());
        }

        return expression;
    }

    // XPath 4.0 [PipelineExpr]: an arrow expression followed by any number of "-> ArrowExpr"; it binds tighter than the type
    // operators and looser than the arrow. The right operand is evaluated once with the whole left value as the context value.
    private Expression ParsePipeline()
    {
        var start = _current.Span.Offset;
        var expression = ParseArrow();
        while (_v40 && _current.Kind == XPathTokenKind.Pipeline)
        {
            _ = Advance();
            expression = new SimpleMapExpression(Span(start), expression, ParseArrow(), fixedFocus: true);
        }

        return expression;
    }

    // XPath 3.1 [ArrowExpr]: a unary expression followed by any number of "=> target(arguments)"; it binds tighter than
    // the type operators and looser than the unary signs and "!". The chain is a loop, so it is not a recursion; the
    // arguments and a parenthesized target pass through ParseExprSingle.
    private Expression ParseArrow()
    {
        var start = _current.Span.Offset;
        var expression = ParseUnary();
        while (_v31 && _current.Kind is XPathTokenKind.Arrow or XPathTokenKind.MappingArrow)
        {
            var mapping = Advance().Kind == XPathTokenKind.MappingArrow;
            var target = ParseArrowTarget();
            var arguments = ParseArguments();
            var span = Span(start);

            // XPath 4.0: E =!> f(args) is E ! (. => f(args)), the function applied to each item in turn.
            expression = mapping
                ? new SimpleMapExpression(
                    span,
                    expression,
                    new ArrowExpression(span, new ContextItemExpression(span), target, arguments.Items)
                )
                : new ArrowExpression(span, expression, target, arguments.Items);
        }

        return expression;
    }

    // XPath 3.1 [ArrowFunctionSpecifier]: an EQName, a variable reference, or a parenthesized expression; XPath 4.0
    // [RestrictedDynamicCall] adds a function item expression, a map constructor, and an array constructor.
    private SyntaxNode ParseArrowTarget()
    {
        var token = _current;
        switch (token.Kind)
        {
            case XPathTokenKind.Name
            or XPathTokenKind.QName
            or XPathTokenKind.BracedName when _v40 && PeekKind() == XPathTokenKind.Hash:
                return ParseNamedFunctionReference();
            case XPathTokenKind.Function
            or XPathTokenKind.Map
            or XPathTokenKind.Array
            or XPathTokenKind.LeftBrace
            or XPathTokenKind.LeftBracket when _v40:
                return ParsePrimary();
            case XPathTokenKind.Name or XPathTokenKind.QName or XPathTokenKind.BracedName:
                if (token.Kind == XPathTokenKind.Name && IsReservedFunctionName(TextOf(token)))
                {
                    throw Fail(token);
                }

                _ = Advance();
                return CreateName(token);
            case XPathTokenKind.Dollar:
                _ = Advance();
                return new VariableReference(Span(token.Span.Offset), ParseVariableName());
            case XPathTokenKind.LeftParen:
                return ParsePrimary();
            case XPathTokenKind.Function when _v40:
                // XPath 4.0 [RestrictedDynamicCall]: an inline function, a focus function included, is a target too.
                return ParseInlineFunction();
            default:
                throw Unexpected();
        }
    }

    // [20] UnaryExpr
    private Expression ParseUnary()
    {
        if (_current.Kind is not (XPathTokenKind.Plus or XPathTokenKind.Minus))
        {
            return ParseSimpleMap();
        }

        var sign = Advance();
        Enter();
        var operand = ParseUnary();
        _depth--;
        return new UnaryExpression(
            Span(sign.Span.Offset),
            sign.Kind == XPathTokenKind.Plus ? UnaryOperator.Plus : UnaryOperator.Minus,
            operand
        );
    }

    // XPath 3.0 [SimpleMapExpr]: path expressions joined by "!", left associative; it binds tighter than the unary
    // signs and looser than "/" (the lexer reads "!" only in 3.0 mode).
    private Expression ParseSimpleMap()
    {
        var start = _current.Span.Offset;
        var left = ParsePath();
        while (_current.Kind == XPathTokenKind.Bang)
        {
            _ = Advance();
            left = new SimpleMapExpression(Span(start), left, ParsePath());
        }

        return left;
    }

    private static int LevelOf(XPathTokenKind kind) =>
        kind switch
        {
            XPathTokenKind.Or => OrLevel,
            XPathTokenKind.Otherwise => OtherwiseLevel,
            XPathTokenKind.Concat => ConcatLevel,
            XPathTokenKind.And => AndLevel,
            XPathTokenKind.Equal
            or XPathTokenKind.NotEqual
            or XPathTokenKind.Less
            or XPathTokenKind.LessOrEqual
            or XPathTokenKind.Greater
            or XPathTokenKind.GreaterOrEqual
            or XPathTokenKind.Eq
            or XPathTokenKind.Ne
            or XPathTokenKind.Lt
            or XPathTokenKind.Le
            or XPathTokenKind.Gt
            or XPathTokenKind.Ge
            or XPathTokenKind.Is
            or XPathTokenKind.Precedes
            or XPathTokenKind.Follows
            or XPathTokenKind.IsNot
            or XPathTokenKind.PrecedesOrIs
            or XPathTokenKind.FollowsOrIs => ComparisonLevel,
            XPathTokenKind.To => RangeLevel,
            XPathTokenKind.Plus or XPathTokenKind.Minus => AdditiveLevel,
            XPathTokenKind.Star or XPathTokenKind.Div or XPathTokenKind.IDiv or XPathTokenKind.Mod =>
                MultiplicativeLevel,
            XPathTokenKind.Union or XPathTokenKind.Pipe => UnionLevel,
            XPathTokenKind.Intersect or XPathTokenKind.Except => IntersectLevel,
            XPathTokenKind.ButWith => ButWithLevel,
            _ => 0,
        };

    private static Expression CreateBinary(XPathTokenKind kind, SourceSpan span, Expression left, Expression right) =>
        kind switch
        {
            XPathTokenKind.Or => new LogicalExpression(span, LogicalOperator.Or, left, right),
            XPathTokenKind.And => new LogicalExpression(span, LogicalOperator.And, left, right),
            XPathTokenKind.Otherwise => new OtherwiseExpression(span, left, right),
            XPathTokenKind.ButWith => new ButWithExpression(span, left, right),
            XPathTokenKind.Concat => new StringConcatExpression(span, left, right),
            XPathTokenKind.To => new RangeExpression(span, left, right),
            XPathTokenKind.Plus => new ArithmeticExpression(span, ArithmeticOperator.Add, left, right),
            XPathTokenKind.Minus => new ArithmeticExpression(span, ArithmeticOperator.Subtract, left, right),
            XPathTokenKind.Star => new ArithmeticExpression(span, ArithmeticOperator.Multiply, left, right),
            XPathTokenKind.Div => new ArithmeticExpression(span, ArithmeticOperator.Divide, left, right),
            XPathTokenKind.IDiv => new ArithmeticExpression(span, ArithmeticOperator.IntegerDivide, left, right),
            XPathTokenKind.Mod => new ArithmeticExpression(span, ArithmeticOperator.Modulo, left, right),
            XPathTokenKind.Union or XPathTokenKind.Pipe => new SetExpression(span, SetOperator.Union, left, right),
            XPathTokenKind.Intersect => new SetExpression(span, SetOperator.Intersect, left, right),
            XPathTokenKind.Except => new SetExpression(span, SetOperator.Except, left, right),
            _ => new ComparisonExpression(span, ComparisonOf(kind), left, right),
        };

    private static ComparisonOperator ComparisonOf(XPathTokenKind kind) =>
        kind switch
        {
            XPathTokenKind.Equal => ComparisonOperator.GeneralEqual,
            XPathTokenKind.NotEqual => ComparisonOperator.GeneralNotEqual,
            XPathTokenKind.Less => ComparisonOperator.GeneralLessThan,
            XPathTokenKind.LessOrEqual => ComparisonOperator.GeneralLessThanOrEqual,
            XPathTokenKind.Greater => ComparisonOperator.GeneralGreaterThan,
            XPathTokenKind.GreaterOrEqual => ComparisonOperator.GeneralGreaterThanOrEqual,
            XPathTokenKind.Eq => ComparisonOperator.ValueEqual,
            XPathTokenKind.Ne => ComparisonOperator.ValueNotEqual,
            XPathTokenKind.Lt => ComparisonOperator.ValueLessThan,
            XPathTokenKind.Le => ComparisonOperator.ValueLessThanOrEqual,
            XPathTokenKind.Gt => ComparisonOperator.ValueGreaterThan,
            XPathTokenKind.Ge => ComparisonOperator.ValueGreaterThanOrEqual,
            XPathTokenKind.Is => ComparisonOperator.NodeIs,
            XPathTokenKind.Precedes => ComparisonOperator.NodePrecedes,
            XPathTokenKind.IsNot => ComparisonOperator.NodeIsNot,
            XPathTokenKind.PrecedesOrIs => ComparisonOperator.NodePrecedesOrIs,
            XPathTokenKind.FollowsOrIs => ComparisonOperator.NodeFollowsOrIs,
            _ => ComparisonOperator.NodeFollows,
        };

    // Consumes the current token and reads the next one.
    internal XPathToken Advance()
    {
        var token = _current;
        _lastEnd = token.Span.End;
        if (_hasPeeked)
        {
            _current = _peeked;
            _lexer = _peekedLexer;
            _hasPeeked = false;
        }
        else
        {
            _current = _lexer.Next();
        }

        return token;
    }

    private bool Accept(XPathTokenKind kind)
    {
        if (_current.Kind != kind)
        {
            return false;
        }

        _ = Advance();
        return true;
    }

    internal void Expect(XPathTokenKind kind)
    {
        if (!Accept(kind))
        {
            throw Unexpected();
        }
    }

    // The kind of the token after the current one, without consuming anything.
    // The token and the advanced lexer are cached so Advance reuses them instead of lexing the token again.
    private XPathTokenKind PeekKind()
    {
        if (!_hasPeeked)
        {
            _peekedLexer = _lexer;
            _peeked = _peekedLexer.Next();
            _hasPeeked = true;
        }

        return _peeked.Kind;
    }

    private readonly SourceSpan Span(int start) => new(start, _lastEnd - start);

    internal readonly ReadOnlySpan<char> TextOf(XPathToken token) => _text.Slice(token.Span.Offset, token.Span.Length);

    // Each nesting construct passes through here; the bound turns hostile input into a diagnostic. A configured bound that is deeper than
    // the stack allows (#1855) ends in the same diagnostic instead of a stack overflow.
    private void Enter()
    {
        if (++_depth > _maxNestingDepth || !HasStack())
        {
            throw Unexpected();
        }
    }

    private static bool HasStack()
    {
        try
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return true;
        }
        catch (InsufficientExecutionStackException)
        {
            return false;
        }
    }

    private readonly XPathException Unexpected() => Fail(_current);

    private static XPathException Fail(XPathToken token) => Fail(token.Span);

    private static XPathException Fail(SourceSpan span) =>
        XPathErrors.Exception(XPathErrorCodes.XPST0003, span.Offset, span.Length);
}
