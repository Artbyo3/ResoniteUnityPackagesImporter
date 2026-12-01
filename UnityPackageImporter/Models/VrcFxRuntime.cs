#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FrooxEngine;
using FrooxEngine.CommonAvatar;
using UnityPackageImporter.FrooxEngineRepresentation;
using UnityGameObject = UnityPackageImporter.FrooxEngineRepresentation.GameObjectTypes.GameObject;
using UnitySkin = UnityPackageImporter.FrooxEngineRepresentation.GameObjectTypes.SkinnedMeshRenderer;

namespace UnityPackageImporter.Models;

internal static class VrcFxRuntime
{
    internal static async Task<Func<VrcMenuControl, Slot, bool>> BuildAsync(VrcFxPlan plan, Slot avatarRoot,
        IReadOnlyDictionary<ulong, IUnityObject> objects, CancellationToken token, AuthoredAppearanceSnapshot? authoredSnapshot)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.CanBuild) throw new InvalidOperationException("FX toggle plan cannot be built.");
        var graph = plan.Graph!;
        await default(ToWorld);
        token.ThrowIfCancellationRequested();
        if (avatarRoot.IsDestroyed || avatarRoot.GetComponentInParents<AvatarRoot>() == null)
            throw new InvalidOperationException("FX toggles require completed native avatar setup.");

        var owned = new OwnedAttachmentTransaction<Slot>();
        var pending = new List<(Action Apply, Action Restore, Func<bool> Valid)>();
        var destinations = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var boolFields = new Dictionary<AvatarParameterId, IField<bool>>();
        var intFields = new Dictionary<AvatarParameterId, IField<int>>();
        bool committed = false;
        try
        {
            var root = avatarRoot.AddSlot("Expression Parameters");
            owned.Track(root);
            foreach (var id in plan.ControlledParameters.OrderBy(item => item.Name, StringComparer.Ordinal))
            {
                var definition = graph.Parameters.Definitions[graph.Parameters.Resolve(id)];
                var slot = root.AddSlot(id.Name);
                if (definition.Type == AvatarParameterType.Bool)
                {
                    var field = slot.AttachComponent<ValueField<bool>>();
                    field.Value.Value = definition.DefaultValue != 0;
                    boolFields.Add(id, field.Value);
                }
                else if (definition.Type == AvatarParameterType.Int)
                {
                    var field = slot.AttachComponent<ValueField<int>>();
                    field.Value.Value = (int)definition.DefaultValue;
                    intFields.Add(id, field.Value);
                }
                else throw new InvalidOperationException("FX parameter type has no native toggle field: " + id.Name);
            }

            var drivers = root.AddSlot("Layer drivers");
            void DriveCondition(Slot host, AvatarWardrobeRule rule, Sync<bool> state)
            {
                if (rule.Conditions.Count != 1 || rule.Conditions[0] is not AvatarParameterCondition condition ||
                    condition.Comparison is not (AvatarParameterComparison.Equal or AvatarParameterComparison.NotEqual))
                    throw new InvalidOperationException("FX rule needs exactly one equality condition.");
                bool invert = condition.Comparison == AvatarParameterComparison.NotEqual;
                if (boolFields.TryGetValue(condition.Parameter, out var boolField))
                {
                    var equality = host.AttachComponent<ValueEqualityDriver<bool>>();
                    equality.TargetValue.Target = boolField;
                    equality.Reference.Value = condition.Value != 0;
                    equality.Invert.Value = invert;
                    equality.Target.ForceLink(state);
                }
                else if (intFields.TryGetValue(condition.Parameter, out var intField))
                {
                    var equality = host.AttachComponent<ValueEqualityDriver<int>>();
                    equality.TargetValue.Target = intField;
                    equality.Reference.Value = (int)condition.Value;
                    equality.Invert.Value = invert;
                    equality.Target.ForceLink(state);
                }
                else throw new InvalidOperationException("FX rule references an undeclared parameter: " + condition.Parameter.Name);
            }

            foreach (var key in graph.Order)
            {
                token.ThrowIfCancellationRequested();
                var rules = graph.RulesFor(key);
                if (rules.Count == 0) continue;
                var baseline = graph.Baselines[key];
                var host = drivers.AddSlot(key.Effect + " " + key.TargetId + " " + key.Property);
                if (key.Effect == InitialAppearanceEffect.Active)
                {
                    objects.TryGetValue(unchecked((ulong)key.TargetId), out var entry);
                    Slot? target = entry is UnityGameObject game ? game.frooxEngineSlot : null;
                    if (authoredSnapshot != null)
                    {
                        if (!authoredSnapshot.TryGetSlot(key.TargetId, out var captured) || target != null && target != captured)
                            throw new InvalidOperationException("FX visibility target disagrees with its captured source instance.");
                        target = captured;
                    }
                    if (target == null || target.IsDestroyed || target == avatarRoot || !PreparedImportItem.Contains(avatarRoot, target))
                        throw new InvalidOperationException("FX visibility target is not an owned child object.");
                    var field = target.ActiveSelf_Field;
                    if (!destinations.Add(field) || field.IsDriven || field.IsLinked)
                        throw new InvalidOperationException("FX visibility target is already driven: " + target.Name);
                    bool before = target.ActiveSelf;
                    var chain = new List<BooleanValueDriver<bool>>();
                    pending.Add((() =>
                    {
                        foreach (var rule in rules)
                        {
                            var driver = host.AttachComponent<BooleanValueDriver<bool>>();
                            driver.TrueValue.Value = rule.Write.Active;
                            if (chain.Count == 0) driver.FalseValue.Value = baseline.Active;
                            else chain[^1].TargetField.ForceLink(driver.FalseValue);
                            DriveCondition(host, rule, driver.State);
                            chain.Add(driver);
                        }
                        chain[^1].TargetField.ForceLink(field);
                    }, () =>
                    {
                        foreach (var driver in chain) if (!driver.IsDestroyed) driver.Destroy();
                        field.Value = before;
                    }, () => !target.IsDestroyed && target.ActiveSelf == before && !field.IsLinked && !field.IsDriven));
                }
                else if (key.Effect == InitialAppearanceEffect.Shape)
                {
                    if (!objects.TryGetValue(unchecked((ulong)key.TargetId), out var entry) || entry is not UnitySkin skin ||
                        skin.IsStaticMesh || skin.createdMeshRenderer == null || skin.createdMeshRenderer.IsDestroyed ||
                        !PreparedImportItem.Contains(avatarRoot, skin.createdMeshRenderer.Slot))
                        throw new InvalidOperationException("FX blendshape target is not an owned skinned renderer.");
                    var renderer = skin.createdMeshRenderer;
                    int index = renderer.BlendShapeIndex(key.Property);
                    if (index < 0 || index >= renderer.BlendShapeWeights.Count)
                        throw new InvalidOperationException("FX blendshape has no exact native destination: " + key.Property);
                    var field = renderer.BlendShapeWeights.GetElement(index);
                    if (!destinations.Add(field) || field.IsDriven || field.IsLinked || !float.IsFinite(field.Value))
                        throw new InvalidOperationException("FX blendshape target is already driven or invalid: " + key.Property);
                    float before = field.Value;
                    var chain = new List<BooleanValueDriver<float>>();
                    pending.Add((() =>
                    {
                        foreach (var rule in rules)
                        {
                            var driver = host.AttachComponent<BooleanValueDriver<float>>();
                            driver.TrueValue.Value = rule.Write.Weight / 100f;
                            if (chain.Count == 0) driver.FalseValue.Value = baseline.Weight / 100f;
                            else chain[^1].TargetField.ForceLink(driver.FalseValue);
                            DriveCondition(host, rule, driver.State);
                            chain.Add(driver);
                        }
                        chain[^1].TargetField.ForceLink(field);
                    }, () =>
                    {
                        foreach (var driver in chain) if (!driver.IsDestroyed) driver.Destroy();
                        field.Value = before;
                    }, () => !renderer.IsDestroyed && renderer.BlendShapeIndex(key.Property) == index &&
                        index < renderer.BlendShapeWeights.Count && ReferenceEquals(renderer.BlendShapeWeights.GetElement(index), field) &&
                        field.Value == before && !field.IsLinked && !field.IsDriven));
                }
                else throw new InvalidOperationException("FX effect has no native runtime adapter: " + key.Effect);
            }
            InitialAppearanceTransaction.Apply(pending, token);
            committed = true;
            owned.Commit();
        }
        catch (Exception failure)
        {
            var failures = new List<Exception> { failure };
            if (committed)
                for (int index = pending.Count - 1; index >= 0; index--)
                    try { pending[index].Restore(); }
                    catch (Exception restore) { failures.Add(restore); }
            failures.AddRange(owned.RollBack(slot => { if (!slot.IsDestroyed) slot.Destroy(); }));
            if (failures.Count > 1) throw new AggregateException(failures);
            throw;
        }

        return (control, itemSlot) =>
        {
            var target = plan.ResolveMenuToggle(control);
            if (target == null) return false;
            if (target.Type == AvatarParameterType.Bool && boolFields.TryGetValue(target.Parameter, out var boolField))
            {
                itemSlot.AttachComponent<ButtonToggle>().TargetValue.Target = boolField;
                return true;
            }
            if (target.Type == AvatarParameterType.Int && intFields.TryGetValue(target.Parameter, out var intField))
            {
                var cycle = itemSlot.AttachComponent<ButtonValueCycle<int>>();
                cycle.TargetValue.Target = intField;
                cycle.Values.Add(target.Value);
                cycle.Values.Add(0);
                return true;
            }
            return false;
        };
    }
}
