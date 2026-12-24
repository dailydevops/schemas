namespace NetEvolve.Schemas.XPath.Syntax.Lexer;

/// <summary>The terminal symbols of XPath 2.0 and 3.0 (section A.2) as the lexer reports them.</summary>
/// <remarks>
/// Limitation: terminals added by XPath 3.1 are not part of the enumeration.
/// Reserved words are reported as keywords only where the grammar allows them, otherwise as <see cref="Name"/>.
/// </remarks>
internal enum XPathTokenKind
{
    /// <summary>The end of the input.</summary>
    EndOfInput,

    /// <summary>A lexical error; see <see cref="XPathToken.Error"/>. The lexer reports the end of the input afterwards.</summary>
    Error,

    /// <summary>IntegerLiteral.</summary>
    IntegerLiteral,

    /// <summary>DecimalLiteral.</summary>
    DecimalLiteral,

    /// <summary>DoubleLiteral.</summary>
    DoubleLiteral,

    /// <summary>StringLiteral, including the quotes and any doubled quote escapes.</summary>
    StringLiteral,

    /// <summary>NCName.</summary>
    Name,

    /// <summary>QName with a prefix.</summary>
    QName,

    /// <summary>The wildcard <c>*</c> in a name test.</summary>
    Wildcard,

    /// <summary>The wildcard <c>prefix:*</c>.</summary>
    PrefixWildcard,

    /// <summary>The wildcard <c>*:local</c>.</summary>
    LocalWildcard,

    /// <summary>The multiplication operator or an occurrence indicator <c>*</c>.</summary>
    Star,

    /// <summary><c>,</c>.</summary>
    Comma,

    /// <summary><c>(</c>.</summary>
    LeftParen,

    /// <summary><c>)</c>.</summary>
    RightParen,

    /// <summary><c>[</c>.</summary>
    LeftBracket,

    /// <summary><c>]</c>.</summary>
    RightBracket,

    /// <summary><c>.</c>.</summary>
    Dot,

    /// <summary><c>..</c>.</summary>
    DotDot,

    /// <summary><c>/</c>.</summary>
    Slash,

    /// <summary><c>//</c>.</summary>
    SlashSlash,

    /// <summary><c>@</c>.</summary>
    At,

    /// <summary>The keyword <c>at</c> of a positional variable (XPath 4.0).</summary>
    AtKeyword,

    /// <summary><c>|</c>.</summary>
    Pipe,

    /// <summary>The addition operator or an occurrence indicator <c>+</c>.</summary>
    Plus,

    /// <summary><c>-</c>.</summary>
    Minus,

    /// <summary><c>=</c>.</summary>
    Equal,

    /// <summary><c>!=</c>.</summary>
    NotEqual,

    /// <summary><c>&lt;</c>.</summary>
    Less,

    /// <summary><c>&lt;=</c>.</summary>
    LessOrEqual,

    /// <summary><c>&gt;</c>.</summary>
    Greater,

    /// <summary><c>&gt;=</c>.</summary>
    GreaterOrEqual,

    /// <summary><c>&lt;&lt;</c>.</summary>
    Precedes,

    /// <summary><c>&gt;&gt;</c>.</summary>
    Follows,

    /// <summary><c>is-not</c> (XPath 4.0).</summary>
    IsNot,

    /// <summary><c>precedes-or-is</c> (XPath 4.0).</summary>
    PrecedesOrIs,

    /// <summary><c>follows-or-is</c> (XPath 4.0).</summary>
    FollowsOrIs,

    /// <summary><c>$</c>.</summary>
    Dollar,

    /// <summary><c>::</c>.</summary>
    ColonColon,

    /// <summary>The occurrence indicator <c>?</c>.</summary>
    Question,

    /// <summary>Keyword <see langword="and"/>.</summary>
    And,

    /// <summary>Keyword <see langword="or"/>.</summary>
    Or,

    /// <summary>Keyword <c>otherwise</c> (XPath 4.0).</summary>
    Otherwise,

    /// <summary>The opening back-tick of a string template (XPath 4.0); the parser reads the template up to the closing back-tick.</summary>
    Backtick,

    /// <summary>Keyword <c>div</c>.</summary>
    Div,

    /// <summary>Keyword <c>idiv</c>.</summary>
    IDiv,

    /// <summary>Keyword <c>mod</c>.</summary>
    Mod,

    /// <summary>Keyword <c>union</c>.</summary>
    Union,

    /// <summary>Keyword <c>intersect</c>.</summary>
    Intersect,

