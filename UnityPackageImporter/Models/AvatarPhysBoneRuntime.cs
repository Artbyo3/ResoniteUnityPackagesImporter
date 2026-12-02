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

public static class AvatarPhysBoneRuntime
{
    internal static async Task BuildAsync(
        AvatarPhysBonePlan plan,
        Slot avatarRoot,
        IReadOnlyDictionary<ulong, IUnityObject> unityObjects,
        UnityProjectImporter project,
        CancellationToken token = default,
        AuthoredAppearanceSnapshot? authoredSnapshot = null,
        bool attachColliders = false)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(avatarRoot);
        ArgumentNullException.ThrowIfNull(unityObjects);
        ArgumentNullException.ThrowIfNull(project);
        token.ThrowIfCancellationRequested();

        if (!plan.CanBuild || plan.Bones.Count == 0) return;

        await default(ToWorld);
        token.ThrowIfCancellationRequested();


        Slot? ResolveSlot(long fileId) =>
            RuntimeSlotResolver.ResolveOwnedSlot(fileId, avatarRoot, unityObjects, authoredSnapshot);


        var createdColliders = new Dictionary<long, List<DynamicBoneSphereCollider>>();

        if (attachColliders)
        {
            foreach (var colDef in plan.Colliders)
            {
                token.ThrowIfCancellationRequested();
                if (colDef.InsideBounds || colDef.ShapeType == 2) continue;
                Slot? targetSlot = ResolveSlot(colDef.RootTransformId) ?? ResolveSlot(colDef.GameObjectId);
                if (targetSlot == null || targetSlot.IsDestroyed) continue;

                Slot colliderHolder = targetSlot;
                bool hasPosition = Math.Abs(colDef.Position.X) > 0.0001f ||
                                   Math.Abs(colDef.Position.Y) > 0.0001f ||
                                   Math.Abs(colDef.Position.Z) > 0.0001f;
                floatQ normalizedRotation = NormalizeRotation(colDef.Rotation);
                bool hasRotation = Math.Abs(normalizedRotation.w) < 0.9999f ||
                                   Math.Abs(normalizedRotation.x) > 0.0001f ||
                                   Math.Abs(normalizedRotation.y) > 0.0001f ||
                                   Math.Abs(normalizedRotation.z) > 0.0001f;

                if (hasPosition || hasRotation)
                {
                    colliderHolder = targetSlot.AddSlot("PhysBoneColliderOffset", false);
                    colliderHolder.LocalPosition = new float3(colDef.Position.X, colDef.Position.Y, colDef.Position.Z);
                    colliderHolder.LocalRotation = normalizedRotation;
                }

                float[] offsets = colDef.ShapeType == 1
                    ? PhysBoneTuning.CapsuleSphereOffsets(colDef.Radius, colDef.Height)
                    : new[] { 0f };
                var spheres = new List<DynamicBoneSphereCollider>(offsets.Length);
                foreach (float yOffset in offsets)
                {
                    Slot sphereSlot = offsets.Length == 1
                        ? colliderHolder
                        : AddChildOffsetSlot(colliderHolder, "PhysBoneCapsuleSegment", new float3(0f, yOffset, 0f));
                    var sphere = sphereSlot.AttachComponent<DynamicBoneSphereCollider>();
                    sphere.Radius.Value = colDef.Radius;
                    spheres.Add(sphere);
                }
                createdColliders[colDef.ComponentId] = spheres;
            }
        }

        var allRootSlots = plan.Bones
            .Select(bone => ResolveSlot(bone.RootTransformId) ?? ResolveSlot(bone.GameObjectId))
            .Where(slot => slot != null && !slot.IsDestroyed)
            .ToHashSet()!;
        var claimedBoneSlots = new HashSet<Slot>();

