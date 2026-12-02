#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Elements.Core;
using FrooxEngine;
using FrooxEngine.CommonAvatar;
using Renderite.Shared;
using UnityPackageImporter.FrooxEngineRepresentation;
using UnityGameObject = UnityPackageImporter.FrooxEngineRepresentation.GameObjectTypes.GameObject;
using UnitySkin = UnityPackageImporter.FrooxEngineRepresentation.GameObjectTypes.SkinnedMeshRenderer;

namespace UnityPackageImporter.Models;

internal static class AvatarBehaviorRuntime
{
    internal static async Task BuildAsync(
        AvatarBehaviorPlan plan,
        Slot avatarRoot,
        IReadOnlyDictionary<ulong, IUnityObject> unityObjects,
        CancellationToken token = default,
        AuthoredAppearanceSnapshot? authoredSnapshot = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(avatarRoot);
        ArgumentNullException.ThrowIfNull(unityObjects);
        token.ThrowIfCancellationRequested();

        if (!plan.CanBuild || (plan.BreathingBindings.Count == 0 && plan.BlinkingBindings.Count == 0 &&
            plan.TalkingBindings.Count == 0 && plan.VisemeBindings.Count == 0 && !plan.BlinkSuppressed &&
            plan.MeshSettingsBindings.Count == 0 && plan.VisibleInFirstPersonObjectIds.Count == 0 &&
            !plan.FloorAdjustmentY.HasValue && plan.BoneConstraintBindings.Count == 0 && plan.WorldConstraintBindings.Count == 0 &&
            plan.MoveToBindings.Count == 0 && plan.WorldFixedBindings.Count == 0 && plan.WorldScaleBindings.Count == 0))
            return;

        await default(ToWorld);
        token.ThrowIfCancellationRequested();

        if (avatarRoot.IsDestroyed || avatarRoot.GetComponentInParents<AvatarRoot>() == null)
            return;

        Slot? ResolveSlot(long fileId) =>
            RuntimeSlotResolver.ResolveOwnedSlot(fileId, avatarRoot, unityObjects, authoredSnapshot);

        if (plan.BlinkingBindings.Count > 0)
            UnityPackageImporter.Warn($"VRCFury Blinking ({plan.BlinkingBindings.Count} binding(s)) is not yet wired to a native eye driver and was skipped.");


        if (plan.BreathingBindings.Count > 0)
        {
            Slot? breathingRoot = null;
            foreach (var breathing in plan.BreathingBindings)
            {
                token.ThrowIfCancellationRequested();
                if (breathing.Mode == AvatarBreathingTargetMode.BlendShape)
                {
                    UnitySkin? skin = null;
                    if (breathing.TargetRendererFileId != 0 &&
                        unityObjects.TryGetValue(unchecked((ulong)breathing.TargetRendererFileId), out var obj) &&
                        obj is UnitySkin uSkin)
                    {
                        skin = uSkin;
                    }
                    else
                    {
                        foreach (var uObj in unityObjects.Values)
                        {
                            if (uObj is UnitySkin candidate && candidate.createdMeshRenderer != null &&
                                !candidate.createdMeshRenderer.IsDestroyed &&
                                PreparedImportItem.Contains(avatarRoot, candidate.createdMeshRenderer.Slot) &&
                                candidate.createdMeshRenderer.BlendShapeIndex(breathing.TargetBlendShape) >= 0)
                            {
                                skin = candidate;
                                break;
                            }
                        }
                    }

                    if (skin?.createdMeshRenderer != null && !skin.createdMeshRenderer.IsDestroyed)
                    {
                        int shapeIdx = skin.createdMeshRenderer.BlendShapeIndex(breathing.TargetBlendShape);
                        if (shapeIdx >= 0 && shapeIdx < skin.createdMeshRenderer.BlendShapeWeights.Count)
                        {
                            var field = skin.createdMeshRenderer.BlendShapeWeights.GetElement(shapeIdx);
                            if (!field.IsDriven && !field.IsLinked)
                            {
                                breathingRoot ??= avatarRoot.AddSlot("Breathing Driver");
                                var driver = breathingRoot.AttachComponent<TimeSineDriver>();
                                driver.Speed.Value = breathing.AngularSpeed;
                                driver.Min.Value = breathing.MinWeight / 100f;
                                driver.Max.Value = breathing.MaxWeight / 100f;
                                driver.Target.ForceLink(field);
                            }
                        }
                    }
                }
                else if (breathing.Mode == AvatarBreathingTargetMode.BoneScale)
                {
                    Slot? boneSlot = ResolveSlot(breathing.TargetObjectFileId);

                    if (boneSlot != null &&
                        !boneSlot.Scale_Field.IsDriven && !boneSlot.Scale_Field.IsLinked)
                    {
                        breathingRoot ??= avatarRoot.AddSlot("Breathing Driver");
                        float3 baseline = boneSlot.LocalScale;
                        var scaleDriver = breathingRoot.AttachComponent<Float3Driver>();
                        Sync<float> DriveAxis(float baselineValue)
                        {
                            var value = breathingRoot.AttachComponent<ValueField<float>>();
                            value.Value.Value = baselineValue;
                            var driver = breathingRoot.AttachComponent<TimeSineDriver>();
                            driver.Speed.Value = breathing.AngularSpeed;
                            driver.Min.Value = baselineValue;
                            driver.Max.Value = baselineValue * 1.05f;
                            driver.Target.ForceLink(value.Value);
                            return value.Value;
                        }
                        scaleDriver.X.Target = DriveAxis(baseline.x);
                        scaleDriver.Y.Target = DriveAxis(baseline.y);
                        scaleDriver.Z.Target = DriveAxis(baseline.z);
                        scaleDriver.Target.ForceLink(boneSlot.Scale_Field);
                    }
                }
            }
        }


        if (plan.TalkingBindings.Count > 0)
            UnityPackageImporter.Warn($"VRCFury Talking ({plan.TalkingBindings.Count} binding(s)) is not yet wired to a native voice source and was skipped.");


        if (plan.VisemeBindings.Count > 0)
            UnityPackageImporter.Warn($"VRCFury Visemes override ({plan.VisemeBindings.Count} binding(s)) is not yet wired natively and was skipped.");


        if (plan.MeshSettingsBindings.Count > 0)
        {
            foreach (var meshSetting in plan.MeshSettingsBindings)
            {
                token.ThrowIfCancellationRequested();
                UnitySkin? skin = null;
                if (meshSetting.TargetRendererFileId != 0 &&
                    unityObjects.TryGetValue(unchecked((ulong)meshSetting.TargetRendererFileId), out var obj) &&
                    obj is UnitySkin uSkin)
                {
                    skin = uSkin;
                }

                if (skin?.createdMeshRenderer != null && !skin.createdMeshRenderer.IsDestroyed)
                {
                    if (meshSetting.SetBounds)
                    {
                        skin.createdMeshRenderer.BoundsComputeMethod.Value = SkinnedBounds.Static;
                    }
                }
            }
        }


        if (plan.VisibleInFirstPersonObjectIds.Count > 0)
            UnityPackageImporter.Warn($"First-person visibility ({plan.VisibleInFirstPersonObjectIds.Count} object(s)) is not yet wired to a native Resonite visibility component and was skipped.");


        if (plan.FloorAdjustmentY.HasValue && Math.Abs(plan.FloorAdjustmentY.Value) > 0.0001f)
        {
            var bipedRig = avatarRoot.GetComponentInChildren<BipedRig>();
            if (bipedRig != null)
            {
                var hips = bipedRig.TryGetBone(BodyNode.Hips);
                if (hips != null)
                {
                    hips.LocalPosition += new float3(0f, plan.FloorAdjustmentY.Value, 0f);
                }
            }
        }

        if (plan.BoneConstraintBindings.Count > 0)
        {
            var bipedRig = avatarRoot.GetComponentInChildren<BipedRig>();
            foreach (var bc in plan.BoneConstraintBindings)
            {
                token.ThrowIfCancellationRequested();
                Slot? targetSlot = ResolveSlot(bc.TargetObjectFileId);
                if (targetSlot == null) continue;

                var bodyNode = ModularAvatarAttachmentInstaller.MapUnityHumanoidBone(bc.HumanoidBone);
                if (bodyNode == BodyNode.NONE)
                {
                    UnityPackageImporter.Warn($"Skipping BoneConstraint on '{targetSlot.Name}' with unmapped humanoid bone index {bc.HumanoidBone}.");
                    continue;
                }

                var targetBoneSlot = bipedRig?.TryGetBone(bodyNode);
                if (targetBoneSlot == null || targetBoneSlot.IsDestroyed || targetBoneSlot == targetSlot) continue;

                if (targetSlot.Position_Field.IsDriven || targetSlot.Position_Field.IsLinked ||
                    targetSlot.Rotation_Field.IsDriven || targetSlot.Rotation_Field.IsLinked)
                {
                    UnityPackageImporter.Warn($"Skipping BoneConstraint on '{targetSlot.Name}' because its transform field is already driven.");
                    continue;
                }

                var offsetProxy = targetBoneSlot.AddSlot("BoneConstraintOffset_" + targetSlot.Name, false);
                offsetProxy.GlobalPosition = targetSlot.GlobalPosition;
                offsetProxy.GlobalRotation = targetSlot.GlobalRotation;
                var copy = targetSlot.AttachComponent<CopyGlobalTransform>();
                copy.Source.Target = offsetProxy;
            }
        }


        if (plan.WorldConstraintBindings.Count > 0)
            UnityPackageImporter.Warn($"VRCFury WorldConstraint ({plan.WorldConstraintBindings.Count} binding(s)) is not yet supported natively and was skipped.");


        if (plan.MoveToBindings.Count > 0)
        {
            var bipedRig = avatarRoot.GetComponentInChildren<BipedRig>();
            foreach (var mt in plan.MoveToBindings)
            {
                token.ThrowIfCancellationRequested();
                Slot? sourceSlot = ResolveSlot(mt.SourceObjectFileId);
                if (sourceSlot == null) continue;

                Slot? destSlot = mt.DestinationObjectFileId != 0 ? ResolveSlot(mt.DestinationObjectFileId) : null;
                if (destSlot == null && mt.HumanoidBone >= 0 && bipedRig != null)
                {
                    var bodyNode = ModularAvatarAttachmentInstaller.MapUnityHumanoidBone(mt.HumanoidBone);
                    if (bodyNode != BodyNode.NONE)
                        destSlot = bipedRig.TryGetBone(bodyNode);
                    else
                        UnityPackageImporter.Warn($"Skipping MoveTo on '{sourceSlot.Name}' with unmapped humanoid bone index {mt.HumanoidBone}.");
                }

                if (destSlot != null && !destSlot.IsDestroyed && destSlot != sourceSlot &&
                    !destSlot.IsChildOf(sourceSlot) && sourceSlot.Parent != destSlot)
                {
                    sourceSlot.SetParent(destSlot, mt.PreserveWorldTransform);
                }
            }
        }


        if (plan.WorldFixedBindings.Count > 0)
            UnityPackageImporter.Warn($"ModularAvatarWorldFixedObject ({plan.WorldFixedBindings.Count} binding(s)) is not yet supported natively and was skipped.");


        if (plan.WorldScaleBindings.Count > 0)
        {
            foreach (var ws in plan.WorldScaleBindings)
            {
                token.ThrowIfCancellationRequested();
                Slot? targetSlot = ResolveSlot(ws.TargetObjectFileId);
                if (targetSlot == null) continue;
                if (targetSlot.Scale_Field.IsDriven || targetSlot.Scale_Field.IsLinked)
                {
                    UnityPackageImporter.Warn($"Skipping WorldScale on '{targetSlot.Name}' because its scale field is already driven.");
                    continue;
                }
                var scaleCopy = targetSlot.AttachComponent<CopyGlobalScale>();
                scaleCopy.Source.Target = avatarRoot.Parent ?? avatarRoot;
            }
        }
    }
}
