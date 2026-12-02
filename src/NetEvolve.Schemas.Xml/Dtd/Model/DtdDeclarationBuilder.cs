namespace NetEvolve.Schemas.Xml.Dtd.Model;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Validation.Document;

/// <summary>Collects declarations and applies the precedence rule: the first declaration of a name binds, later ones are ignored.</summary>
internal sealed class DtdDeclarationBuilder
{
    private readonly string _name;
    private readonly string? _publicId;
    private readonly string? _systemId;
    private readonly Dictionary<string, DtdElementDeclaration> _elements = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<DtdAttributeDefinition>> _attributes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _attributeNames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DtdEntityDeclaration> _general = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DtdEntityDeclaration> _parameter = new(StringComparer.Ordinal);
    private readonly Dictionary<string, XmlNotation> _notations = new(StringComparer.Ordinal);
    private List<string>? _duplicateNotations;
    private List<DtdEntityDeclaration>? _duplicateEntities;
    private List<(string Element, DtdAttributeDefinition Definition)>? _duplicateAttributes;
    private readonly bool _recordAnomalies;
    private Dictionary<string, DocumentLocation>? _notationLocations;
    private List<DtdAnomaly>? _anomalies;

    /// <summary>Initializes a new instance of the <see cref="DtdDeclarationBuilder"/> class.</summary>
    /// <param name="name">The root element name.</param>
    /// <param name="publicId">The public identifier, or <see langword="null"/>.</param>
    /// <param name="systemId">The system identifier, or <see langword="null"/>.</param>
    /// <param name="recordAnomalies"><see langword="true"/> when the validating pipeline asks for the parse-time facts of design #122, D4 (a dropped second element declaration and the nesting facts the parser reports through <see cref="AddAnomaly"/>).</param>
    internal DtdDeclarationBuilder(string name, string? publicId, string? systemId, bool recordAnomalies = false)
    {
        _name = name;
        _publicId = publicId;
        _systemId = systemId;
        _recordAnomalies = recordAnomalies;
    }

    /// <summary>Gets a value indicating whether the parse-time facts are recorded.</summary>
    internal bool RecordAnomalies => _recordAnomalies;

    /// <summary>Records a parse-time fact when the facts were requested; otherwise does nothing.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="location">Where the construct starts.</param>
    /// <param name="name">The element type name for <see cref="DtdAnomalyKind.ElementRedeclared"/>, otherwise <see langword="null"/>.</param>
    internal void AddAnomaly(DtdAnomalyKind kind, DocumentLocation location, string? name = null)
    {
        if (_recordAnomalies)
        {
            (_anomalies ??= []).Add(new DtdAnomaly(kind, location, name));
        }
    }

    /// <summary>Gets a value indicating whether the declaration names an external subset.</summary>
    internal bool HasExternalSubset => _systemId is not null;

    /// <summary>Gets or sets a value indicating whether a parameter-entity reference was seen.</summary>
    internal bool HasParameterEntityReferences { get; set; }

    /// <summary>Records the skipped reference to an undeclared parameter entity (Entity Declared, production 69).</summary>
    /// <param name="name">The entity name.</param>
    /// <param name="location">Where the reference stands, <see langword="default"/> when the parser did not record locations.</param>
    internal void AddUndeclaredParameterEntityReference(string name, DocumentLocation location = default) =>
        (_anomalies ??= []).Add(new DtdAnomaly(DtdAnomalyKind.UndeclaredParameterEntityReference, location, name));

    /// <summary>Adds an element declaration unless the element is already declared.</summary>
    /// <param name="declaration">The declaration.</param>
    internal void AddElement(DtdElementDeclaration declaration)
    {
        if (!_elements.TryGetValue(declaration.Name, out _))
        {
            _elements.Add(declaration.Name, declaration);
        }
        else
        {
            // Unique Element Type Declaration (section 3.2) is decided from this fact.
            AddAnomaly(DtdAnomalyKind.ElementRedeclared, declaration.Location, declaration.Name);
        }
    }

    /// <summary>Adds an attribute definition unless the element already defines the attribute.</summary>
    /// <param name="element">The element type name.</param>
    /// <param name="definition">The definition.</param>
    internal void AddAttribute(string element, DtdAttributeDefinition definition)
    {
        if (!_attributes.TryGetValue(element, out var list))
        {
            list = [];
            _attributes.Add(element, list);
        }

        if (!_attributeNames.TryGetValue(element, out var names))
        {
            names = new HashSet<string>(StringComparer.Ordinal);
            _attributeNames.Add(element, names);
        }

        if (!names.Add(definition.Name))
        {
            // The optional warning XML5903 is decided from this record; it stays null for a document without a repeat.
            (_duplicateAttributes ??= []).Add((element, definition));

            return;
        }

        list.Add(definition);
    }

    /// <summary>Adds an entity declaration unless the entity of that kind is already declared.</summary>
    /// <param name="declaration">The declaration.</param>
    internal void AddEntity(DtdEntityDeclaration declaration)
    {
        var map = declaration.IsParameter ? _parameter : _general;
        if (!map.TryGetValue(declaration.Name, out _))
        {
            map.Add(declaration.Name, declaration);
        }
        else
        {
            // The optional warning XML5904 is decided from this record; it stays null for a document without a repeat.
            (_duplicateEntities ??= []).Add(declaration);
        }
    }

    /// <summary>Adds a notation unless it is already declared.</summary>
    /// <param name="notation">The notation.</param>
    /// <param name="location">Where the declaration was written, <see langword="default"/> when the parser did not record locations.</param>
    internal void AddNotation(XmlNotation notation, DocumentLocation location = default)
    {
        if (!_notations.TryGetValue(notation.Name, out _))
        {
            _notations.Add(notation.Name, notation);
            if (location.Line != 0)
            {
                (_notationLocations ??= new(StringComparer.Ordinal)).Add(notation.Name, location);
            }
        }
        else
        {
            // Unique Notation Name (section 4.7) is decided from this record; it stays null for a document without a repeat.
            (_duplicateNotations ??= []).Add(notation.Name);
        }
    }

    /// <summary>Gets a value indicating whether a general entity is already declared.</summary>
    /// <param name="name">The entity name.</param>
    /// <returns><see langword="true"/> when declared.</returns>
    internal bool IsGeneralEntityDeclared(string name) => _general.ContainsKey(name);

    /// <summary>Gets the declared parameter entity, if any.</summary>
    /// <param name="name">The entity name.</param>
    /// <param name="entity">The declaration.</param>
    /// <returns><see langword="true"/> when declared.</returns>
    internal bool TryGetParameterEntity(string name, out DtdEntityDeclaration entity) =>
        _parameter.TryGetValue(name, out entity!);

    /// <summary>Creates the model.</summary>
    /// <returns>The declarations.</returns>
    internal DtdDeclarations Build()
    {
        var lists = new Dictionary<string, IReadOnlyList<DtdAttributeDefinition>>(
            _attributes.Count,
            StringComparer.Ordinal
        );
        foreach (var pair in _attributes)
        {
            lists.Add(pair.Key, pair.Value);
        }

        return new DtdDeclarations(
            _name,
            _publicId,
            _systemId,
            HasParameterEntityReferences,
            _elements,
            lists,
            _general,
            _parameter,
            _notations,
            _duplicateNotations,
            _duplicateEntities,
            _duplicateAttributes,
            _anomalies,
            _notationLocations
        );
    }
}
