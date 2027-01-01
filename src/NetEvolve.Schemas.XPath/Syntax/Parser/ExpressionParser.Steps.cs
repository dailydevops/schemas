namespace NetEvolve.Schemas.XPath.Syntax.Parser;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Paths, steps, predicates, and primary expressions: productions [21] to [41] and [42] to [48].</summary>
internal ref partial struct ExpressionParser
{
    // [21] PathExpr: a leading "/" followed by a token that cannot start a step is the root alone (the leading lone
    // slash constraint); the lexer already reads "*" and the operator keywords after "/" as a name test.
    private Expression ParsePath()
    {
        var start = _current.Span.Offset;
        switch (_current.Kind)
        {
            case XPathTokenKind.Slash:
                _ = Advance();
                var rootedStart = Mark();

                // A host that reads `<` as the start of a constructor (XQuery 1.0, A.3.1, the leading lone slash): behind the slash it starts a step,
                // and the host handler or the parser rejects what is no constructor, so `/ < 5` is XPST0003. Under 4.0 the tokenization is revised
                // (qt4cg issue 1321): `<` starts a step only where a direct element constructor begins (`/<a/>`); otherwise the slash stands alone
                // and `<` is the comparison operator (`/<a div 3`).
                if (
                    StartsStep(_current.Kind)
                    || (
                        _extension is not null
                        && _current.Kind == XPathTokenKind.Less
                        && (!_v40 || BeginsDirectElement(_text, _current.Span.Offset))
                    )
                )
                {
                    ParseRelativeSteps();
                }

                return new PathExpression(Span(start), PathRoot.Root, Take(rootedStart));
            case XPathTokenKind.SlashSlash:
                _ = Advance();
                var descStart = Mark();
                ParseRelativeSteps();
                return new PathExpression(Span(start), PathRoot.RootDescendants, Take(descStart));
            default:
                var first = ParseStep();
                if (_current.Kind is not (XPathTokenKind.Slash or XPathTokenKind.SlashSlash))
                {
                    return first;
                }

                var stepsStart = Mark();
                Push(first);
                ParseStepsAfterFirst();
                return new PathExpression(Span(start), PathRoot.Relative, Take(stepsStart));
        }
    }

    // [22] RelativePathExpr
    private void ParseRelativeSteps()
    {
        Push(ParseStep());
        ParseStepsAfterFirst();
    }

    // A "//" between steps is the step descendant-or-self::node() followed by the next step.
    private void ParseStepsAfterFirst()
    {
        while (_current.Kind is XPathTokenKind.Slash or XPathTokenKind.SlashSlash)
        {
            var separator = Advance();
            if (separator.Kind == XPathTokenKind.SlashSlash)
            {
                Push(new AxisStep(separator.Span, Axis.DescendantOrSelf, new AnyKindTest(separator.Span), []));
            }

            // A record test is a type, not a step: the obsolete "$a/record(k)" form is a syntax error (XPath 4.0).
            if (
                _v40
                && _current.Kind == XPathTokenKind.Name
                && IsName(_current, "record")
                && PeekKind() == XPathTokenKind.LeftParen
            )
            {
                throw Unexpected();
            }

            Push(ParseStep());
        }
    }

    // Whether the text at the offset of a "<" begins a direct element constructor: a name directly after the "<", then attributes
    // (name, "=", a quoted value), and the end of the start tag, ">" or "/>". Whitespace after the "<" or a name followed by anything else
    // (`< a`, `<a div 3`, `<a * 3`, `<9`) is a comparison.
    private static bool BeginsDirectElement(ReadOnlySpan<char> text, int offset)
    {
        var i = offset + 1;
        if (!SkipName(text, ref i))
        {
            return false;
        }

        while (true)
        {
            var spaced = false;
            while (i < text.Length && char.IsWhiteSpace(text[i]))
            {
                i++;
                spaced = true;
            }

            if (i >= text.Length)
            {
                return false;
            }

            if (text[i] == '>' || (text[i] == '/' && i + 1 < text.Length && text[i + 1] == '>'))
            {
                return true;
            }

            if (!spaced || !SkipName(text, ref i))
            {
                return false;
            }

            while (i < text.Length && char.IsWhiteSpace(text[i]))
            {
                i++;
            }

            if (i >= text.Length || text[i] != '=')
            {
                return false;
            }

            i++;
            while (i < text.Length && char.IsWhiteSpace(text[i]))
            {
                i++;
            }

            if (i >= text.Length || (text[i] != '"' && text[i] != '\''))
            {
                return false;
            }

            var close = text.Slice(i + 1).IndexOf(text[i]);
            if (close < 0)
            {
                return false;
            }

            i += close + 2;
        }
    }

    private static bool SkipName(ReadOnlySpan<char> text, ref int index)
    {
        var i = index;
        if (i >= text.Length || !(char.IsLetter(text[i]) || text[i] == '_'))
        {
            return false;
        }

        while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] is '_' or '-' or '.' or ':'))
        {
            i++;
        }

        index = i;
        return true;
    }

    private static bool StartsStep(XPathTokenKind kind) =>
        kind
            is XPathTokenKind.IntegerLiteral
                or XPathTokenKind.DecimalLiteral
                or XPathTokenKind.DoubleLiteral
                or XPathTokenKind.StringLiteral
                or XPathTokenKind.Backtick
                or XPathTokenKind.Name
                or XPathTokenKind.QName
                or XPathTokenKind.BracedName
                or XPathTokenKind.Function
                or XPathTokenKind.Wildcard
                or XPathTokenKind.PrefixWildcard
                or XPathTokenKind.LocalWildcard
                or XPathTokenKind.BracedWildcard
                or XPathTokenKind.Dollar
                or XPathTokenKind.LeftParen
                or XPathTokenKind.Dot
                or XPathTokenKind.DotDot
                or XPathTokenKind.At
                or XPathTokenKind.Map
                or XPathTokenKind.Array
                or XPathTokenKind.LeftBracket
                or XPathTokenKind.Question;

    // [23] StepExpr, [24] AxisStep: an abbreviated or explicit axis step, or a filter expression.
    private Expression ParseStep()
    {
        var start = _current.Span.Offset;
        if (AtAnnotation)
        {
            return ParseFilter(start, ParseAnnotatedInlineFunction());
        }

        if (_extension is not null && _extension.TryParsePrimary(ref this, out var hosted))
        {
            return ParseFilter(start, hosted!);
        }

        if (_v40 && _current.Kind == XPathTokenKind.Name && TryParseComputedConstructor(out var computed))
        {
            return ParseFilter(start, computed!);
        }

        switch (_current.Kind)
        {
            case XPathTokenKind.DotDot:
                var dots = Advance();
                var dotPredicates = ParsePredicates();
                return new AxisStep(Span(start), Axis.Parent, new AnyKindTest(dots.Span), dotPredicates);
            case XPathTokenKind.At:
                _ = Advance();
                return CreateAxisStep(start, Axis.Attribute, ParseAxisNodeTest());
            case XPathTokenKind.Name or XPathTokenKind.QName or XPathTokenKind.BracedName:
                var next = PeekKind();
                if (next == XPathTokenKind.Hash)
                {
                    return ParseFilter(start, ParseNamedFunctionReference());
                }

                if (_current.Kind == XPathTokenKind.Name && next == XPathTokenKind.ColonColon)
                {
                    var axis = ParseAxisName();
                    return CreateAxisStep(start, axis, ParseAxisNodeTest());
                }

                if (next == XPathTokenKind.LeftParen && !IsKindTestName(_current))
                {
                    return ParseFilter(start, ParseFunctionCall());
                }

                var test = ParseNodeTest();
                return CreateAxisStep(start, DefaultAxis(test), test);
            case XPathTokenKind.Wildcard
            or XPathTokenKind.PrefixWildcard
            or XPathTokenKind.LocalWildcard
            or XPathTokenKind.BracedWildcard:
                return CreateAxisStep(start, Axis.Child, ParseNodeTest());
            default:
                return ParseFilter(start, ParsePrimaryCore());
        }
    }

    private AxisStep CreateAxisStep(int start, Axis axis, NodeTest test)
    {
        var predicates = ParsePredicates();
        return new AxisStep(Span(start), axis, test, predicates);
    }

    private readonly bool RejectsNamespaceAxis => _extension is IRejectsNamespaceAxis { RejectsNamespaceAxis: true };

    // The default axis is child, except for an attribute test, which selects attributes, and for namespace-node(), which
    // selects from the namespace axis (XPath 3.0, section 3.3.5); a host without that axis reports XQST0134.
    private readonly Axis DefaultAxis(NodeTest test) =>
        test switch
        {
            AttributeTest or SchemaAttributeTest => Axis.Attribute,
            NamespaceNodeTest when RejectsNamespaceAxis => throw XPathErrors.Exception(
                XPathErrorCodes.XQST0134,
                test.Location.Offset,
                test.Location.Length
            ),
            NamespaceNodeTest => Axis.Namespace,
            _ => Axis.Child,
        };

    // [25] ForwardAxis and [29] ReverseAxis: the axis name and "::".
    private Axis ParseAxisName()
    {
        var axis = TextOf(_current) switch
        {
            "child" => Axis.Child,
            "descendant" => Axis.Descendant,
            "attribute" => Axis.Attribute,
            "self" => Axis.Self,
            "descendant-or-self" => Axis.DescendantOrSelf,
            "following-sibling" => Axis.FollowingSibling,
            "following" => Axis.Following,
            "namespace" when !RejectsNamespaceAxis => Axis.Namespace,
            "parent" => Axis.Parent,
            "ancestor" => Axis.Ancestor,
            "preceding-sibling" => Axis.PrecedingSibling,
            "preceding" => Axis.Preceding,
            "ancestor-or-self" => Axis.AncestorOrSelf,
            "following-or-self" when _v40 => Axis.FollowingOrSelf,
            "following-sibling-or-self" when _v40 => Axis.FollowingSiblingOrSelf,
            "preceding-or-self" when _v40 => Axis.PrecedingOrSelf,
            "preceding-sibling-or-self" when _v40 => Axis.PrecedingSiblingOrSelf,
            "item" when _v40 => Axis.Item,
            _ => throw Unexpected(),
        };
        _ = Advance();
        Expect(XPathTokenKind.ColonColon);
        return axis;
    }

    // XPath 4.0 [NodeTest] after an explicit axis or "@": a UnionNodeTest "(" SimpleNodeTest ("|" SimpleNodeTest)* ")", a
    // DynamicNodeTest (an enclosed expression), or a SimpleNodeTest. Without an axis only a SimpleNodeTest can start a step.
    private NodeTest ParseAxisNodeTest()
    {
        if (!_v40)
        {
            return ParseNodeTest();
        }

        var start = _current.Span.Offset;
        if (Accept(XPathTokenKind.LeftParen))
        {
            List<NodeTest> alternatives = [ParseNodeTest()];
            while (Accept(XPathTokenKind.Pipe))
            {
                alternatives.Add(ParseNodeTest());
            }

            Expect(XPathTokenKind.RightParen);
            return new UnionNodeTest(Span(start), alternatives);
        }

        if (Accept(XPathTokenKind.LeftBrace))
        {
            var content = _current.Kind == XPathTokenKind.RightBrace ? null : ParseExpr();
            Expect(XPathTokenKind.RightBrace);
            return new DynamicNodeTest(Span(start), content);
        }

        return ParseNodeTest();
    }

    // [31] NodeTest, [32] NameTest, [33] WildcardNode
    private NodeTest ParseNodeTest()
    {
        var token = _current;
        switch (token.Kind)
        {
            case XPathTokenKind.Wildcard:
                _ = Advance();
                return new NameTest(token.Span, NameTestKind.AnyName, null, null);
            case XPathTokenKind.PrefixWildcard:
                _ = Advance();
                return new NameTest(
                    token.Span,
                    NameTestKind.AnyLocalName,
                    NameCache.Intern(_text.Slice(token.Span.Offset, token.Span.Length - 2)),
                    null
                );
            case XPathTokenKind.LocalWildcard:
                _ = Advance();
                return new NameTest(
                    token.Span,
                    NameTestKind.AnyNamespace,
                    null,
                    NameCache.Intern(_text.Slice(token.Span.Offset + 2, token.Span.Length - 2))
                );
            case XPathTokenKind.BracedWildcard:
                _ = Advance();
                var braced = TextOf(token);
                return new NameTest(
                    token.Span,
                    NameTestKind.AnyLocalName,
                    null,
                    null,
                    BracedUri(braced.Slice(2, braced.Length - 4), token.Span.Offset + 2)
                );
            case XPathTokenKind.Name or XPathTokenKind.QName or XPathTokenKind.BracedName:
                if (_v40 && PeekKind() == XPathTokenKind.LeftParen && IsName(token, "jnode"))
                {
                    var jnode = ParseJNodeType();
                    return new JNodeKindTest(jnode.Location, jnode);
                }

                if (PeekKind() == XPathTokenKind.LeftParen && IsKindTestName(token))
                {
                    return ParseKindTest();
                }

                _ = Advance();
                return CreateNameTest(token);
            default:
                throw Unexpected();
        }
    }

    // [38] PredicateList, [39] Predicate
    private OwnedList<Expression> ParsePredicates()
    {
        if (_current.Kind != XPathTokenKind.LeftBracket)
        {
            return new OwnedList<Expression>(Array.Empty<Expression>());
        }

        var start = Mark();
        while (Accept(XPathTokenKind.LeftBracket))
        {
            Push(ParseExpr());
            Expect(XPathTokenKind.RightBracket);
        }

        return Take(start);
    }

    // [36] FilterExpr; in 3.0 [PostfixExpr]: predicates and argument lists (dynamic function calls) in any order.
    private Expression ParseFilter(int start, Expression primary)
    {
        var expression = primary;
        while (true)
        {
            if (_current.Kind == XPathTokenKind.LeftBracket)
            {
                expression = new FilterExpression(Span(start), expression, ParsePredicates().Items);
            }
            else if (_v30 && _current.Kind == XPathTokenKind.LeftParen)
            {
                expression = new DynamicFunctionCall(Span(start), expression, ParseArguments().Items);
            }
            else if (_v31 && _current.Kind == XPathTokenKind.Question)
            {
                expression = ParseLookup(start, expression);
            }
            else if (_v40 && _current.Kind == XPathTokenKind.MethodArrow)
            {
                expression = ParseMethodCall(start, expression);
            }
            else
            {
                return expression;
            }
        }
    }

    // XPath 4.0 [MethodCall]: PostfixExpr "=?>" NCName MethodArgumentList. M =?> f(args) is
    // for $m in M return $m?f($m, args): each map of the operand is called and passed as the first argument, and the
    // results are concatenated. The variable name is not an NCName, so no variable of the query can clash with it.
    private ForExpression ParseMethodCall(int start, Expression operand)
    {
        _ = Advance();
        var nameToken = _current;
        if (nameToken.Kind != XPathTokenKind.Name)
        {
            throw Unexpected();
        }

        _ = Advance();
        var span = Span(start);
        var variable = new QualifiedName(span, null, MethodCallVariable);
        var lookup = new LookupExpression(
            span,
            new VariableReference(span, variable),
            LookupKeyKind.Name,
            TextOf(nameToken).ToString(),
            null
        );
        var arguments = new List<Expression> { new VariableReference(span, variable) };
        foreach (var argument in ParseArguments().Items)
        {
            // The method argument list is a list of ExprSingle: no keyword argument and no placeholder.
            if (argument is KeywordArgument or ArgumentPlaceholder)
            {
                throw XPathErrors.Exception(
                    XPathErrorCodes.XPST0003,
                    argument.Location.Offset,
                    argument.Location.Length
                );
            }

            arguments.Add(argument);
        }

        var call = new DynamicFunctionCall(Span(start), lookup, arguments);
        return new ForExpression(Span(start), [new VariableBinding(span, variable, operand)], call);
    }

    private const string MethodCallVariable = "=?>";

    // XPath 4.0 allows a hexadecimal or binary integer literal where an IntegerLiteral stands for a number, but the arity of a
    // named function reference is written in decimal digits.
    private static bool IsRadixLiteral(ReadOnlySpan<char> text) =>
        text.Length > 1 && text[0] == '0' && (text[1] | 0x20) is 'x' or 'b';

    // XPath 3.0 [NamedFunctionRef]: an EQName, "#", and the arity; a reserved function name is not allowed.
    private NamedFunctionReference ParseNamedFunctionReference()
    {
        var nameToken = _current;
        if (nameToken.Kind == XPathTokenKind.Name && IsReservedFunctionName(TextOf(nameToken)))
        {
            throw Fail(nameToken);
        }

        _ = Advance();
        var name = CreateName(nameToken);
        Expect(XPathTokenKind.Hash);
        var arity = _current;
        if (arity.Kind != XPathTokenKind.IntegerLiteral || IsRadixLiteral(TextOf(arity)))
        {
            throw Unexpected();
        }

        // An integer literal that does not fit the supported arity range (int.MaxValue) is FOAR0002, not a syntax error.
        if (
            !int.TryParse(
                NumericLiteralText.Integer(TextOf(arity)),
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out var value
            )
        )
        {
            throw NetEvolve.Schemas.XPath.Errors.XPathErrors.Exception(
                NetEvolve.Schemas.XPath.Errors.XPathErrorCodes.FOAR0002,
                arity.Span.Offset,
                arity.Span.Length
            );
        }

        _ = Advance();
        return new NamedFunctionReference(Span(nameToken.Span.Offset), name, value);
    }

    // XPath 4.0 [QNameLiteral] and [MarkedNCName]: "#" and an EQName; white space and comments may lie between them. The
    // prefix of a prefixed name is resolved when the expression is lowered, the prefix of a Q{uri}prefix:local name never.
    private QNameLiteral ParseQNameLiteral()
    {
        var hash = Advance();
        var nameToken = _current;
        if (nameToken.Kind is not (XPathTokenKind.Name or XPathTokenKind.QName or XPathTokenKind.BracedName))
        {
            throw Unexpected();
        }

        _ = Advance();
        return new QNameLiteral(Span(hash.Span.Offset), CreateName(nameToken, BracedPrefix.Keep));
    }

    // XPath 3.1 [Lookup] and [UnaryLookup]: "?" and a key specifier, which is a name, an integer, "*", or a
    // parenthesized expression; XPath 4.0 adds literals, ".", and variable references. The lexer reads the name after the "?" as a plain name, so "?div" is not an operator.
    private LookupExpression ParseLookup(int start, Expression? operand)
    {
        _ = Advance();
        var token = _current;
        switch (token.Kind)
        {
            case XPathTokenKind.Name:
                _ = Advance();
                // XPath 4.0 reads "a:b" as one QName token, which no key specifier allows; the rule of 3.1 reads the name "a" only.
                if (_v40 && ContinuesAsQName(token))
                {
                    throw Unexpected();
                }

                return new LookupExpression(Span(start), operand, LookupKeyKind.Name, TextOf(token).ToString(), null);
            case XPathTokenKind.IntegerLiteral:
                _ = Advance();
                return new LookupExpression(
                    Span(start),
                    operand,
                    LookupKeyKind.Integer,
                    null,
                    new IntegerLiteral(token.Span, NumericLiteralText.Integer(TextOf(token)))
                );
            case XPathTokenKind.Wildcard:
                _ = Advance();
                return new LookupExpression(Span(start), operand, LookupKeyKind.Wildcard, null, null);
            case XPathTokenKind.LeftParen:
                return new LookupExpression(Span(start), operand, LookupKeyKind.Expression, null, ParsePrimary());
            // XPath 4.0 [KeySpecifier]: a literal (including a QName literal), the context value reference ".", or a variable reference.
            case XPathTokenKind.StringLiteral
            or XPathTokenKind.DecimalLiteral
            or XPathTokenKind.DoubleLiteral
            or XPathTokenKind.Dot
            or XPathTokenKind.Dollar
            or XPathTokenKind.Hash when _v40:
                return new LookupExpression(Span(start), operand, LookupKeyKind.Expression, null, ParsePrimaryCore());
            default:
                throw Unexpected();
        }
    }

    // Whether the current token is a colon that is directly followed by a name, with no space on either side of it after the name
    // "name": "name:local" is one QName token in XPath 4.0.
    private bool ContinuesAsQName(XPathToken name) =>
        _current.Kind == XPathTokenKind.Colon
        && _current.Span.Offset == name.Span.Offset + name.Span.Length
        && PeekKind() == XPathTokenKind.Name
        && _peeked.Span.Offset == _current.Span.Offset + _current.Span.Length;

    // XPath 3.1 [MapConstructor]: map { key : value, ... }; the keys and values are ExprSingle, so they enter the depth
    // bound through ParseExprSingle.
    // XPath 4.0 makes the "map" keyword optional ("{ k : v }") and lets an entry be a single ExprSingle without the colon: the
    // shorthand "{ $a }" stands for "{ 'a' : $a }". The shorthand is resolved here, so the tree keeps its key and value form. Any other
    // single expression is an entry that delivers the maps to merge ("map{ b:b }" is a path of one name test, a type error when it is no map).
    private MapConstructor ParseMapConstructor(bool bare = false)
    {
        var start = bare ? _current.Span.Offset : Advance().Span.Offset;
        Expect(XPathTokenKind.LeftBrace);
        List<MapEntry> entries = [];
        if (_current.Kind != XPathTokenKind.RightBrace)
        {
            do
            {
                var entryStart = _current.Span.Offset;
                var key = ParseExprSingle();
                if (_v40 && _current.Kind != XPathTokenKind.Colon)
                {
                    entries.Add(ShorthandEntry(entryStart, key));
                    continue;
                }

                Expect(XPathTokenKind.Colon);
                entries.Add(new MapEntry(Span(entryStart), key, ParseExprSingle()));
            } while (Accept(XPathTokenKind.Comma));
        }

        Expect(XPathTokenKind.RightBrace);
        return new MapConstructor(Span(start), entries);
    }

    // An entry without a colon is the shorthand of a variable reference, or an expression of maps and JNodes whose entries join the map.
    private MapEntry ShorthandEntry(int entryStart, Expression expression)
    {
        var span = Span(entryStart);
        if (expression is not VariableReference variable)
        {
            return new MapEntry(span, expression);
        }

        return new MapEntry(span, new StringLiteral(expression.Location, variable.Name.LocalName), expression);
    }

    // XPath 3.1 [SquareArrayConstructor]: [ member, ... ] with ExprSingle members.
    private SquareArrayConstructor ParseSquareArray()
    {
        var start = Advance().Span.Offset;
        List<Expression> members = [];
        if (!Accept(XPathTokenKind.RightBracket))
        {
            do
            {
                members.Add(ParseExprSingle());
            } while (Accept(XPathTokenKind.Comma));

            Expect(XPathTokenKind.RightBracket);
        }

        return new SquareArrayConstructor(Span(start), members);
    }

    // XPath 3.1 [CurlyArrayConstructor]: array { expr? }
    private CurlyArrayConstructor ParseCurlyArray()
    {
        var start = Advance().Span.Offset;
        Expect(XPathTokenKind.LeftBrace);
        var content = _current.Kind == XPathTokenKind.RightBrace ? null : ParseExpr();
        Expect(XPathTokenKind.RightBrace);
        return new CurlyArrayConstructor(Span(start), content);
    }

    // XPath 3.0 [InlineFunctionExpr]: function($a as type, ...) as type { expr }; the body may be empty from 3.1 on.
    private InlineFunctionExpression ParseInlineFunction(IReadOnlyList<Annotation>? annotations = null)
    {
        var start = Advance().Span.Offset;
        if (_v40 && _current.Kind == XPathTokenKind.LeftBrace)
        {
            return ParseFocusFunction(start, annotations);
        }

        Expect(XPathTokenKind.LeftParen);
        List<FunctionParameter> parameters = [];
        Dictionary<string, int> written = new(StringComparer.Ordinal);
        if (_current.Kind != XPathTokenKind.RightParen)
        {
            do
            {
                var parameterStart = _current.Span.Offset;
                Expect(XPathTokenKind.Dollar);
                var spelled = TextOf(_current).ToString();
                if (!written.ContainsKey(spelled))
                {
                    written.Add(spelled, written.Count);
                }

                var name = ParseVariableName();
                var type = Accept(XPathTokenKind.As) ? ParseSequenceType() : null;
                parameters.Add(new FunctionParameter(Span(parameterStart), name, type));
            } while (Accept(XPathTokenKind.Comma));
        }

        Expect(XPathTokenKind.RightParen);
        var returnType = Accept(XPathTokenKind.As) ? ParseSequenceType() : null;
        var bodyStart = _current.Span.Offset;
        Expect(XPathTokenKind.LeftBrace);

        // XPath 3.1 (EnclosedExpr ::= "{" Expr? "}"): an empty body is the empty sequence, which XPath 3.0 does not allow.
        var body =
            _v31 && _current.Kind == XPathTokenKind.RightBrace
                ? new ParenthesizedExpression(Span(bodyStart), null)
                : ParseExpr();
        Expect(XPathTokenKind.RightBrace);
        var inlineSpan = Span(start);
        return new InlineFunctionExpression(
            inlineSpan,
            parameters,
            returnType,
            body,
            TokenForm(inlineSpan, written),
            annotations
        );
    }

    // The token sequence of a source range, one separator after every token, so that two inline functions that differ only in white space or
    // comments have the same form (Data Model 4.0, function equivalence: "defined using the same sequence of lexical tokens").
    // The name of a parameter is replaced by its position wherever it is written, so that two functions that only name their parameters
    // differently have the same form. Every written occurrence takes the same position, which renames a variable of the body that
    // shares the name with a parameter as one unit, so no two bindings of the form fall together that differ in the function.
    private readonly string TokenForm(SourceSpan span, Dictionary<string, int>? parameters = null)
    {
        var lexer = new XPathLexer(_text, _version, span.Offset);
        var form = new StringBuilder();
        var afterDollar = false;
        while (true)
        {
            var token = lexer.Next();
            if (token.Kind == XPathTokenKind.EndOfInput || token.Span.Offset >= span.Offset + span.Length)
            {
                return form.ToString();
            }

            var text = _text.Slice(token.Span.Offset, token.Span.Length).ToString();
            var index =
                afterDollar && parameters is not null && parameters.TryGetValue(text, out var position) ? position : -1;
            afterDollar = token.Kind == XPathTokenKind.Dollar;
            _ =
                index < 0
                    ? form.Append(text).Append('\u0001')
                    : form.Append('\u0002').Append(index.ToString(CultureInfo.InvariantCulture)).Append('\u0001');
        }
    }

    // XPath 4.0 focus function: function { E } is function($Z as item()*) as item()* { $Z -> (E) }, with $Z a name nobody can write.
    private InlineFunctionExpression ParseFocusFunction(int start, IReadOnlyList<Annotation>? annotations)
    {
        var bodyStart = _current.Span.Offset;
        _ = Advance();
        var body = _current.Kind == XPathTokenKind.RightBrace ? null : ParseExpr();
        Expect(XPathTokenKind.RightBrace);
        var span = Span(start);
        var name = new QualifiedName(span, null, "focus argument");
        Expression mapped = body is null
            ? new ParenthesizedExpression(Span(bodyStart), null)
            : new SimpleMapExpression(span, new VariableReference(span, name), body, fixedFocus: true);
        var parameter = new FunctionParameter(
            span,
            name,
            new SequenceType(span, new AnyItemType(span), Occurrence.ZeroOrMore)
        );
        return new InlineFunctionExpression(span, [parameter], null, mapped, TokenForm(span), annotations);
    }

    // [48] ArgumentList; in 3.0 an argument may be the placeholder "?".
    private OwnedList<Expression> ParseArguments(bool staticCall = false)
    {
        Expect(XPathTokenKind.LeftParen);
        if (_current.Kind == XPathTokenKind.RightParen)
        {
            _ = Advance();
            return new OwnedList<Expression>(Array.Empty<Expression>());
        }

        var start = Mark();
        List<(string?, string?, string)>? keywords = null;
        do
        {
            var argument = ParseArgument();

            // XPath 4.0: keyword arguments come last (a syntax error), and a name is used once (no function takes the call, XPST0017). Two names
            // that only expand to the same one are found at lowering, where the prefixes are known.
            if (argument is KeywordArgument keyword)
            {
                keywords ??= [];
                var written = (keyword.Name.Prefix, keyword.Name.NamespaceUri, keyword.Name.LocalName);
                if (keywords.Contains(written))
                {
                    throw XPathErrors.Exception(
                        staticCall ? XPathErrorCodes.XPST0017 : XPathErrorCodes.XPST0003,
                        keyword.Location.Offset,
                        keyword.Location.Length
                    );
                }

                keywords.Add(written);
            }
            else if (keywords is not null)
            {
                throw XPathErrors.Exception(
                    XPathErrorCodes.XPST0003,
                    argument.Location.Offset,
                    argument.Location.Length
                );
            }

            Push(argument);
        } while (Accept(XPathTokenKind.Comma));

        Expect(XPathTokenKind.RightParen);
        return Take(start);
    }

    private Expression ParseArgument()
    {
        // XPath 4.0 [KeywordArgument]: an EQName, ":=", and an expression.
        if (
            _v40
            && _current.Kind is XPathTokenKind.Name or XPathTokenKind.QName or XPathTokenKind.BracedName
            && PeekKind() == XPathTokenKind.ColonEqual
        )
        {
            var nameToken = Advance();
            _ = Advance();
            // The value of a keyword argument is an Argument, so it may be the placeholder as well.
            return new KeywordArgument(
                Span(nameToken.Span.Offset),
                CreateName(nameToken),
                TryParsePlaceholder() ?? ParseExprSingle()
            );
        }

        return TryParsePlaceholder() ?? ParseExprSingle();
    }

    private ArgumentPlaceholder? TryParsePlaceholder() =>
        _v30
        && _current.Kind == XPathTokenKind.Question
        && PeekKind() is XPathTokenKind.Comma or XPathTokenKind.RightParen
            ? new ArgumentPlaceholder(Advance().Span)
            : null;

    // [40] PrimaryExpr
    private Expression ParsePrimary() =>
        _extension is not null && _extension.TryParsePrimary(ref this, out var hosted) ? hosted! : ParsePrimaryCore();

    // XQuery 3.0 [InlineFunctionExpr]: the annotations come first, and only a function follows them.
    private InlineFunctionExpression ParseAnnotatedInlineFunction()
    {
        var annotations = ParseAnnotations();
        return _current.Kind == XPathTokenKind.Function ? ParseInlineFunction(annotations) : throw Unexpected();
    }

    private Expression ParsePrimaryCore()
    {
        var token = _current;
        switch (token.Kind)
        {
            case XPathTokenKind.IntegerLiteral:
                _ = Advance();
                return new IntegerLiteral(token.Span, NumericLiteralText.Integer(TextOf(token)));
            case XPathTokenKind.DecimalLiteral:
                _ = Advance();
                return new DecimalLiteral(token.Span, NumericLiteralText.Plain(TextOf(token)));
            case XPathTokenKind.DoubleLiteral:
                _ = Advance();
                return new DoubleLiteral(token.Span, NumericLiteralText.Plain(TextOf(token)));
            case XPathTokenKind.StringLiteral:
                _ = Advance();
                return new StringLiteral(token.Span, UnquoteString(token));
            case XPathTokenKind.Backtick when _v40:
                return ParseStringTemplate();
            case XPathTokenKind.Hash when _v40:
                return ParseQNameLiteral();
            case XPathTokenKind.Dollar:
                _ = Advance();
                var variable = ParseVariableName();
                return new VariableReference(Span(token.Span.Offset), variable);
            case XPathTokenKind.Function:
                return ParseInlineFunction();
            case XPathTokenKind.Map when _v31:
                return ParseMapConstructor();
            case XPathTokenKind.LeftBrace when _v40:
                return ParseMapConstructor(bare: true);
            case XPathTokenKind.Array when _v31:
                return ParseCurlyArray();
            case XPathTokenKind.LeftBracket when _v31:
                return ParseSquareArray();
            case XPathTokenKind.Question when _v31:
                return ParseLookup(token.Span.Offset, null);
            case XPathTokenKind.Dot:
                _ = Advance();
                return new ContextItemExpression(token.Span);
            case XPathTokenKind.LeftParen:
                _ = Advance();
                if (Accept(XPathTokenKind.RightParen))
                {
                    return new ParenthesizedExpression(Span(token.Span.Offset), null);
                }

                var inner = ParseExpr();
                Expect(XPathTokenKind.RightParen);
                return new ParenthesizedExpression(Span(token.Span.Offset), inner);
            default:
                throw Unexpected();
        }
    }

    // XPath 4.0 [ComputedConstructor]: "document", "element", "attribute", "namespace", "text", "comment", and
    // "processing-instruction" are names everywhere else, so the keyword starts a constructor only when a brace, or a name and a brace,
    // follows it; no other XPath expression has that shape. The name after the keyword is read with the lexer restarted behind the keyword, so
    // that a name such as "div" or "return" is a name and not an operator. The decision is taken on a copy of the parser.
    private bool TryParseComputedConstructor(out Expression? constructor)
    {
        constructor = null;
        if (!TryComputedKind(TextOf(_current), out var kind))
        {
            return false;
        }

        var named =
            kind
            is ComputedNodeKind.Element
                or ComputedNodeKind.Attribute
                or ComputedNodeKind.Namespace
                or ComputedNodeKind.ProcessingInstruction;
        var start = _current.Span.Offset;
        var keywordEnd = _current.Span.End;
        var probe = this;
        probe.ResumeAt(keywordEnd);
        if (named && probe._current.Kind != XPathTokenKind.LeftBrace)
        {
            if (probe._current.Kind == XPathTokenKind.Hash)
            {
                _ = probe.Advance();
            }

            if (!probe.IsConstructorName(kind))
            {
                return false;
            }

            _ = probe.Advance();
        }

        if (probe._current.Kind != XPathTokenKind.LeftBrace)
        {
            return false;
        }

        ResumeAt(keywordEnd);
        QualifiedName? literal = null;
        Expression? nameExpression = null;
        if (named)
        {
            if (_current.Kind == XPathTokenKind.LeftBrace)
            {
                _ = Advance();
                nameExpression = ParseExpr();
                Expect(XPathTokenKind.RightBrace);
            }
            else if (_current.Kind == XPathTokenKind.Hash)
            {
                nameExpression = ParseQNameLiteral();
            }
            else
            {
                literal = CreateName(_current);
                _ = Advance();
            }
        }

        Expect(XPathTokenKind.LeftBrace);
        var content = _current.Kind == XPathTokenKind.RightBrace ? null : ParseExpr();
        Expect(XPathTokenKind.RightBrace);
        constructor = new ComputedNodeConstructor(Span(start), kind, literal, nameExpression, content);
        return true;
    }

    private static bool TryComputedKind(ReadOnlySpan<char> text, out ComputedNodeKind kind)
    {
        switch (text)
        {
            case "document":
                kind = ComputedNodeKind.Document;
                return true;
            case "element":
                kind = ComputedNodeKind.Element;
                return true;
            case "attribute":
                kind = ComputedNodeKind.Attribute;
                return true;
            case "namespace":
                kind = ComputedNodeKind.Namespace;
                return true;
            case "text":
                kind = ComputedNodeKind.Text;
                return true;
            case "comment":
                kind = ComputedNodeKind.Comment;
                return true;
            case "processing-instruction":
                kind = ComputedNodeKind.ProcessingInstruction;
                return true;
            default:
                kind = default;
                return false;
        }
    }

    // The name of a constructor: an EQName for an element or an attribute, an NCName for a namespace or a processing instruction.
    private readonly bool IsConstructorName(ComputedNodeKind kind) =>
        kind is ComputedNodeKind.Namespace or ComputedNodeKind.ProcessingInstruction
            ? _current.Kind == XPathTokenKind.Name
            : _current.Kind is XPathTokenKind.Name or XPathTokenKind.QName or XPathTokenKind.BracedName;

    // StringTemplate (XPath 4.0): fixed parts and "{ Expr? }" variable parts between back-ticks. The parser reads the fixed
    // parts itself, because their characters are not tokens of the expression language; a variable part restarts the lexer
    // after its opening brace and stops at the first closing brace that the expression does not consume, so a brace inside
    // a string literal, a comment, or a nested template never ends it.
    private StringTemplateExpression ParseStringTemplate()
    {
        var open = _current.Span;
        List<Expression> parts = [];
        var fixedText = new System.Text.StringBuilder();
        var fixedStart = open.Offset + 1;
        var position = fixedStart;

        while (true)
        {
            if (position >= _text.Length)
            {
                throw Fail(open);
            }

            var c = _text[position];
            var next = position + 1 < _text.Length ? _text[position + 1] : '\0';
            if (c == '`' && next != '`')
            {
                break;
            }

            if (c is '`' or '{' or '}' && next == c)
            {
                _ = fixedText.Append(c);
                position += 2;
            }
            else if (c == '}')
            {
                // A single closing brace has no meaning in a fixed part; it must be written as two.
                throw Fail(new SourceSpan(position, 1));
            }
            else if (c == '{')
            {
                AddFixedPart(parts, fixedText, fixedStart, position);
                ResumeAt(position + 1);
                if (_current.Kind != XPathTokenKind.RightBrace)
                {
                    parts.Add(ParseExpr());
                }

                if (_current.Kind != XPathTokenKind.RightBrace)
                {
                    throw Unexpected();
                }

                position = _current.Span.Offset + 1;
                fixedStart = position;
            }
            else
            {
                _ = fixedText.Append(c);
                position++;
            }
        }

        AddFixedPart(parts, fixedText, fixedStart, position);
        ResumeAt(position + 1, afterOperand: true);
        return new StringTemplateExpression(Span(open.Offset), parts);
    }

    private static void AddFixedPart(List<Expression> parts, System.Text.StringBuilder text, int start, int end)
    {
        if (text.Length > 0)
        {
            parts.Add(new StringLiteral(new SourceSpan(start, end - start), text.ToString()));
            _ = text.Clear();
        }
    }

    // [47] FunctionCall: a reserved name, written without a prefix, is not a function name (the reserved function
    // names constraint).
    private FunctionCall ParseFunctionCall()
    {
        var nameToken = _current;
        if (nameToken.Kind == XPathTokenKind.Name && IsReservedFunctionName(TextOf(nameToken)))
        {
            throw Fail(nameToken);
        }

        _ = Advance();
        var name = CreateName(nameToken);
        var arguments = ParseArguments(staticCall: true);
        return new FunctionCall(Span(nameToken.Span.Offset), name, arguments);
    }

    // XPath 3.0 adds function, namespace-node, switch, and if to the reserved function names; XPath 3.1 adds map and
    // array. XPath 4.0 no longer reserves empty-sequence, so empty-sequence() is a call of an unknown function (XPST0017).
    private readonly bool IsReservedFunctionName(ReadOnlySpan<char> name) =>
        (!_v40 && name is "empty-sequence")
        || name
            is "typeswitch"
                or "item"
                or "attribute"
                or "comment"
                or "document-node"
                or "element"
                or "node"
                or "processing-instruction"
                or "schema-attribute"
                or "schema-element"
                or "text"
        || (_v30 && name is "function" or "namespace-node" or "switch" or "if")
        || (_v40 && name is "xnode" or "jnode")
        || (_v31 && name is "map" or "array");

    // [44] VarName: the name after "$".
    private QualifiedName ParseVariableName()
    {
        var token = _current;
        if (token.Kind is not (XPathTokenKind.Name or XPathTokenKind.QName or XPathTokenKind.BracedName))
        {
            throw Unexpected();
        }

        _ = Advance();
        return CreateName(token, BracedPrefix.Drop);
    }

    // Same split as CreateName, without the intermediate QualifiedName that would be dropped.
    private readonly NameTest CreateNameTest(XPathToken token)
    {
        var text = TextOf(token);
        if (token.Kind == XPathTokenKind.BracedName)
        {
            var close = text.IndexOf('}');
            if (text.Slice(close + 1).IndexOf(':') >= 0)
            {
                throw Fail(token);
            }

            return new NameTest(
                token.Span,
                NameTestKind.QualifiedName,
                null,
                NameCache.Intern(text.Slice(close + 1)),
                BracedUri(text.Slice(2, close - 2), token.Span.Offset + 2)
            );
        }

        var colon = text.IndexOf(':');
        return colon < 0
            ? new NameTest(token.Span, NameTestKind.QualifiedName, null, NameCache.Intern(text), null)
            : new NameTest(
                token.Span,
                NameTestKind.QualifiedName,
                NameCache.Intern(text.Slice(0, colon)),
                NameCache.Intern(text.Slice(colon + 1)),
                null
            );
    }

    // The URI of a Q{uri}local name as the host language reads it: XQuery expands the references of its BracedURILiteral (XQuery 3.0, A.1.1),
    // XPath has none. Either way the result is whitespace normalized.
    private readonly string BracedUri(ReadOnlySpan<char> content, int offset) =>
        NormalizeBracedUri(
            _extension is IDecodesStringLiterals host && content.IndexOf('&') >= 0
                ? host.DecodeBracedUri(content, offset).AsSpan()
                : content
        );

    // XPath 3.0/3.1 section 2: the URI of a URIQualifiedName is whitespace normalized like xs:anyURI
    // (whiteSpace=collapse): leading and trailing whitespace is removed, inner runs collapse to one space.
    internal static string NormalizeBracedUri(ReadOnlySpan<char> uri)
    {
        var trimmed = uri;
        while (trimmed.Length > 0 && IsUriWhitespace(trimmed[0]))
        {
            trimmed = trimmed.Slice(1);
        }

        while (trimmed.Length > 0 && IsUriWhitespace(trimmed[trimmed.Length - 1]))
        {
            trimmed = trimmed.Slice(0, trimmed.Length - 1);
        }

        var needsRewrite = false;
        for (var i = 0; i < trimmed.Length; i++)
        {
            if (IsUriWhitespace(trimmed[i]) && (trimmed[i] != ' ' || IsUriWhitespace(trimmed[i - 1])))
            {
                needsRewrite = true;
                break;
            }
        }

        if (!needsRewrite)
        {
            return trimmed.ToString();
        }

        var builder = new StringBuilder(trimmed.Length);
        var inRun = false;
        for (var i = 0; i < trimmed.Length; i++)
        {
            if (IsUriWhitespace(trimmed[i]))
            {
                if (!inRun)
                {
                    _ = builder.Append(' ');
                }

                inRun = true;
            }
            else
            {
                _ = builder.Append(trimmed[i]);
                inRun = false;
            }
        }

        return builder.ToString();
    }

    private static bool IsUriWhitespace(char c) => c is ' ' or '\t' or '\n' or '\r';

    // What a name of the form Q{uri}prefix:local (XPath 4.0) does with its prefix: Reject is for every name that does not allow one.
    private enum BracedPrefix
    {
        Reject,
        Drop,
        Keep,
    }

    private readonly QualifiedName CreateName(XPathToken token, BracedPrefix bracedPrefix = BracedPrefix.Reject)
    {
        var text = TextOf(token);
        if (token.Kind == XPathTokenKind.BracedName)
        {
            // Q{uri}local or Q{uri}prefix:local: the lexer guarantees both braces and a local name.
            var close = text.IndexOf('}');
            var namespaceUri = BracedUri(text.Slice(2, close - 2), token.Span.Offset + 2);
            var local = text.Slice(close + 1);
            var separator = local.IndexOf(':');
            if (separator < 0)
            {
                return new QualifiedName(token.Span, null, NameCache.Intern(local), namespaceUri);
            }

            if (bracedPrefix == BracedPrefix.Reject)
            {
                throw Fail(token);
            }

            // The prefix is no namespace binding: a prefix before the empty namespace is a static error (XPST0154).
            return namespaceUri.Length == 0
                ? throw XPathErrors.Exception(XPathErrorCodes.XPST0154, token.Span.Offset, token.Span.Length)
                : new QualifiedName(
                    token.Span,
                    bracedPrefix == BracedPrefix.Keep ? NameCache.Intern(local.Slice(0, separator)) : null,
                    NameCache.Intern(local.Slice(separator + 1)),
                    namespaceUri
                );
        }

        var colon = text.IndexOf(':');
        return colon < 0
            ? new QualifiedName(token.Span, null, NameCache.Intern(text))
            : new QualifiedName(
                token.Span,
                NameCache.Intern(text.Slice(0, colon)),
                NameCache.Intern(text.Slice(colon + 1))
            );
    }

    // The value of a string literal: the quotes are dropped and a doubled quote stands for one.
    private readonly string UnquoteString(XPathToken token)
    {
        var quote = _text[token.Span.Offset];
        var raw = _text.Slice(token.Span.Offset + 1, token.Span.Length - 2);
        if (raw.IndexOf(quote) < 0)
        {
            return raw.ToString();
        }

        var buffer = new char[raw.Length];
        var length = 0;
        for (var i = 0; i < raw.Length; i++)
        {
            buffer[length++] = raw[i];
            if (raw[i] == quote)
            {
                i++;
            }
        }

        return new string(buffer, 0, length);
    }
}
