// Copyright (c) Lookup Foundation and Contributors
//
// Permission to use, copy, modify, and distribute this software in
// object code form for any purpose and without fee is hereby granted,
// provided that the above copyright notice appears in all copies and
// that both that copyright notice and the limited warranty and
// restricted rights notice below appear in all supporting
// documentation.
//
// THIS PROGRAM IS PROVIDED "AS IS" AND WITH ALL FAULTS.
// NO IMPLIED WARRANTY OF MERCHANTABILITY OR FITNESS FOR A PARTICULAR USE IS PROVIDED.
// THERE IS NO GUARANTEE THAT THE OPERATION OF THE PROGRAM WILL BE
// UNINTERRUPTED OR ERROR FREE.

using RevitLookup.Abstractions.Relationships;
using ArgumentException = Autodesk.Revit.Exceptions.ArgumentException;

namespace RevitLookup.Relationships;

/// <summary>
///     Collects everything directly related to an element.
/// </summary>
/// <remarks>Requires the Revit API context.</remarks>
public sealed class RelationshipCollector
{
    private readonly Document _document;
    private readonly Element _element;
    private readonly List<string> _failedSources = [];
    private readonly List<RelationshipIssue> _issues = [];
    private readonly List<RelationshipLink> _links = [];

    private RelationshipCollector(Element element)
    {
        _element = element;
        _document = element.Document;
    }

    /// <summary>
    ///     Collects the relationships of the element.
    /// </summary>
    /// <param name="element">The element to explore.</param>
    /// <returns>The relationship graph.</returns>
    [Pure]
    public static RelationshipGraph Collect(Element element)
    {
        var collector = new RelationshipCollector(element);

        // The first relation reported for an element wins, so generic sources go last
        collector.CollectDependencies();
        collector.CollectJoins();
        collector.CollectContent();
        collector.Add("Dependent", "Element.GetDependentElements", RelationshipDirection.Affects, () => element.GetDependentElements(null));

        collector.CollectIssues();

        return RelationshipGraph.Create(CreateNode(element), collector._links, collector._failedSources, collector._issues);
    }

    private void CollectDependencies()
    {
        switch (_element)
        {
            case FamilyInstance instance:
                Add("Nested in", "FamilyInstance.SuperComponent", RelationshipDirection.DependsOn, () => ToIds(instance.SuperComponent));
                Add("Host", "FamilyInstance.Host", RelationshipDirection.DependsOn, () => ToIds(instance.Host));
                break;
            case FamilySymbol symbol:
                Add("Family", "FamilySymbol.Family", RelationshipDirection.DependsOn, () => ToIds(symbol.Family));
                break;
            case Opening opening:
                Add("Host", "Opening.Host", RelationshipDirection.DependsOn, () => ToIds(opening.Host));
                break;
            case IndependentTag tag:
#if REVIT2022_OR_GREATER
                Add("Tagged element", "IndependentTag.GetTaggedLocalElementIds", RelationshipDirection.DependsOn, () => tag.GetTaggedLocalElementIds());
#else
                Add("Tagged element", "IndependentTag.TaggedLocalElementId", RelationshipDirection.DependsOn, () => [tag.TaggedLocalElementId]);
#endif
                break;
            case Dimension dimension:
                Add("Dimensioned element", "Dimension.References", RelationshipDirection.DependsOn, () => GetReferencedIds(dimension.References));
                break;
        }

        Add("Type", "Element.GetTypeId", RelationshipDirection.DependsOn, () => [_element.GetTypeId()]);
        Add("Level", "Element.LevelId", RelationshipDirection.DependsOn, () => [_element.LevelId]);
        Add("Group", "Element.GroupId", RelationshipDirection.DependsOn, () => [_element.GroupId]);
        Add("Owner view", "Element.OwnerViewId", RelationshipDirection.DependsOn, () => [_element.OwnerViewId]);
    }

    private void CollectJoins()
    {
        if (_element is ElementType)
        {
            return;
        }

        Add("Joined geometry", "JoinGeometryUtils.GetJoinedElements", RelationshipDirection.Mutual, () => JoinGeometryUtils.GetJoinedElements(_document, _element));

        if (_element.Location is LocationCurve curve)
        {
            Add("Joined at end", "LocationCurve.ElementsAtJoin", RelationshipDirection.Mutual, () => GetElementsAtJoin(curve));
        }
    }

    private void CollectContent()
    {
        switch (_element)
        {
            case FamilyInstance instance:
                Add("Nested component", "FamilyInstance.GetSubComponentIds", RelationshipDirection.Affects, () => instance.GetSubComponentIds());
                break;
            case HostObject host:
                Add("Insert", "HostObject.FindInserts", RelationshipDirection.Affects, () => host.FindInserts(true, false, true, true));
                break;
            case Group group:
                Add("Group member", "Group.GetMemberIds", RelationshipDirection.Affects, () => group.GetMemberIds());
                break;
            case ElementType type:
                Add("Instance", "FilteredElementCollector", RelationshipDirection.Affects, () => GetInstanceIds(type));
                break;
        }
    }

