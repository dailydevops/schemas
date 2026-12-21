namespace NetEvolve.Schemas.Xsd.Validation.Annotations;

using System;
using System.Buffers;
using NetEvolve.Schemas.Xsd.Contracts;

/// <summary>
/// The sink that keeps the annotations of one run for reading by ordinal (design #146 DP-18, decision 2): the element records in an
/// array indexed by the ordinal of the element start event, so a lookup is constant time and an element that was never annotated is a gap,
/// and the attribute records in the order they arrive, which is ascending by owner ordinal and attribute index, so a lookup is a binary search.
/// </summary>
/// <remarks>
/// The arrays are allocated on the first record, so a table that no run fed costs one object. One table serves one run; it is not
/// thread-safe while the run writes and is safe for concurrent reads afterwards. Limitation: memory grows with the number of elements up to
/// the highest annotated ordinal and with the number of attributes, bounded only by the size of the input; a consumer that does not need
/// annotations registers no sink.
/// </remarks>
internal sealed class AnnotationTable : IAnnotationSink, IPsviSink
{
    private const int MinimumCapacity = 16;

    private AnnotationRecord[] _elements = [];
    private AnnotationRecord[] _attributes = [];
    private int _attributeCount;
    private int _limit;
    private bool _pooled;
    private IXsdComponent?[]? _elementDeclarations;
    private IXsdComponent?[]? _attributeDeclarations;
    private PsviDetail[]? _elementDetails;
    private PsviDetail[]? _attributeDetails;

    /// <summary>Initializes a new instance of the <see cref="AnnotationTable"/> class without a store for declarations: the default, which costs nothing more than the records.</summary>
    public AnnotationTable() { }

    /// <summary>Initializes a new instance of the <see cref="AnnotationTable"/> class.</summary>
    /// <param name="declarations"><see langword="true"/> to keep the declaration of every annotated element and attribute (PSVI, #90); the stores are then allocated with the records.</param>
    public AnnotationTable(bool declarations)
    {
        if (declarations)
        {
            _elementDeclarations = [];
            _attributeDeclarations = [];
            _elementDetails = [];
            _attributeDetails = [];
        }
    }

    /// <summary>
    /// Creates a table whose record arrays come from the shared array pool, for a consumer that owns the table for a short time and calls
    /// <see cref="Return"/> when it is done, so that the arrays serve the next run instead of becoming garbage.
    /// </summary>
    /// <returns>The table.</returns>
    internal static AnnotationTable Pooled() => new() { _pooled = true };

    /// <summary>Gives the pooled record arrays back and leaves the table empty; the table can be fed again afterwards.</summary>
    internal void Return()
    {
        if (!_pooled)
        {
            return;
        }

        if (_elements.Length > 0)
        {
            ArrayPool<AnnotationRecord>.Shared.Return(_elements, clearArray: true);
            _elements = [];
        }

        if (_attributes.Length > 0)
        {
            ArrayPool<AnnotationRecord>.Shared.Return(_attributes, clearArray: true);
            _attributes = [];
        }

        _attributeCount = 0;
        _limit = 0;
    }

    /// <summary>Gets a value indicating whether the table keeps the declarations of the annotated nodes.</summary>
    public bool HasDeclarations => _elementDeclarations is not null;

    /// <summary>Gets the highest ordinal that an element record was stored for, zero for none.</summary>
    public int ElementOrdinalLimit => _limit;

    /// <summary>Gets the number of attribute records.</summary>
    public int AttributeCount => _attributeCount;

    /// <inheritdoc />
    /// <exception cref="ArgumentOutOfRangeException">The ordinal of the record is less than one.</exception>
    public void Element(in AnnotationRecord record)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(record.Ordinal, 1);

        if (record.Ordinal >= _elements.Length)
        {
            Grow(
                ref _elements,
                Math.Max(MinimumCapacity, Math.Max(_elements.Length * 2, record.Ordinal + 1)),
                _limit + 1
            );
        }

        if (_elementDeclarations is not null && record.Ordinal >= _elementDeclarations.Length)
        {
            Array.Resize(ref _elementDeclarations, _elements.Length);
        }

        _elements[record.Ordinal] = record;
        if (record.Ordinal > _limit)
        {
            _limit = record.Ordinal;
        }
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentOutOfRangeException">The ordinal of the record is less than one or its attribute index is negative.</exception>
    public void Attribute(in AnnotationRecord record)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(record.Ordinal, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(record.AttributeIndex, 0);

        if (_attributeCount == _attributes.Length)
        {
            Grow(ref _attributes, Math.Max(MinimumCapacity, _attributeCount * 2), _attributeCount);
        }

        if (_attributeDeclarations is not null && _attributeCount >= _attributeDeclarations.Length)
        {
            Array.Resize(ref _attributeDeclarations, _attributes.Length);
        }

        _attributes[_attributeCount++] = record;
    }

    // A pooled array may be longer than asked for, which only means more room; a rented array is cleared when it is returned.
    private void Grow(ref AnnotationRecord[] array, int size, int used)
    {
        if (!_pooled)
        {
            Array.Resize(ref array, size);
            return;
        }

        var bigger = ArrayPool<AnnotationRecord>.Shared.Rent(size);
        Array.Copy(array, bigger, Math.Min(used, array.Length));
        if (array.Length > 0)
        {
            ArrayPool<AnnotationRecord>.Shared.Return(array, clearArray: true);
        }

        array = bigger;
    }

