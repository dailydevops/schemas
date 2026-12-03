namespace NetEvolve.Schemas.Xsd.Validation.Core;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.SchemaDocuments;
using NetEvolve.Schemas.Xsd.Validation.Entities;
using NetEvolve.Schemas.Xsd.Validation.Ids;

internal sealed partial class StreamingValidator
{
    // The ID and the entity listener exist for a run only when the schema names a type of their check (ListenerDemand, design #146
    // DP-12). An xsi:type may name a built-in type of that check that the schema never names; the listener then joins the run here, at
    // the end of the attributes of that element and before its start event, so it sees the element and everything after it. It
    // misses only what came before, which no type of the schema could have used. A run without xsi:type, or with an xsi:type of any
    // other type, takes one string comparison per element that carries the attribute and allocates nothing.
    private void DemandListeners(XPathQName type)
    {
        if (!string.Equals(type.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal))
        {
            return;
        }

        var ids = type.LocalName is "ID" or "IDREF" or "IDREFS" or "NOTATION";
        var entities = type.LocalName is "ENTITY" or "ENTITIES";
        if (!ids && !entities)
        {
            return;
        }

        for (var i = 0; i < _listeners.Length; i++)
        {
            ids &= _listeners[i] is not IdListener;
            entities &= _listeners[i] is not EntityListener;
        }

        if (!ids && !entities)
        {
            return;
        }

        var added = new List<ValidationListener>(1);
        if (ids)
        {
            added.Add(new IdListener(_assessor, _model.Schema));
        }

        if (entities)
        {
            var listener = new EntityListener(_assessor);
            added.Add(listener);
            Begin(listener);
            if (_declarations is not null)
            {
                listener.Doctype(_declarations);
            }
        }

        InsertListeners(added);
    }
}