    private void CollectIssues()
    {
        Check("FamilyInstance.Host", () =>
        {
            // Only this placement always needs a host, for any other placement a missing host can be intended
            if (_element is FamilyInstance { Host: null, SuperComponent: null, Symbol.Family.FamilyPlacementType: FamilyPlacementType.OneLevelBasedHosted })
            {
                _issues.Add(new RelationshipIssue("The family needs a host, but the element has none", "FamilyInstance.Host", []));
            }
        });

        // Revit reports a tag as orphaned only when it lost an element of a linked model
        Check("IndependentTag.IsOrphaned", () =>
        {
            if (_element is IndependentTag { IsOrphaned: true })
            {
                _issues.Add(new RelationshipIssue("The tagged element of the linked model no longer exists", "IndependentTag.IsOrphaned", []));
            }
        });

        Check("SpatialElementTag.IsOrphaned", () =>
        {
            if (_element is SpatialElementTag { IsOrphaned: true })
            {
                _issues.Add(new RelationshipIssue("The tagged element of the linked model no longer exists", "SpatialElementTag.IsOrphaned", []));
            }
        });

        Check("BuiltInParameter.IFC_GUID", CollectSharedIfcGuid);
        Check("Document.GetWarnings", CollectWarnings);
    }

    private void CollectSharedIfcGuid()
    {
        if (GetKind(_element) is RelationshipNodeKind.View or RelationshipNodeKind.Internal)
        {
            return;
        }

        var duplicates = IfcGuidReader.FindDuplicates(_element);
        if (duplicates.Count > 0)
        {
            var ids = string.Join(", ", duplicates.Take(5).Select(static element => element.Id.ToString()));
            var rest = duplicates.Count > 5 ? $" and {duplicates.Count - 5} more" : string.Empty;
            _issues.Add(new RelationshipIssue(
                $"Same IFC GUID as element {ids}{rest}, which can happen when an element is copied. An IFC export gives it to one of them only.",
                _element is ElementType ? "BuiltInParameter.IFC_TYPE_GUID" : "BuiltInParameter.IFC_GUID",
                duplicates.Select(static element => CreateNode(element)).ToArray()));
        }
    }

    private void CollectWarnings()
    {
        foreach (var warning in _document.GetWarnings())
        {
            using (warning)
            {
                var elementIds = warning.GetFailingElements().Concat(warning.GetAdditionalElements()).Distinct().ToArray();
                if (!elementIds.Contains(_element.Id))
                {
                    continue;
                }

                var nodes = elementIds
                    .Where(elementId => elementId != _element.Id)
                    .Select(elementId => _document.GetElement(elementId))
                    .Where(static element => element is not null)
                    .Select(static element => CreateNode(element))
                    .ToArray();

                _issues.Add(new RelationshipIssue(warning.GetDescriptionText(), "Document.GetWarnings", nodes));
            }
        }
    }

    private void Check(string apiSource, Action check)
    {
        try
        {
            check();
        }
        catch (Exception)
        {
            // An unreadable check must not pass for a healthy element, the graph reports it
            _failedSources.Add(apiSource);
        }
    }

    private void Add(string relation, string apiSource, RelationshipDirection direction, Func<IEnumerable<ElementId>> resolver)
    {
        try
        {
            foreach (var elementId in resolver())
            {
                if (_document.GetElement(elementId) is { } target)
                {
                    _links.Add(new RelationshipLink(CreateNode(target), relation, apiSource, direction));
                }
                else if (direction == RelationshipDirection.DependsOn && elementId.Compare(ElementId.InvalidElementId) > 0)
                {
                    // Negative ids are built into Revit and have no element
                    _issues.Add(new RelationshipIssue($"{relation} points to element {elementId}, which does not exist", apiSource, []));
                }
            }
        }
        catch (ArgumentException)
        {
            // The member does not apply to this kind of element
        }
        catch (Exception)
        {
            // One failed member must not hide the others, the graph reports it
            _failedSources.Add(apiSource);
        }
    }

    private IEnumerable<ElementId> GetInstanceIds(ElementType type)
    {
        var rule = ParameterFilterRuleFactory.CreateEqualsRule(new ElementId(BuiltInParameter.ELEM_TYPE_PARAM), type.Id);
        return new FilteredElementCollector(_document)
            .WhereElementIsNotElementType()
            .WherePasses(new ElementParameterFilter(rule))
            .ToElementIds();
    }

    private static IEnumerable<ElementId> GetElementsAtJoin(LocationCurve curve)
    {
        var elementIds = new List<ElementId>();
        for (var end = 0; end < 2; end++)
        {
            foreach (Element element in curve.get_ElementsAtJoin(end))
            {
                elementIds.Add(element.Id);
            }
        }

        return elementIds;
    }

    private static IEnumerable<ElementId> GetReferencedIds(ReferenceArray references)
    {
        var elementIds = new List<ElementId>();
        foreach (Reference reference in references)
        {
            elementIds.Add(reference.ElementId);
        }

        return elementIds;
    }

    private static IEnumerable<ElementId> ToIds(Element? element)
    {
        return element is null ? [] : [element.Id];
    }

    private static RelationshipNode CreateNode(Element element)
    {
        var category = element.Category?.Name ?? element.GetType().Name;
        var id = element.Id.ToString();
        var name = element.Name;

        return new RelationshipNode(element, element.UniqueId, string.IsNullOrEmpty(name) ? $"{category} {id}" : name, category, id, GetKind(element));
    }

    private static RelationshipNodeKind GetKind(Element element)
    {
        return element switch
        {
            View or Viewport => RelationshipNodeKind.View,
            SunAndShadowSettings => RelationshipNodeKind.Internal,
            { Category: null } => RelationshipNodeKind.Internal,
            { Category.CategoryType: CategoryType.Model } => RelationshipNodeKind.Model,
            { Category.CategoryType: CategoryType.Annotation } => RelationshipNodeKind.Annotation,
            _ => RelationshipNodeKind.Other
        };
    }
}