    /// <summary>Forgets every record and keeps the arrays, so a consumer that runs many small documents allocates them once.</summary>
    internal void Clear()
    {
        Array.Clear(_elements, 0, Math.Min(_limit + 1, _elements.Length));
        Array.Clear(_attributes, 0, _attributeCount);
        if (_elementDeclarations is not null)
        {
            Array.Clear(_elementDeclarations, 0, _elementDeclarations.Length);
            Array.Clear(_attributeDeclarations!, 0, _attributeDeclarations!.Length);
            Array.Clear(_elementDetails!, 0, _elementDetails!.Length);
            Array.Clear(_attributeDetails!, 0, _attributeDetails!.Length);
        }

        _attributeCount = 0;
        _limit = 0;
    }

    /// <inheritdoc />
    public void ElementDeclaration(int ordinal, IXsdComponent? declaration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ordinal, 1);

        if (_elementDeclarations is null)
        {
            return;
        }

        if (ordinal >= _elementDeclarations.Length)
        {
            Array.Resize(
                ref _elementDeclarations,
                Math.Max(MinimumCapacity, Math.Max(_elementDeclarations.Length * 2, ordinal + 1))
            );
        }

        _elementDeclarations[ordinal] = declaration;
    }

    /// <inheritdoc />
    public void AttributeDeclaration(IXsdComponent? declaration)
    {
        // The declaration belongs to the attribute record that arrived last.
        if (_attributeDeclarations is null || _attributeCount == 0)
        {
            return;
        }

        if (_attributeCount > _attributeDeclarations.Length)
        {
            Array.Resize(ref _attributeDeclarations, _attributes.Length);
        }

        _attributeDeclarations[_attributeCount - 1] = declaration;
    }

    /// <inheritdoc />
    public void ElementDetails(int ordinal, int contextOrdinal, string[]? errorCodes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ordinal, 1);

        if (_elementDetails is null)
        {
            return;
        }

        if (ordinal >= _elementDetails.Length)
        {
            Array.Resize(
                ref _elementDetails,
                Math.Max(MinimumCapacity, Math.Max(_elementDetails.Length * 2, ordinal + 1))
            );
        }

        _elementDetails[ordinal] = new PsviDetail(contextOrdinal, errorCodes);
    }

    /// <inheritdoc />
    public void AttributeDetails(int contextOrdinal, string[]? errorCodes)
    {
        // The details belong to the attribute record that arrived last.
        if (_attributeDetails is null || _attributeCount == 0)
        {
            return;
        }

        if (_attributeCount > _attributeDetails.Length)
        {
            Array.Resize(ref _attributeDetails, _attributes.Length);
        }

        _attributeDetails[_attributeCount - 1] = new PsviDetail(contextOrdinal, errorCodes);
    }

    /// <summary>Gets the validation context and the schema error codes of an annotated node.</summary>
    /// <param name="record">The record of the node.</param>
    /// <returns>The details, empty when the table keeps none and for a node without any.</returns>
    internal PsviDetail DetailOf(in AnnotationRecord record)
    {
        if (_elementDetails is null)
        {
            return default;
        }

        if (!record.IsAttribute)
        {
            return record.Ordinal < _elementDetails.Length ? _elementDetails[record.Ordinal] : default;
        }

        var position = IndexOfAttribute(record.Ordinal, record.AttributeIndex);
        return position >= 0 && position < _attributeDetails!.Length ? _attributeDetails[position] : default;
    }

    /// <summary>Gets the declaration of an annotated node.</summary>
    /// <param name="record">The record of the node.</param>
    /// <returns>The declaration, <see langword="null"/> when the table keeps none and for a node without a declaration.</returns>
    internal IXsdComponent? DeclarationOf(in AnnotationRecord record)
    {
        if (_elementDeclarations is null)
        {
            return null;
        }

        if (!record.IsAttribute)
        {
            return record.Ordinal < _elementDeclarations.Length ? _elementDeclarations[record.Ordinal] : null;
        }

        var position = IndexOfAttribute(record.Ordinal, record.AttributeIndex);
        return position >= 0 && position < _attributeDeclarations!.Length ? _attributeDeclarations[position] : null;
    }

    /// <summary>Gets the record of an element.</summary>
    /// <param name="ordinal">The ordinal of the element start event.</param>
    /// <param name="record">The record.</param>
    /// <returns><see langword="true"/> when the element was annotated.</returns>
    public bool TryGetElement(int ordinal, out AnnotationRecord record)
    {
        if (ordinal < 1 || ordinal >= _elements.Length)
        {
            record = default;
            return false;
        }

        // A gap holds the default record, whose ordinal is zero.
        record = _elements[ordinal];
        return record.Ordinal == ordinal;
    }

    /// <summary>Gets the record of an attribute.</summary>
    /// <param name="ordinal">The ordinal of the owner element.</param>
    /// <param name="index">The index of the attribute among the attributes of the owner.</param>
    /// <param name="record">The record.</param>
    /// <returns><see langword="true"/> when the attribute was annotated.</returns>
    public bool TryGetAttribute(int ordinal, int index, out AnnotationRecord record)
    {
        var position = IndexOfAttribute(ordinal, index);
        if (position < 0)
        {
            record = default;
            return false;
        }

        record = _attributes[position];
        return true;
    }

    private int IndexOfAttribute(int ordinal, int index)
    {
        var low = 0;
        var high = _attributeCount - 1;
        while (low <= high)
        {
            var middle = low + ((high - low) >> 1);
            var candidate = _attributes[middle];
            var order =
                candidate.Ordinal != ordinal
                    ? candidate.Ordinal.CompareTo(ordinal)
                    : candidate.AttributeIndex.CompareTo(index);
            if (order == 0)
            {
                return middle;
            }

            if (order < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return -1;
    }
}
