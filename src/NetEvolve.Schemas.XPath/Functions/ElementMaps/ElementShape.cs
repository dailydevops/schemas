namespace NetEvolve.Schemas.XPath.Functions.ElementMaps;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// What the elements of one name have in common, and the layout that follows from it (Functions and Operators 4.0, "Creating a
/// conversion plan"). One element alone gives its default layout.
/// </summary>
internal sealed class ElementShape
{
    private bool _any;
    private bool _attributes;
    private bool _content;
    private bool _elements;
    private bool _text;
    private bool _severalChildren;
    private bool _differentNames;
    private bool _repeatedName;
    private TypeInference _type;

    /// <summary>Gets the expanded name of the first child element, the child of a list layout.</summary>
    internal string? Child { get; private set; }

    /// <summary>Gets the type of the simple content; meaningful for the simple layouts only.</summary>
    internal ScalarType Type => _type.Result;

    internal ElementLayout Layout =>
        !_any ? ElementLayout.Mixed
        : !_content
            ? _attributes ? ElementLayout.EmptyPlus
                : ElementLayout.Empty
        : !_elements
            ? _attributes ? ElementLayout.SimplePlus
                : ElementLayout.Simple
        : _text ? ElementLayout.Mixed
        : !_differentNames && _severalChildren
            ? _attributes ? ElementLayout.ListPlus
                : ElementLayout.List
        : !_repeatedName ? ElementLayout.Record
        : ElementLayout.Sequence;

    /// <summary>Adds an element; an element with <c>xsi:nil="true"</c> is ignored, and so are all attributes in the xsi namespace.</summary>
    internal void Add(in XPathNode element)
    {
        if (ElementNames.HasNilAttribute(in element))
        {
            return;
        }

        _any = true;
        for (var a = element.FirstAttribute(); !a.IsEmpty(); a = a.NextAttribute())
        {
            _attributes |= ElementNames.Namespace(in a) != ElementNames.XsiNamespace;
        }

        var hasElements = false;
        var children = 0;
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var child = element.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
        {
            if (child.Kind == XdmNodeKind.Element)
            {
                var name = ElementNames.PlanName(in child);
                Child ??= name;
                _differentNames |= !string.Equals(name, Child, StringComparison.Ordinal);
                _repeatedName |= !names.Add(name);
                _severalChildren |= ++children > 1;
                hasElements = true;
                _content = true;
            }
            else if (child.Kind == XdmNodeKind.Text)
            {
                _text |= !ElementNames.IsWhitespace(child.StringValue());
                _content = true;
            }
        }

        _elements |= hasElements;
        if (!hasElements)
        {
            _type.Add(element.StringValue());
        }
    }
}
