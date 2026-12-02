using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Elements.Core;
using FrooxEngine;
using FrooxEngine.FinalIK;
using Renderite.Shared;

namespace UnityPackageImporter.Models;



internal static class HumanoidRigSetup
{
    internal static async Task<ImportedHumanoidRig> SetupAsync(FileImportTaskScene task, Slot FBXRoot)
    {
        if (task == null || FBXRoot == null)
        {
            UnityPackageImporter.Warn("SettupHumanoid skipped: task or FBXRoot was null.");
            return null;
        }

        UnityPackageImporter.Msg("checking if this FBX is a humanoid");
        Slot taskSlot = FBXRoot;



        var instanceMetadata = new MetaDataFile();
        await instanceMetadata.ScanFile(task, FBXRoot);
        await default(ToWorld);
        if (taskSlot.GetComponent<VRIK>() != null) return null;
        return await SetupFromMappedBonesAsync(taskSlot, task.file, instanceMetadata.storagebones);
    }

    internal static async Task<ImportedHumanoidRig> SetupFromAvatarAssetAsync(string assetPath, Slot rootSlot)
    {
        if (string.IsNullOrWhiteSpace(assetPath) || rootSlot == null || rootSlot.IsDestroyed)
            return null;

        await default(ToBackground);
        var parsed = UnityAvatarAssetParser.ParseAssetOrModelMeta(assetPath);
        if (parsed.HumanBones.Count == 0)
            return null;

        await default(ToWorld);
        if (rootSlot.IsDestroyed || rootSlot.GetComponent<VRIK>() != null)
            return null;

        var candidateObjects = rootSlot.GetAllChildren()
            .Where(slot => slot != null && !slot.IsDestroyed &&
                slot.GetComponent<FrooxEngine.SkinnedMeshRenderer>() == null &&
                slot.GetComponent<FrooxEngine.MeshRenderer>() == null)
            .ToArray();
        var mapped = new Dictionary<BodyNode, Slot>();
        foreach (var (boneName, humanName) in parsed.HumanBones)
        {
            BodyNode node = MetaDataFile.HumanoidNameToEnum(humanName);
            if (node == BodyNode.NONE || mapped.ContainsKey(node))
                continue;
            Slot boneSlot = ResolveBoneByTosPath(rootSlot, parsed.BonePaths, boneName)
                ?? ModelBoneIndex<Slot>.FindOwned(candidateObjects, boneName, slot => slot.Name);
            if (boneSlot != null)
                mapped.Add(node, boneSlot);
        }
        if (mapped.Count == 0)
            return null;

        UnityPackageImporter.Msg($"Mapped {mapped.Count} humanoid bone(s) from avatar asset '{System.IO.Path.GetFileName(assetPath)}' on '{rootSlot.Name}'.");
        return await SetupFromMappedBonesAsync(rootSlot, System.IO.Path.GetFileName(assetPath), mapped);
    }

    private static Slot ResolveBoneByTosPath(Slot rootSlot, IReadOnlyList<string> bonePaths, string boneName)
    {
        if (bonePaths == null || bonePaths.Count == 0 || string.IsNullOrEmpty(boneName))
            return null;
        string matchingPath = AvatarConversionScope.Unique(bonePaths.Where(path =>
        {
            int slash = path.LastIndexOf('/');
            string leaf = slash >= 0 ? path.Substring(slash + 1) : path;
            return string.Equals(leaf, boneName, StringComparison.Ordinal);
        }));
        if (string.IsNullOrEmpty(matchingPath))
            return null;
        Slot current = rootSlot;
        foreach (string segment in matchingPath.Split('/'))
        {
            if (string.IsNullOrEmpty(segment)) continue;
            current = AvatarConversionScope.Unique(current.Children.Where(c => !c.IsDestroyed && string.Equals(c.Name, segment, StringComparison.Ordinal)));
            if (current == null) return null;
        }
        return current;
    }