    /// <summary>Keyword <c>except</c>.</summary>
    Except,

    /// <summary>Keyword <c>to</c>.</summary>
    To,

    /// <summary>Keyword <see langword="for"/>.</summary>
    For,

    /// <summary>Keyword <see langword="in"/>.</summary>
    In,

    /// <summary>Keyword <see langword="return"/>.</summary>
    Return,

    /// <summary>Keyword <c>some</c>.</summary>
    Some,

    /// <summary>Keyword <c>every</c>.</summary>
    Every,

    /// <summary>Keyword <c>satisfies</c>.</summary>
    Satisfies,

    /// <summary>Keyword <see langword="if"/>.</summary>
    If,

    /// <summary>Keyword <c>then</c>.</summary>
    Then,

    /// <summary>Keyword <see langword="else"/>.</summary>
    Else,

    /// <summary>Keyword <c>instance</c>.</summary>
    Instance,

    /// <summary>Keyword <c>treat</c>.</summary>
    Treat,

    /// <summary>Keyword <c>coerce</c> (XPath 4.0).</summary>
    Coerce,

    /// <summary>The two keywords <c>but with</c> as one operator token (XPath 4.0).</summary>
    ButWith,

    /// <summary>Keyword <c>castable</c>.</summary>
    Castable,

    /// <summary>Keyword <c>cast</c>.</summary>
    Cast,

    /// <summary>Keyword <c>of</c> after <c>instance</c>.</summary>
    Of,

    /// <summary>Keyword <see langword="as"/> after <c>treat</c>, <c>cast</c>, or <c>castable</c>.</summary>
    As,

    /// <summary>Keyword <c>eq</c>.</summary>
    Eq,

    /// <summary>Keyword <c>ne</c>.</summary>
    Ne,

    /// <summary>Keyword <c>lt</c>.</summary>
    Lt,

    /// <summary>Keyword <c>le</c>.</summary>
    Le,

    /// <summary>Keyword <c>gt</c>.</summary>
    Gt,

    /// <summary>Keyword <c>ge</c>.</summary>
    Ge,

    /// <summary>Keyword <see langword="is"/>.</summary>
    Is,

    /// <summary>The keyword <see langword="let"/> before <c>$</c> (XPath 3.0 and later).</summary>
    Let,

    /// <summary>The keyword <see langword="function"/> before <c>(</c> (XPath 3.0 and later).</summary>
    Function,

    /// <summary><c>:=</c> (XPath 3.0 and later).</summary>
    ColonEqual,

    /// <summary><c>!</c>, the simple map operator (XPath 3.0 and later).</summary>
    Bang,

    /// <summary><c>||</c>, string concatenation (XPath 3.0 and later).</summary>
    Concat,

    /// <summary><c>#</c> of a named function reference (XPath 3.0 and later).</summary>
    Hash,

    /// <summary><c>{</c> (XPath 3.0 and later).</summary>
    LeftBrace,

    /// <summary><c>}</c> (XPath 3.0 and later).</summary>
    RightBrace,

    /// <summary>An EQName in the form <c>Q{uri}local</c>; the token covers the whole name (XPath 3.0 and later).</summary>
    BracedName,

    /// <summary>A wildcard in the form <c>Q{uri}*</c>; the token covers the braces and the star (XPath 3.0 and later).</summary>
    BracedWildcard,

    /// <summary><c>=&gt;</c>, the arrow operator (XPath 3.1).</summary>
    Arrow,

    /// <summary><c>=!&gt;</c>, the mapping arrow operator (XPath 4.0).</summary>
    MappingArrow,

    /// <summary><c>=?&gt;</c>, the method call operator (XPath 4.0).</summary>
    MethodArrow,

    /// <summary><c>-&gt;</c>, the pipeline operator (XPath 4.0).</summary>
    Pipeline,

    /// <summary><c>??</c>, the condition separator of the ternary conditional (XPath 4.0).</summary>
    TernaryThen,

    /// <summary><c>!!</c>, the branch separator of the ternary conditional (XPath 4.0).</summary>
    TernaryElse,

    /// <summary><c>;</c>, the end of a namespace declaration before the expression (XPath 4.0).</summary>
    Semicolon,

    /// <summary><c>:</c>, the separator of a map entry (XPath 3.1).</summary>
    Colon,

    /// <summary>The keyword <c>map</c> before <c>{</c> (XPath 3.1).</summary>
    Map,

    /// <summary>The keyword <c>array</c> before <c>{</c> (XPath 3.1).</summary>
    Array,
}