        foreach (var boneDef in plan.Bones)
        {
            token.ThrowIfCancellationRequested();
            Slot? rootBoneSlot = ResolveSlot(boneDef.RootTransformId) ?? ResolveSlot(boneDef.GameObjectId);
            if (rootBoneSlot == null || rootBoneSlot.IsDestroyed ||
                claimedBoneSlots.Contains(rootBoneSlot) ||
                rootBoneSlot.Rotation_Field.IsDriven || rootBoneSlot.Rotation_Field.IsLinked)
                continue;


            var ignoredSlots = new HashSet<Slot>();
            foreach (long ignoreId in boneDef.IgnoreTransformIds)
            {
                Slot? ignSlot = ResolveSlot(ignoreId);
                if (ignSlot != null && !ignSlot.IsDestroyed)
                    ignoredSlots.Add(ignSlot);
            }

            bool CanIncludeBone(Slot slot) =>
                !ignoredSlots.Contains(slot) &&
                (slot == rootBoneSlot || !allRootSlots.Contains(slot)) &&
                !claimedBoneSlots.Contains(slot) &&
                !slot.Rotation_Field.IsDriven &&
                !slot.Rotation_Field.IsLinked;

            if (PhysBoneTuning.HasNonZeroEndpoint(boneDef.EndpointPosition))
            {
                var terminals = CollectTerminalSlots(rootBoneSlot, CanIncludeBone);
                var endpoint = new float3(boneDef.EndpointPosition.X, boneDef.EndpointPosition.Y, boneDef.EndpointPosition.Z);
                foreach (var terminal in terminals)
                    AddChildOffsetSlot(terminal, "PhysBoneEndpoint", endpoint);
            }

            var chain = rootBoneSlot.AttachComponent<DynamicBoneChain>();
            chain.BaseBoneRadius.Value = boneDef.Radius;
            chain.IsGrabbable.Value = boneDef.AllowGrabbing;
            chain.SimulateTerminalBones.Value = true;
            chain.DynamicPlayerCollision.Value = boneDef.AllowCollision;
            chain.CollideWithOwnBody.Value = false;

            if (attachColliders)
            {
                foreach (long colId in boneDef.ColliderIds)
                {
                    if (createdColliders.TryGetValue(colId, out var colliderComps))
                    {
                        foreach (var sphereCol in colliderComps)
                            chain.StaticColliders.Add(sphereCol);
                    }
                }
            }


            chain.SetupFromChildren(rootBoneSlot, false, CanIncludeBone);

            var boneSlots = chain.Bones.Select(bone => bone.BoneSlot.Target).Where(slot => slot != null).ToHashSet();
            foreach (var slot in boneSlots)
                claimedBoneSlots.Add(slot);
            var lengths = boneSlots.Where(slot => slot.Parent != null && boneSlots.Contains(slot.Parent))
                .Select(slot => MathX.Distance(slot.GlobalPosition, slot.Parent.GlobalPosition))
                .Where(length => float.IsFinite(length) && length > 0f)
                .ToArray();
            if (lengths.Length == 0 && boneDef.Gravity != 0f)
                UnityPackageImporter.Warn($"PhysBone {boneDef.ComponentId} has no measurable bone length; its gravity is not applied.");
            var settings = PhysBoneTuning.Map(boneDef with { Gravity = lengths.Length == 0 ? 0f : boneDef.Gravity },
                lengths.Length == 0 ? 1f : lengths.Average());
            chain.Elasticity.Value = settings.Elasticity;
            chain.Damping.Value = settings.Damping;
            chain.Inertia.Value = settings.Inertia;
            chain.Stiffness.Value = settings.Stiffness;
            chain.Gravity.Value = new float3(0f, -settings.GravityAcceleration, 0f);
        }

        await default(ToWorld);
    }

    private static Slot AddChildOffsetSlot(Slot parent, string name, float3 localPosition)
    {
        var child = parent.AddSlot(name, false);
        child.LocalPosition = localPosition;
        return child;
    }

    private static List<Slot> CollectTerminalSlots(Slot root, Func<Slot, bool> canInclude)
    {
        var terminals = new List<Slot>();
        var queue = new Queue<Slot>();
        var visited = new HashSet<Slot>();
        queue.Enqueue(root);
        visited.Add(root);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            var children = current.Children
                .Where(child => child != null && !child.IsDestroyed && canInclude(child) && !visited.Contains(child))
                .ToList();
            if (children.Count == 0)
            {
                terminals.Add(current);
                continue;
            }
            foreach (var child in children)
            {
                visited.Add(child);
                queue.Enqueue(child);
            }
        }
        return terminals;
    }

    private static floatQ NormalizeRotation((float X, float Y, float Z, float W) q)
    {
        float normSq = q.X * q.X + q.Y * q.Y + q.Z * q.Z + q.W * q.W;
        if (!float.IsFinite(normSq) || normSq < 1e-8f)
            return floatQ.Identity;
        float inv = 1f / MathF.Sqrt(normSq);
        return new floatQ(q.X * inv, q.Y * inv, q.Z * inv, q.W * inv);
    }
}