    private static async Task<ImportedHumanoidRig> SetupFromMappedBonesAsync(Slot taskSlot, string label, IReadOnlyDictionary<BodyNode, Slot> mappedBones)
    {
        BipedRig biped = taskSlot.AttachComponent<BipedRig>();
        await default(ToBackground);
        foreach (var boneNode in mappedBones)
        {
            if (boneNode.Key != BodyNode.NONE && boneNode.Value != null)
            {
                await default(ToWorld);
                biped.Bones[boneNode.Key] = boneNode.Value;
                await default(ToBackground);
            }
        }
        await default(ToWorld);




        if (biped.IsBiped) {

            await default(ToWorld);

            Slot parentSlot = taskSlot.Parent ?? taskSlot.World.RootSlot;
            Slot movecenter = parentSlot.AddSlot(taskSlot.Name + " - Move Me With This!");
            movecenter.TRS = taskSlot.TRS;
            taskSlot.SetParent(movecenter);

            Rig rig = taskSlot.GetComponent<Rig>();
            if (rig == null)
            {
                UnityPackageImporter.Msg("rig missing, attaching.");
                UnityPackageImporter.Msg("slot to string is: " + taskSlot.ToString());
                rig = taskSlot.AttachComponent<Rig>();
            }

            UnityPackageImporter.Msg("Finding if we set up VRIK and are biped.");
            if (biped.IsBiped)
            {
                UnityPackageImporter.Msg("We have not set up vrik!");


                await default(ToWorld);
                Slot rootnode = taskSlot;

                UnityPackageImporter.Msg("Registering bones to rig.");
                await default(ToWorld);
                foreach (Slot slot in rootnode.GetAllChildren(false).ToArray())
                {
                    if (null == slot.GetComponent<FrooxEngine.SkinnedMeshRenderer>())
                    {
                        UnityPackageImporter.Msg("adding bone " + slot.Name);
                        rig.Bones.AddUnique(slot);
                    }

                    UnityPackageImporter.Msg("creating bone colliders for bone " + slot.Name);
                    BodyNode node = BodyNode.NONE;
                    try
                    {
                        node = biped.Bones.FirstOrDefault(i => i.Value == slot).Key;
                    }
                    catch (NullReferenceException)
                    {

                    }

                    if (BodyNode.NONE != node)
                    {
                        UnityPackageImporter.Msg("finding length of bone " + slot.Name);
                        float3 v = float3.Zero;
                        UnityPackageImporter.Msg("finding bone length " + slot.Name);
                        foreach (Slot child in slot.Children.ToArray())
                        {
                            float3 globalPoint = child.GlobalPosition;
                            v = slot.GlobalPointToLocal(in globalPoint);
                            if (v.Magnitude > 0.1f)
                            {
                                break;
                            }
                        }
                        foreach (Slot child in slot.Children.ToArray())
                        {
                            await default(ToWorld);
                            float3 globalPoint = child.GlobalPosition;
                            float value = v.Magnitude * 0.125f;
                            float magnitude = v.Magnitude;

                            v = slot.GlobalPointToLocal(in globalPoint);
                            if (v.Magnitude <= 1e-5f)
                            {
                                continue;
                            }
                            float3 localPosition = v * 0.5f;
                            Slot slotcollider = slot.AddSlot(slot.Name + " Collider");
                            slotcollider.LocalPosition = localPosition;
                            floatQ a = floatQ.LookRotation(in v);
                            float3 globalPoint2 = float3.Up;
                            float3 to = float3.Forward;
                            floatQ b = floatQ.FromToRotation(in globalPoint2, in to);
                            slotcollider.LocalRotation = a * b;

                            await default(ToWorld);
                            CapsuleCollider capsuleCollider = slotcollider.AttachComponent<CapsuleCollider>();
                            capsuleCollider.Radius.Value = value;
                            capsuleCollider.Height.Value = magnitude;
                        }
                    }

                }

                await default(ToBackground);

                UnityPackageImporter.Msg("attaching VRIK");
                await default(ToWorld);

                await default(ToBackground);
                UnityPackageImporter.Msg("Initializing VRIK");
                await default(ToWorld);
                Grabbable componentInParents = rootnode.GetComponentInParents<Grabbable>(null, true, false);
                if (componentInParents != null)
                {
                    componentInParents.Destroy();
                }
                VRIK vrik = rootnode.AttachComponent<VRIK>(true, null);
                vrik.Solver.SimulationSpace.Target = rootnode.Parent;
                vrik.Solver.OffsetSpace.Target = rootnode.Parent;

                biped.GuessForwardFlipped();
                try
                {
                    biped.DetectHandRigs();
                }
                catch (Exception e)
                {
                    UnityPackageImporter.Msg("Error when detecting hand rigs for model \"" + label + "\"");
                    UnityPackageImporter.Msg(e.Message,e.StackTrace);
                }
                vrik.Initiate();



                Slot slot3 = biped[BodyNode.Head];
                Slot slot4 = biped[BodyNode.Hips];
                Slot slot5 = biped[BodyNode.LeftHand];
                Slot slot6 = biped[BodyNode.RightHand];
                Slot slot7 = biped[BodyNode.LeftFoot];
                Slot slot8 = biped[BodyNode.RightFoot];
                Slot slot9 = biped.TryGetBone(BodyNode.LeftToes);
                Slot slot10 = biped.TryGetBone(BodyNode.RightToes);
                FrooxInternalBridge.SetupDraggable(slot3, vrik.Solver, vrik.Solver.spine.IKPositionHead, vrik.Solver.spine.IKRotationHead, vrik.Solver.spine.PositionWeight);
                FrooxInternalBridge.SetupDraggable(slot4, vrik.Solver, vrik.Solver.spine.IKPositionPelvis, vrik.Solver.spine.IKRotationPelvis, vrik.Solver.spine.PelvisPositionWeight);
                FrooxInternalBridge.SetupDraggable(slot5, vrik.Solver, vrik.Solver.leftArm.IKPosition, vrik.Solver.leftArm.IKRotation, vrik.Solver.leftArm.PositionWeight);
                FrooxInternalBridge.SetupDraggable(slot6, vrik.Solver, vrik.Solver.rightArm.IKPosition, vrik.Solver.rightArm.IKRotation, vrik.Solver.rightArm.PositionWeight);
                FrooxInternalBridge.SetupDraggable(slot9 ?? slot7, vrik.Solver, vrik.Solver.leftLeg.IKPosition, vrik.Solver.leftLeg.IKRotation, vrik.Solver.leftLeg.PositionWeight);
                FrooxInternalBridge.SetupDraggable(slot10 ?? slot8, vrik.Solver, vrik.Solver.rightLeg.IKPosition, vrik.Solver.rightLeg.IKRotation, vrik.Solver.rightLeg.PositionWeight);
                taskSlot.AttachComponent<DestroyRoot>();
                DynamicVariableSpace avatar = taskSlot.AttachComponent<DynamicVariableSpace>();
                avatar.SpaceName.Value = "Avatar";
                taskSlot.AttachComponent<ObjectRoot>();
                await default(ToBackground);
                return new ImportedHumanoidRig(movecenter, rootnode, vrik);
            }
            else
            {
                UnityPackageImporter.Msg("this prefab is not biped. ");
            }
        }
        else
        {
            UnityPackageImporter.Msg("this prefab is not biped. ");
        }

        await default(ToWorld);
        if (!biped.IsBiped) biped.Destroy();
        await default(ToBackground);
        return null;
    }
}
