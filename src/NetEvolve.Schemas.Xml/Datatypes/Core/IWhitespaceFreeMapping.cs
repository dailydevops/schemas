namespace NetEvolve.Schemas.Xml.Datatypes.Core;

/// <summary>
/// Marks a lexical mapping that accepts no XML white space character in any position, for both <c>Check</c> and
/// <c>TryMap</c>. A form it accepts is therefore already normalized in every whitespace mode, so the atomic descriptor
/// can scan the raw form first and skip the normalization pass; a form it rejects takes the unchanged path.
/// </summary>
internal interface IWhitespaceFreeMapping;
