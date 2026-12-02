#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Elements.Core;
using FrooxEngine;
using Renderite.Shared;
using UnityPackageImporter.FrooxEngineRepresentation;
using UnityGameObject = UnityPackageImporter.FrooxEngineRepresentation.GameObjectTypes.GameObject;

namespace UnityPackageImporter.Models;

public static class AvatarConstraintRuntime
{
    internal static async Task BuildAsync(
        AvatarConstraintPlan plan,
        Slot avatarRoot,
        IReadOnlyDictionary<ulong, IUnityObject> unityObjects,
        CancellationToken token = default,
        AuthoredAppearanceSnapshot? authoredSnapshot = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(avatarRoot);
        ArgumentNullException.ThrowIfNull(unityObjects);
        token.ThrowIfCancellationRequested();

        if (!plan.CanBuild || plan.Constraints.Count == 0) return;

        await default(ToWorld);
        token.ThrowIfCancellationRequested();

        Slot? ResolveSlot(long fileId) =>
            RuntimeSlotResolver.ResolveOwnedSlot(fileId, avatarRoot, unityObjects, authoredSnapshot);

        foreach (var constraint in plan.Constraints)
        {
            token.ThrowIfCancellationRequested();
            if (!constraint.IsActive || constraint.Weight < 0.001f) continue;

            Slot? targetSlot = ResolveSlot(constraint.TargetTransformId) ?? ResolveSlot(constraint.GameObjectId);
            if (targetSlot == null || targetSlot.IsDestroyed) continue;


            var primarySourceDef = constraint.Sources.OrderByDescending(s => s.Weight).FirstOrDefault();
            if (primarySourceDef == null) continue;

            Slot? sourceSlot = ResolveSlot(primarySourceDef.SourceTransformId);
            if (sourceSlot == null || sourceSlot.IsDestroyed || sourceSlot == targetSlot) continue;

            switch (constraint.Type)
            {
                case AvatarConstraintType.Position:
                case AvatarConstraintType.Rotation:
                case AvatarConstraintType.Parent:
                {
                    bool drivePos = constraint.Type is AvatarConstraintType.Position or AvatarConstraintType.Parent;
                    bool driveRot = constraint.Type is AvatarConstraintType.Rotation or AvatarConstraintType.Parent;
                    if ((drivePos && (targetSlot.Position_Field.IsDriven || targetSlot.Position_Field.IsLinked)) ||
                        (driveRot && (targetSlot.Rotation_Field.IsDriven || targetSlot.Rotation_Field.IsLinked)))
                    {
                        UnityPackageImporter.Warn($"Skipping {constraint.Type} constraint on '{targetSlot.Name}' because its transform field is already driven.");
                        continue;
                    }
                    var offsetProxy = sourceSlot.AddSlot("ConstraintOffset_" + targetSlot.Name, false);
                    offsetProxy.GlobalPosition = targetSlot.GlobalPosition;
                    offsetProxy.GlobalRotation = targetSlot.GlobalRotation;
                    var copy = targetSlot.AttachComponent<CopyGlobalTransform>();
                    copy.Source.Target = offsetProxy;
                    copy.DrivePosition = drivePos;
                    copy.DriveRotation = driveRot;
                    break;
                }
                case AvatarConstraintType.LookAt:
                case AvatarConstraintType.Aim:
                {
                    if (targetSlot.Rotation_Field.IsDriven || targetSlot.Rotation_Field.IsLinked)
                    {
                        UnityPackageImporter.Warn($"Skipping {constraint.Type} constraint on '{targetSlot.Name}' because its rotation field is already driven.");
                        continue;
                    }
                    var lookAt = targetSlot.AttachComponent<LookAt>();
                    lookAt.Target.Target = sourceSlot;
                    lookAt.RotationOffset.Value = new floatQ(constraint.RotationOffset.X, constraint.RotationOffset.Y, constraint.RotationOffset.Z, constraint.RotationOffset.W);
                    break;
                }
                case AvatarConstraintType.Scale:
                {
                    if (targetSlot.Scale_Field.IsDriven || targetSlot.Scale_Field.IsLinked)
                    {
                        UnityPackageImporter.Warn($"Skipping {constraint.Type} constraint on '{targetSlot.Name}' because its scale field is already driven.");
                        continue;
                    }
                    var copyScale = targetSlot.AttachComponent<CopyGlobalScale>();
                    copyScale.Source.Target = sourceSlot;
                    copyScale.NonUniform.Value = true;
                    break;
                }
            }
        }

        await default(ToWorld);
    }
}
