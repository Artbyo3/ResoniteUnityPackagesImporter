using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UnityPackageImporter.Models;

internal static class SkinBoneMapping
{



    internal static Dictionary<string, T> ResolveNative<T>(IEnumerable<string> meshBoneNames,
        IReadOnlyDictionary<string, T> nativeMapping, Func<IEnumerable<(string Name, T Bone)>> fallback) where T : class
    {
        var names = meshBoneNames.ToArray();
        var result = new Dictionary<string, T>(StringComparer.Ordinal);
        if (nativeMapping != null)
        {
            foreach (var name in names)
            {
                if (!nativeMapping.TryGetValue(name, out var bone) || bone == null)
                    throw ReportFailureDetails.Tag(new InvalidDataException("Native skin mapping has no target for '" + name + "'."),
                        ReportFailureReason.NativeSkinMappingMissing);
                result[name] = bone;
            }
        }
        else if (names.Length > 0)
        {
            var bones = Resolve(names, fallback(), allowUnitySuffix: false);
            for (int i = 0; i < names.Length; i++) result[names[i]] = bones[i];
        }
        return result;
    }

    internal static void Validate<T>(int expectedCount, IEnumerable<T> bones, Func<T, bool> isValid) where T : class
    {
        var targets = bones.ToArray();
        if (targets.Length != expectedCount)
            throw ReportFailureDetails.Tag(new InvalidDataException($"Skin has {targets.Length} bone references; mesh requires {expectedCount}."),
                ReportFailureReason.SkinBoneCountMismatch);
        for (int i = 0; i < targets.Length; i++)
            if (targets[i] == null || !isValid(targets[i]))
                throw ReportFailureDetails.Tag(new InvalidDataException($"Skin bone {i} is missing, destroyed, or outside its imported hierarchy."),
                    ReportFailureReason.SkinBoneInvalid);
    }

