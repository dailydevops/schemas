namespace NetEvolve.Schemas.Schematron;

using System.Collections.Generic;

/// <summary>
/// An extension instruction that the host registers (#1712): it runs where the instruction element appears in a sequence
/// constructor and the string it returns becomes a text node of the result.
/// </summary>
/// <remarks>
/// Limitation: the attribute values are the literal values of the stylesheet, attribute value templates are not evaluated, and
/// the instruction sees no context item or variable. The instruction must be stateless or thread-safe.
/// </remarks>
/// <param name="attributes">The attributes of the instruction element without a namespace, by local name.</param>
/// <returns>The text to add to the result.</returns>
public delegate string SchematronExtensionInstruction(IReadOnlyDictionary<string, string> attributes);
