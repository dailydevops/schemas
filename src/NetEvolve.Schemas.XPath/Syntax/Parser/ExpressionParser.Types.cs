namespace NetEvolve.Schemas.XPath.Syntax.Parser;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Lexer;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Sequence types, single types, and kind tests: productions [49] to [69].</summary>
internal ref partial struct ExpressionParser
{
    // [49] SingleType
    private SingleType ParseSingleType()
    {
        var start = _current.Span.Offset;
        var name = ParseTypeName();
        var allowsEmpty = Accept(XPathTokenKind.Question);
        return new SingleType(Span(start), name, allowsEmpty);
    }

    // XPath 4.0 [CastTarget]: a choice item type, an enumeration type, or a record, map, or array type, besides a type name.
    private bool IsStructuredCastTarget() =>
        _current.Kind == XPathTokenKind.LeftParen
        || (
            _current.Kind is XPathTokenKind.Name or XPathTokenKind.QName
            && PeekKind() == XPathTokenKind.LeftParen
            && (
                IsName(_current, "enum")
                || IsName(_current, "record")
                || IsName(_current, "map")
                || IsName(_current, "array")
            )
        );

    private Expression ParseTypedCast(int start, Expression operand, bool castable)
    {
        var target = ParseItemType();

        // A parenthesized single type is not a choice, and no other item type is a cast target.
        if (
            target
            is not (
                ChoiceItemType
                or EnumerationType
                or AnyMapTest
                or TypedMapTest
                or AnyArrayTest
                or TypedArrayTest
                or AnyRecordTest
                or TypedRecordTest
            )
        )
        {
            throw Unexpected();
        }

        var allowsEmpty = Accept(XPathTokenKind.Question);
        return castable
            ? new TypedCastableExpression(Span(start), operand, target, allowsEmpty)
            : new TypedCastExpression(Span(start), operand, target, allowsEmpty);
    }

    // [50] SequenceType and [51] OccurrenceIndicator
    private SequenceType ParseSequenceType()
    {
        var start = _current.Span.Offset;
        if (IsName(_current, "empty-sequence") && PeekKind() == XPathTokenKind.LeftParen)
        {
            _ = Advance();
            _ = Advance();
            Expect(XPathTokenKind.RightParen);
            return new SequenceType(Span(start), null, Occurrence.ExactlyOne);
        }

        var item = ParseItemType();
        var occurrence = _current.Kind switch
        {
            XPathTokenKind.Question => Occurrence.ZeroOrOne,
            XPathTokenKind.Star => Occurrence.ZeroOrMore,
            XPathTokenKind.Plus => Occurrence.OneOrMore,
            _ => Occurrence.ExactlyOne,
        };
        if (occurrence != Occurrence.ExactlyOne)
        {
            _ = Advance();
        }

        return new SequenceType(Span(start), item, occurrence);
    }

    // [52] ItemType and [53] AtomicType
    private ItemType ParseItemType()
    {
        var token = _current;
        if (token.Kind is XPathTokenKind.Name or XPathTokenKind.QName or XPathTokenKind.BracedName)
        {
            if (PeekKind() == XPathTokenKind.LeftParen)
            {
                if (IsName(token, "item"))
                {
                    _ = Advance();
                    _ = Advance();
                    Expect(XPathTokenKind.RightParen);
                    return new AnyItemType(Span(token.Span.Offset));
                }

                if (_v31 && (IsName(token, "map") || IsName(token, "array")))
                {
                    Enter();
                    var test = IsName(token, "map") ? ParseMapTest() : ParseArrayTest();
                    _depth--;
                    return test;
                }

                if (_v40 && IsName(token, "record"))
                {
                    Enter();
                    var test = ParseRecordTest();
                    _depth--;
                    return test;
                }

                if (_v40 && IsName(token, "enum"))
                {
                    return ParseEnumerationType();
                }

                if (_v40 && IsName(token, "jnode"))
                {
                    Enter();
                    var test = ParseJNodeType();
                    _depth--;
                    return test;
                }

                if (IsKindTestName(token))
                {
                    var test = ParseKindTest();
                    return new KindItemType(test.Location, test);
                }
            }

            return new AtomicType(token.Span, ParseTypeName());
        }

        if (_v30 && token.Kind == XPathTokenKind.Function)
        {
            Enter();
            var test = ParseFunctionTest();
            _depth--;
            return test;
        }

        if (_v30 && token.Kind == XPathTokenKind.LeftParen)
        {
            // XPath 3.0 [ParenthesizedItemType]; XPath 4.0 [ChoiceItemType] lists two or more alternatives separated by "|".
            _ = Advance();
            Enter();
            var inner = ParseItemType();
            if (_v40 && _current.Kind == XPathTokenKind.Pipe)
            {
                List<ItemType> alternatives = [inner];
                while (Accept(XPathTokenKind.Pipe))
                {
                    alternatives.Add(ParseItemType());
                }

                _depth--;
                Expect(XPathTokenKind.RightParen);
                return new ChoiceItemType(Span(token.Span.Offset), alternatives);
            }

            _depth--;
            Expect(XPathTokenKind.RightParen);
            return new ParenthesizedItemType(Span(token.Span.Offset), inner);
        }

        throw Unexpected();
    }

    // XPath 3.1 [AnyMapTest] and [TypedMapTest]: map(*), or map(atomic type, sequence type); XPath 4.0 also takes a choice
    // item type of atomic types as the key type.
    private ItemType ParseMapTest()
    {
        var start = Advance().Span.Offset;
        Expect(XPathTokenKind.LeftParen);
        if (Accept(XPathTokenKind.Wildcard))
        {
            Expect(XPathTokenKind.RightParen);
            return new AnyMapTest(Span(start));
        }

        var key = ParseMapKeyType();
        Expect(XPathTokenKind.Comma);
        var value = ParseSequenceType();
        Expect(XPathTokenKind.RightParen);
        return new TypedMapTest(Span(start), key, value);
    }

    private ItemType ParseMapKeyType()
    {
        if (!_v40 || _current.Kind != XPathTokenKind.LeftParen)
        {
            var keyToken = _current;
            return new AtomicType(keyToken.Span, ParseTypeName());
        }

        var key = ParseItemType();
        if (key is ChoiceItemType choice && IsAtomicChoice(choice))
        {
            return key;
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPST0003, key.Location.Offset, key.Location.Length);
    }

    private static bool IsAtomicChoice(ChoiceItemType choice)
    {
        foreach (var alternative in choice.Alternatives)
        {
            if (alternative is AtomicType)
            {
                continue;
            }

            if (alternative is not ChoiceItemType nested || !IsAtomicChoice(nested))
            {
                return false;
            }
        }

        return true;
    }

    // XPath 4.0 [JNodeType]: jnode(), or jnode(selector) and jnode(selector, sequence type), where the selector is "*",
    // "()" (a root), an NCName (the string of the same characters), or a string, numeric, boolean, or QName constant.
    private JNodeType ParseJNodeType()
    {
        var start = Advance().Span.Offset;
        Expect(XPathTokenKind.LeftParen);
        if (Accept(XPathTokenKind.RightParen))
        {
            return new JNodeType(Span(start), JNodeKeySelector.None, null, null);
        }

        var selector = JNodeKeySelector.Constant;
        Expression? key = null;
        var token = _current;
        switch (token.Kind)
        {
            case XPathTokenKind.Wildcard:
                _ = Advance();
                selector = JNodeKeySelector.Any;
                break;
            case XPathTokenKind.LeftParen:
                _ = Advance();
                Expect(XPathTokenKind.RightParen);
                selector = JNodeKeySelector.Root;
                break;
            case XPathTokenKind.Name when PeekKind() == XPathTokenKind.LeftParen:
                key = ParseJNodeBooleanKey();
                break;
            case XPathTokenKind.Name:
                _ = Advance();
                key = new StringLiteral(token.Span, TextOf(token).ToString());
                break;
            case XPathTokenKind.Hash:
                key = ParseQNameLiteral();
                break;
            case XPathTokenKind.StringLiteral:
                _ = Advance();
                key = new StringLiteral(token.Span, UnquoteString(token));
                break;
            default:
                key = ParseJNodeNumericKey();
                break;
        }

        SequenceType? valueType = null;
        if (Accept(XPathTokenKind.Comma))
        {
            valueType = ParseSequenceType();
        }

        Expect(XPathTokenKind.RightParen);
        return new JNodeType(Span(start), selector, key, valueType);
    }

    // The constants true() and false(): the call of the function of that name without arguments.
    private FunctionCall ParseJNodeBooleanKey()
    {
        var token = Advance();
        var name = TextOf(token);
        if (name is not ("true" or "false"))
        {
            throw Unexpected();
        }

        Expect(XPathTokenKind.LeftParen);
        Expect(XPathTokenKind.RightParen);
        return new FunctionCall(Span(token.Span.Offset), CreateName(token), Array.Empty<Expression>());
    }

    // A numeric constant with an optional minus sign; the sign is part of the lexeme of the literal.
    private Expression ParseJNodeNumericKey()
    {
        var sign = _current;
        var negative = sign.Kind == XPathTokenKind.Minus;
        if (negative)
        {
            _ = Advance();
        }

        var token = _current;
        var prefix = negative ? "-" : string.Empty;
        var span = new SourceSpan(sign.Span.Offset, token.Span.Offset + token.Span.Length - sign.Span.Offset);
        switch (token.Kind)
        {
            case XPathTokenKind.IntegerLiteral:
                _ = Advance();
                return new IntegerLiteral(span, prefix + NumericLiteralText.Integer(TextOf(token)));
            case XPathTokenKind.DecimalLiteral:
                _ = Advance();
                return new DecimalLiteral(span, prefix + NumericLiteralText.Plain(TextOf(token)));
            case XPathTokenKind.DoubleLiteral:
                _ = Advance();
                return new DoubleLiteral(span, prefix + NumericLiteralText.Plain(TextOf(token)));
            default:
                throw Unexpected();
        }
    }

    // XPath 4.0 [EnumerationType]: enum("a", "b"), one or more string literals.
    private EnumerationType ParseEnumerationType()
    {
        var start = Advance().Span.Offset;
        Expect(XPathTokenKind.LeftParen);
        List<string> values = [];
        do
        {
            if (_current.Kind != XPathTokenKind.StringLiteral)
            {
                throw Unexpected();
            }

            values.Add(UnquoteString(_current));
            _ = Advance();
        } while (Accept(XPathTokenKind.Comma));

        Expect(XPathTokenKind.RightParen);
        return new EnumerationType(Span(start), values);
    }

    // XPath 4.0 [AnyRecordType] and [TypedRecordType]: record(*), or record(field, ...) with zero or more fields.
    private ItemType ParseRecordTest()
    {
        var start = Advance().Span.Offset;
        Expect(XPathTokenKind.LeftParen);
        if (Accept(XPathTokenKind.Wildcard))
        {
            Expect(XPathTokenKind.RightParen);
            return new AnyRecordTest(Span(start));
        }

        List<RecordFieldDeclaration> fields = [];
        if (_current.Kind != XPathTokenKind.RightParen)
        {
            HashSet<string> names = new(StringComparer.Ordinal);
            do
            {
                var field = ParseRecordField();
                if (!names.Add(field.Name))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPST0021, field.Location.Offset, field.Location.Length);
                }

                fields.Add(field);
            } while (Accept(XPathTokenKind.Comma));
        }

        Expect(XPathTokenKind.RightParen);
        return new TypedRecordTest(Span(start), fields);
    }

    // XPath 4.0 [FieldDecl]: an NCName or a string literal, then "as" and a sequence type; without the type it is item()*.
    private RecordFieldDeclaration ParseRecordField()
    {
        var token = _current;
        string name;
        switch (token.Kind)
        {
            case XPathTokenKind.Name:
                name = TextOf(token).ToString();
                break;
            case XPathTokenKind.StringLiteral:
                name = UnquoteString(token);
                break;
            default:
                throw Unexpected();
        }

        _ = Advance();
        SequenceType? type = null;
        // Inside a sequence type the lexer reads "as" after a name as a plain name.
        if (_current.Kind == XPathTokenKind.As || IsName(_current, "as"))
        {
            _ = Advance();
            type = ParseSequenceType();
        }

        return new RecordFieldDeclaration(Span(token.Span.Offset), name, type);
    }

    // XPath 3.1 [AnyArrayTest] and [TypedArrayTest]: array(*), or array(sequence type).
    private ItemType ParseArrayTest()
    {
        var start = Advance().Span.Offset;
        Expect(XPathTokenKind.LeftParen);
        if (Accept(XPathTokenKind.Wildcard))
        {
            Expect(XPathTokenKind.RightParen);
            return new AnyArrayTest(Span(start));
        }

        var member = ParseSequenceType();
        Expect(XPathTokenKind.RightParen);
        return new TypedArrayTest(Span(start), member);
    }

    // XPath 3.0 [AnyFunctionTest] and [TypedFunctionTest]: function(*), or function(types) as type.
    private ItemType ParseFunctionTest()
    {
        var start = Advance().Span.Offset;
        Expect(XPathTokenKind.LeftParen);
        if (Accept(XPathTokenKind.Wildcard))
        {
            Expect(XPathTokenKind.RightParen);
            return new AnyFunctionTest(Span(start));
        }

        List<SequenceType> parameterTypes = [];
        List<QualifiedName?>? parameterNames = null;
        if (_current.Kind != XPathTokenKind.RightParen)
        {
            do
            {
                // XPath 4.0 [TypedFunctionParam]: an optional "$name as" before the sequence type; the name is ignored by matching.
                QualifiedName? name = null;
                if (_v40 && _current.Kind == XPathTokenKind.Dollar)
                {
                    _ = Advance();
                    name = ParseVariableName();
                    Expect(XPathTokenKind.As);
                    parameterNames ??= [.. new QualifiedName?[parameterTypes.Count]];
                    for (var i = 0; i < parameterNames.Count; i++)
                    {
                        if (
                            parameterNames[i] is { } other
                            && other.Prefix == name.Prefix
                            && other.LocalName == name.LocalName
                            && other.NamespaceUri == name.NamespaceUri
                        )
                        {
                            throw XPathErrors.Exception(
                                XPathErrorCodes.XQST0039,
                                name.Location.Offset,
                                name.Location.Length
                            );
                        }
                    }
                }

                parameterNames?.Add(name);
                parameterTypes.Add(ParseSequenceType());
            } while (Accept(XPathTokenKind.Comma));
        }

        Expect(XPathTokenKind.RightParen);
        Expect(XPathTokenKind.As);
        return new TypedFunctionTest(Span(start), parameterTypes, ParseSequenceType(), parameterNames);
    }

    // [54] to [58]: the name of a type; a prefix is resolved later.
    private QualifiedName ParseTypeName()
    {
        var token = _current;
        if (token.Kind is not (XPathTokenKind.Name or XPathTokenKind.QName or XPathTokenKind.BracedName))
        {
            throw Unexpected();
        }

        _ = Advance();
        return CreateName(token);
    }

    // [54] KindTest: the current token is the name of a kind test and "(" follows.
    private KindTest ParseKindTest()
    {
        var name = Advance();
        var start = name.Span.Offset;
        _ = Advance();
        var word = TextOf(name);
        switch (word)
        {
            case "processing-instruction":
                var target = ParseProcessingInstructionTarget();
                Expect(XPathTokenKind.RightParen);
                return new ProcessingInstructionTest(Span(start), target);
            case "document-node":
                var element = ParseDocumentElementTest();
                Expect(XPathTokenKind.RightParen);
                return new DocumentTest(Span(start), element);
            case "element":
                return ParseElementTest(start);
            case "attribute":
                return ParseAttributeTest(start);
            case "schema-element":
                var elementName = ParseTypeName();
                Expect(XPathTokenKind.RightParen);
                return new SchemaElementTest(Span(start), elementName);
            case "schema-attribute":
                var attributeName = ParseTypeName();
                Expect(XPathTokenKind.RightParen);
                return new SchemaAttributeTest(Span(start), attributeName);
            default:
                Expect(XPathTokenKind.RightParen);
                return word switch
                {
                    "text" => new TextTest(Span(start)),
                    "comment" => new CommentTest(Span(start)),
                    "namespace-node" => new NamespaceNodeTest(Span(start)),
                    "xnode" => new AnyXNodeTest(Span(start)),
                    _ => new AnyKindTest(Span(start)), // node()
                };
        }
    }

    // [58] PITest: an NCName, or a string literal whose trimmed value is an NCName; any other value is XPTY0004 (XPath 2.0, 2.5.4.3).
    private string? ParseProcessingInstructionTarget()
    {
        var token = _current;
        switch (token.Kind)
        {
            case XPathTokenKind.Name:
                _ = Advance();
                return TextOf(token).ToString();
            case XPathTokenKind.StringLiteral:
                _ = Advance();
                var value = _extension is IDecodesStringLiterals host
                    ? host.DecodeStringLiteral(_text.Slice(token.Span.Offset, token.Span.Length), token.Span.Offset)
                    : UnquoteString(token);
                var target = value.Trim(' ', '\t', '\r', '\n');
                return XmlNames.IsNCName(target.AsSpan())
                    ? target
                    : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004, token.Span.Offset, token.Span.Length);
            default:
                return null;
        }
    }

    // [55] DocumentTest: an optional element test or schema-element test.
    private KindTest? ParseDocumentElementTest()
    {
        // XPath 4.0: a bare name test union stands for the element test of the same names, document-node(a|b) is document-node(element(a|b)).
        if (_v40 && _current.Kind != XPathTokenKind.RightParen && !IsKindTestStart())
        {
            var start = _current.Span.Offset;
            var (name, union) = ParseNameOrUnion();
            return new ElementTest(Span(start), name, null, false, union);
        }

        if (_current.Kind != XPathTokenKind.Name || PeekKind() != XPathTokenKind.LeftParen)
        {
            return null;
        }

        if (!IsName(_current, "element") && !IsName(_current, "schema-element"))
        {
            throw Unexpected();
        }

        return ParseKindTest();
    }

    private bool IsKindTestStart() => _current.Kind == XPathTokenKind.Name && PeekKind() == XPathTokenKind.LeftParen;

    // [64] ElementTest, [65] ElementNameOrWildcard
    private ElementTest ParseElementTest(int start)
    {
        QualifiedName? name = null;
        QualifiedName? type = null;
        IReadOnlyList<NameTest>? union = null;
        var nillable = false;
        if (_current.Kind != XPathTokenKind.RightParen)
        {
            (name, union) = ParseNameOrUnion();
            if (Accept(XPathTokenKind.Comma))
            {
                type = ParseTypeName();
                nillable = Accept(XPathTokenKind.Question);
            }
        }

        Expect(XPathTokenKind.RightParen);
        return new ElementTest(Span(start), name, type, nillable, union);
    }

    // [59] AttributeTest, [60] AttribNameOrWildcard
    private AttributeTest ParseAttributeTest(int start)
    {
        QualifiedName? name = null;
        QualifiedName? type = null;
        IReadOnlyList<NameTest>? union = null;
        if (_current.Kind != XPathTokenKind.RightParen)
        {
            (name, union) = ParseNameOrUnion();
            if (Accept(XPathTokenKind.Comma))
            {
                type = ParseTypeName();
            }
        }

        Expect(XPathTokenKind.RightParen);
        return new AttributeTest(Span(start), name, type, union);
    }

    // XPath 4.0 NameTestUnion: NameTest ("|" NameTest)*. A single name or "*" keeps the plain representation, anything else
    // (a "|", or a wildcard other than "*") is a union of name tests. Before 4.0 only a name or "*" is accepted.
    private (QualifiedName? Name, IReadOnlyList<NameTest>? Union) ParseNameOrUnion()
    {
        if (!_v40)
        {
            return (ParseNameOrWildcard(), null);
        }

        var plain =
            _current.Kind
            is XPathTokenKind.Wildcard
                or XPathTokenKind.Name
                or XPathTokenKind.QName
                or XPathTokenKind.BracedName;
        if (plain && PeekKind() != XPathTokenKind.Pipe)
        {
            return (ParseNameOrWildcard(), null);
        }

        List<NameTest> tests = [ParseNameTestOperand()];
        while (Accept(XPathTokenKind.Pipe))
        {
            tests.Add(ParseNameTestOperand());
        }

        return (null, tests);
    }

    // [NameTest] of a union: a name or one of the wildcards, never a kind test.
    private NameTest ParseNameTestOperand()
    {
        var token = _current;
        if (token.Kind is XPathTokenKind.Name or XPathTokenKind.QName or XPathTokenKind.BracedName)
        {
            _ = Advance();
            return CreateNameTest(token);
        }

        if (
            token.Kind
            is XPathTokenKind.Wildcard
                or XPathTokenKind.PrefixWildcard
                or XPathTokenKind.LocalWildcard
                or XPathTokenKind.BracedWildcard
        )
        {
            return (NameTest)ParseNodeTest();
        }

        throw Unexpected();
    }

    // A name, or "*" which is represented as no name.
    private QualifiedName? ParseNameOrWildcard() => Accept(XPathTokenKind.Wildcard) ? null : ParseTypeName();

    private readonly bool IsName(XPathToken token, string name) =>
        token.Kind == XPathTokenKind.Name && TextOf(token).SequenceEqual(name.AsSpan());

    // The names of the kind tests of [54]; a prefixed name is never one.
    private readonly bool IsKindTestName(XPathToken token) =>
        token.Kind == XPathTokenKind.Name
        && (
            (_v30 && TextOf(token) is "namespace-node")
            || (_v40 && TextOf(token) is "xnode" or "jnode")
            || TextOf(token)
                is "node"
                    or "text"
                    or "comment"
                    or "processing-instruction"
                    or "document-node"
                    or "element"
                    or "attribute"
                    or "schema-element"
                    or "schema-attribute"
        );
}