    internal static List<(string Name, T Bone)> MergeOverrideCandidates<T>(
        IEnumerable<(string Name, T Bone)> existing,
        IEnumerable<(string Name, T Bone)> overrides) where T : class
    {
        var overrideList = (overrides ?? Array.Empty<(string Name, T Bone)>())
            .Where(item => item.Bone != null)
            .ToList();
        var overrideNames = overrideList
            .Select(item => item.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToHashSet(StringComparer.Ordinal);
        var merged = new List<(string Name, T Bone)>();
        if (existing != null)
        {
            foreach (var item in existing)
            {
                if (item.Bone != null && !overrideNames.Contains(item.Name))
                    merged.Add(item);
            }
        }
        merged.AddRange(overrideList);
        return merged;
    }





    internal static T[] Resolve<T>(IEnumerable<string> meshBoneNames, IEnumerable<(string Name, T Bone)> authored,
        bool allowUnitySuffix = true,
        Func<(int VertexCount, IEnumerable<(int BoneIndex, float Weight)> Influences)> readInfluences = null!) where T : class
    {
        var names = meshBoneNames.ToArray();
        if (names.Any(string.IsNullOrWhiteSpace) || names.Distinct(StringComparer.Ordinal).Count() != names.Length)
            throw ReportFailureDetails.Tag(new InvalidDataException("Skin bone names are empty or duplicated."),
                ReportFailureReason.SkinBoneNamesInvalid);
        var candidates = authored.Where(item => item.Bone != null).ToArray();
        bool[] unused = null!;
        return names.Select((name, index) =>
        {
            var matches = candidates.Where(item => item.Name == name).Select(item => item.Bone).Distinct().ToArray();


            if (matches.Length == 0 && allowUnitySuffix)
                matches = candidates.Where(item => item.Name == name + " 1").Select(item => item.Bone).Distinct().ToArray();
            if (matches.Length == 0 && readInfluences != null)
            {
                if (unused == null)
                {
                    var evidence = readInfluences();
                    unused = FindUnusedBones(names.Length, evidence.VertexCount, evidence.Influences);
                }
                if (unused[index]) return null!;
            }
            if (matches.Length != 1)
                throw ReportFailureDetails.Tag(new InvalidDataException(matches.Length == 0
                    ? "No authored skin bone matches '" + name + "'."
                    : "Several authored skin bones match '" + name + "'."), ReportFailureReason.SkinBoneUnresolved);
            return matches[0];
        }).ToArray();
    }

    private static bool[] FindUnusedBones(int boneCount, int vertexCount,
        IEnumerable<(int BoneIndex, float Weight)> influences)
    {
        if (vertexCount <= 0 || influences == null)
            throw ReportFailureDetails.Tag(new InvalidDataException("Native skin influences are unavailable."),
                ReportFailureReason.NativeSkinInfluencesInvalid);
        var unused = Enumerable.Repeat(true, boneCount).ToArray();
        long expected = (long)vertexCount * 4;
        long observed = 0;
        foreach (var influence in influences)
        {
            if (++observed > expected || !float.IsFinite(influence.Weight) || influence.Weight < 0 ||
                influence.BoneIndex < -1 || influence.BoneIndex >= boneCount ||
                (influence.BoneIndex == -1 && influence.Weight != 0))
                throw ReportFailureDetails.Tag(new InvalidDataException("Native skin influences are malformed."),
                    ReportFailureReason.NativeSkinInfluencesInvalid);
            if (influence.Weight != 0) unused[influence.BoneIndex] = false;
        }
        if (observed != expected)
            throw ReportFailureDetails.Tag(new InvalidDataException("Native skin influences are incomplete."),
                ReportFailureReason.NativeSkinInfluencesInvalid);
        return unused;
    }

    private static readonly Dictionary<string, string> UnityHumanoidToBodyNodeMap = new(StringComparer.OrdinalIgnoreCase)
    {

        ["Hips"] = "Hips",
        ["Spine"] = "Spine",
        ["Chest"] = "Chest",
        ["UpperChest"] = "UpperChest",
        ["Upper Chest"] = "UpperChest",
        ["Neck"] = "Neck",
        ["Head"] = "Head",
        ["LeftEye"] = "LeftEye",
        ["Left Eye"] = "LeftEye",
        ["RightEye"] = "RightEye",
        ["Right Eye"] = "RightEye",
        ["Jaw"] = "Jaw",


        ["LeftShoulder"] = "LeftShoulder",
        ["Left Shoulder"] = "LeftShoulder",
        ["LeftUpperArm"] = "LeftUpperArm",
        ["Left UpperArm"] = "LeftUpperArm",
        ["Left Upper Arm"] = "LeftUpperArm",
        ["LeftLowerArm"] = "LeftLowerArm",
        ["Left LowerArm"] = "LeftLowerArm",
        ["Left Lower Arm"] = "LeftLowerArm",
        ["LeftHand"] = "LeftHand",
        ["Left Hand"] = "LeftHand",
        ["RightShoulder"] = "RightShoulder",
        ["Right Shoulder"] = "RightShoulder",
        ["RightUpperArm"] = "RightUpperArm",
        ["Right UpperArm"] = "RightUpperArm",
        ["Right Upper Arm"] = "RightUpperArm",
        ["RightLowerArm"] = "RightLowerArm",
        ["Right LowerArm"] = "RightLowerArm",
        ["Right Lower Arm"] = "RightLowerArm",
        ["RightHand"] = "RightHand",
        ["Right Hand"] = "RightHand",
        ["LeftUpperLeg"] = "LeftUpperLeg",
        ["Left UpperLeg"] = "LeftUpperLeg",
        ["Left Upper Leg"] = "LeftUpperLeg",
        ["LeftLowerLeg"] = "LeftLowerLeg",
        ["Left LowerLeg"] = "LeftLowerLeg",
        ["Left Lower Leg"] = "LeftLowerLeg",
        ["LeftFoot"] = "LeftFoot",
        ["Left Foot"] = "LeftFoot",
        ["LeftToes"] = "LeftToes",
        ["Left Toes"] = "LeftToes",
        ["RightUpperLeg"] = "RightUpperLeg",
        ["Right UpperLeg"] = "RightUpperLeg",
        ["Right Upper Leg"] = "RightUpperLeg",
        ["RightLowerLeg"] = "RightLowerLeg",
        ["Right LowerLeg"] = "RightLowerLeg",
        ["Right Lower Leg"] = "RightLowerLeg",
        ["RightFoot"] = "RightFoot",
        ["Right Foot"] = "RightFoot",
        ["RightToes"] = "RightToes",
        ["Right Toes"] = "RightToes",


        ["Left Thumb Metacarpal"] = "LeftThumb_Metacarpal",
        ["LeftThumbMetacarpal"] = "LeftThumb_Metacarpal",
        ["Left Thumb Proximal"] = "LeftThumb_Proximal",
        ["LeftThumbProximal"] = "LeftThumb_Proximal",
        ["Left Thumb Intermediate"] = "LeftThumb_Intermediate",
        ["LeftThumbIntermediate"] = "LeftThumb_Intermediate",
        ["Left Thumb Distal"] = "LeftThumb_Distal",
        ["LeftThumbDistal"] = "LeftThumb_Distal",

        ["Left Index Metacarpal"] = "LeftIndexFinger_Metacarpal",
        ["LeftIndexMetacarpal"] = "LeftIndexFinger_Metacarpal",
        ["Left Index Proximal"] = "LeftIndexFinger_Proximal",
        ["LeftIndexProximal"] = "LeftIndexFinger_Proximal",
        ["Left Index Intermediate"] = "LeftIndexFinger_Intermediate",
        ["LeftIndexIntermediate"] = "LeftIndexFinger_Intermediate",
        ["Left Index Distal"] = "LeftIndexFinger_Distal",
        ["LeftIndexDistal"] = "LeftIndexFinger_Distal",

        ["Left Middle Metacarpal"] = "LeftMiddleFinger_Metacarpal",
        ["LeftMiddleMetacarpal"] = "LeftMiddleFinger_Metacarpal",
        ["Left Middle Proximal"] = "LeftMiddleFinger_Proximal",
        ["LeftMiddleProximal"] = "LeftMiddleFinger_Proximal",
        ["Left Middle Intermediate"] = "LeftMiddleFinger_Intermediate",
        ["LeftMiddleIntermediate"] = "LeftMiddleFinger_Intermediate",
        ["Left Middle Distal"] = "LeftMiddleFinger_Distal",
        ["LeftMiddleDistal"] = "LeftMiddleFinger_Distal",

        ["Left Ring Metacarpal"] = "LeftRingFinger_Metacarpal",
        ["LeftRingMetacarpal"] = "LeftRingFinger_Metacarpal",
        ["Left Ring Proximal"] = "LeftRingFinger_Proximal",
        ["LeftRingProximal"] = "LeftRingFinger_Proximal",
        ["Left Ring Intermediate"] = "LeftRingFinger_Intermediate",
        ["LeftRingIntermediate"] = "LeftRingFinger_Intermediate",
        ["Left Ring Distal"] = "LeftRingFinger_Distal",
        ["LeftRingDistal"] = "LeftRingFinger_Distal",

        ["Left Little Metacarpal"] = "LeftPinky_Metacarpal",
        ["LeftLittleMetacarpal"] = "LeftPinky_Metacarpal",
        ["Left Little Proximal"] = "LeftPinky_Proximal",
        ["LeftLittleProximal"] = "LeftPinky_Proximal",
        ["Left Little Intermediate"] = "LeftPinky_Intermediate",
        ["LeftLittleIntermediate"] = "LeftPinky_Intermediate",
        ["Left Little Distal"] = "LeftPinky_Distal",
        ["LeftLittleDistal"] = "LeftPinky_Distal",


        ["Right Thumb Metacarpal"] = "RightThumb_Metacarpal",
        ["RightThumbMetacarpal"] = "RightThumb_Metacarpal",
        ["Right Thumb Proximal"] = "RightThumb_Proximal",
        ["RightThumbProximal"] = "RightThumb_Proximal",
        ["Right Thumb Intermediate"] = "RightThumb_Intermediate",
        ["RightThumbIntermediate"] = "RightThumb_Intermediate",
        ["Right Thumb Distal"] = "RightThumb_Distal",
        ["RightThumbDistal"] = "RightThumb_Distal",

        ["Right Index Metacarpal"] = "RightIndexFinger_Metacarpal",
        ["RightIndexMetacarpal"] = "RightIndexFinger_Metacarpal",
        ["Right Index Proximal"] = "RightIndexFinger_Proximal",
        ["RightIndexProximal"] = "RightIndexFinger_Proximal",
        ["Right Index Intermediate"] = "RightIndexFinger_Intermediate",
        ["RightIndexIntermediate"] = "RightIndexFinger_Intermediate",
        ["Right Index Distal"] = "RightIndexFinger_Distal",
        ["RightIndexDistal"] = "RightIndexFinger_Distal",

        ["Right Middle Metacarpal"] = "RightMiddleFinger_Metacarpal",
        ["RightMiddleMetacarpal"] = "RightMiddleFinger_Metacarpal",
        ["Right Middle Proximal"] = "RightMiddleFinger_Proximal",
        ["RightMiddleProximal"] = "RightMiddleFinger_Proximal",
        ["Right Middle Intermediate"] = "RightMiddleFinger_Intermediate",
        ["RightMiddleIntermediate"] = "RightMiddleFinger_Intermediate",
        ["Right Middle Distal"] = "RightMiddleFinger_Distal",
        ["RightMiddleDistal"] = "RightMiddleFinger_Distal",

        ["Right Ring Metacarpal"] = "RightRingFinger_Metacarpal",
        ["RightRingMetacarpal"] = "RightRingFinger_Metacarpal",
        ["Right Ring Proximal"] = "RightRingFinger_Proximal",
        ["RightRingProximal"] = "RightRingFinger_Proximal",
        ["Right Ring Intermediate"] = "RightRingFinger_Intermediate",
        ["RightRingIntermediate"] = "RightRingFinger_Intermediate",
        ["Right Ring Distal"] = "RightRingFinger_Distal",
        ["RightRingDistal"] = "RightRingFinger_Distal",

        ["Right Little Metacarpal"] = "RightPinky_Metacarpal",
        ["RightLittleMetacarpal"] = "RightPinky_Metacarpal",
        ["Right Little Proximal"] = "RightPinky_Proximal",
        ["RightLittleProximal"] = "RightPinky_Proximal",
        ["Right Little Intermediate"] = "RightPinky_Intermediate",
        ["RightLittleIntermediate"] = "RightPinky_Intermediate",
        ["Right Little Distal"] = "RightPinky_Distal",
        ["RightLittleDistal"] = "RightPinky_Distal",
    };





    internal static string NormalizeUnityHumanoidBoneName(string? boneNameHuman)
    {
        if (string.IsNullOrWhiteSpace(boneNameHuman))
            return string.Empty;

        string trimmed = boneNameHuman.Trim();
        if (UnityHumanoidToBodyNodeMap.TryGetValue(trimmed, out string? mapped))
            return mapped;

        return trimmed.Replace(" ", "");
    }
}
