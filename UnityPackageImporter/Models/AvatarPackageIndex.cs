using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace UnityPackageImporter.Models;

public sealed class UnityAssetReference
{
    public long FileId { get; init; }
    public string Guid { get; init; } = "";
    public int Type { get; init; }

    public bool HasGuid => !string.IsNullOrWhiteSpace(Guid) && Guid != "0";
}

public sealed class VrcAnimationLayerReference
{
    public int LayerType { get; init; }
    public bool Enabled { get; init; }
    public bool IsDefault { get; init; }
    public UnityAssetReference AnimatorController { get; init; }
}

public sealed class VrcAvatarDefinition
{
    public string SourcePath { get; init; } = "";
    public long ComponentFileId { get; init; }
    public long GameObjectFileId { get; init; }
    public string GameObjectName { get; init; } = "";
    public string ScriptGuid { get; init; } = "";
    public UnityPosition? ViewPosition { get; init; }
    public UnityAssetReference ExpressionsMenu { get; init; }
    public UnityAssetReference ExpressionParameters { get; init; }
    public AvatarVisemeSettings Visemes { get; init; }
    public AvatarEyeLookSettings EyeLook { get; init; }
    public IReadOnlyList<VrcAnimationLayerReference> BaseAnimationLayers { get; init; } = Array.Empty<VrcAnimationLayerReference>();
    public bool CustomizeAnimationLayers { get; init; }

    public UnityAssetReference FxController =>
        BaseAnimationLayers.FirstOrDefault(layer => layer.LayerType == 5)?.AnimatorController;

    public UnityAssetReference CustomFxController => CustomizeAnimationLayers
        ? BaseAnimationLayers.FirstOrDefault(layer => layer.LayerType == 5 && !layer.IsDefault)?.AnimatorController
        : null;
}


public readonly record struct UnityPosition(float X, float Y, float Z);

public enum ModularAvatarComponentKind
{
    MergeArmature,
    OutfitRoot,
    BoneProxy,
    BlendshapeSync,
    MenuInstaller,
    Parameters,
    ObjectToggle,
    MeshSettings,
    FloorAdjuster,
    VisibleHeadAccessory,
    ConvertConstraints,
    MaterialSwap,
    MoveTo,
    WorldFixedObject,
    WorldScaleObject,
    PBBlocker
}

public sealed class ModularAvatarComponentDefinition
{
    public string SourcePath { get; init; } = "";
    public long ComponentFileId { get; init; }
    public long GameObjectFileId { get; init; }
    public string GameObjectName { get; init; } = "";
    public string ScriptGuid { get; init; } = "";
    public ModularAvatarComponentKind Kind { get; init; }
    public string MergeTargetPath { get; init; } = "";
    public long? MergeTargetObjectFileId { get; init; }
    public long? ArmatureRootFileId { get; init; }
    public string Prefix { get; init; } = "";
    public string Suffix { get; init; } = "";
    public int LockMode { get; init; }
    public bool MangleNames { get; init; }
    public int BindingCount { get; init; }
    public int BoneReference { get; init; } = -1;
    public string BoneProxySubPath { get; init; } = "";
    public int BoneProxyAttachmentMode { get; init; }
    public bool BoneProxyMatchScale { get; init; }
}

public sealed class VrcFuryLinkToTarget
{
    public bool UseBone { get; init; }
    public int Bone { get; init; } = 0;
    public bool UseObj { get; init; }
    public long? ObjFileId { get; init; }
    public string Offset { get; init; } = "";
}

public sealed class VrcFuryArmatureLinkDefinition
{
    public string SourcePath { get; init; } = "";
    public long ComponentFileId { get; init; }
    public long GameObjectFileId { get; init; }
    public string GameObjectName { get; init; } = "";
    public long? PropBoneFileId { get; init; }
    public IReadOnlyList<VrcFuryLinkToTarget> LinkToTargets { get; init; } = Array.Empty<VrcFuryLinkToTarget>();
    public int SerializedVersion { get; init; } = 7;
    public int LinkMode { get; init; } = 4;
    public bool Recursive { get; init; }
    public string RemoveBoneSuffix { get; init; } = "";
    public bool AlignPosition { get; init; }
    public bool AlignRotation { get; init; }
    public bool AlignScale { get; init; }
    public bool AutoScaleFactor { get; init; } = true;
    public bool UseAutomaticRootScaleRatio { get; init; }
    public bool ForceOneWorldScale { get; init; }
    public bool QuantizeAutomaticScaleToPowersOfTen { get; init; }
    public float ExplicitScaleFactor { get; init; } = 1f;
    public bool KeepOffsets { get; init; }
    public IReadOnlyList<(string Code, string Message, bool IsError)> SemanticDiagnostics { get; init; } = Array.Empty<(string, string, bool)>();
}

public sealed class VrcFuryComponentDefinition
{
    public string SourcePath { get; init; } = "";
    public long ComponentFileId { get; init; }
    public long GameObjectFileId { get; init; }
    public string GameObjectName { get; init; } = "";
    public string ScriptGuid { get; init; } = "";
    public string FeatureSummary { get; init; } = "";
    public IReadOnlyList<VrcFuryArmatureLinkDefinition> ArmatureLinks { get; init; } = Array.Empty<VrcFuryArmatureLinkDefinition>();
    public IReadOnlyList<string> UnsupportedFeatures { get; init; } = Array.Empty<string>();
    public bool HasUnsupportedFeatures => UnsupportedFeatures.Count > 0;
}

public sealed class UnityAnimatorDefinition
{
    public string SourcePath { get; init; } = "";
    public long ComponentFileId { get; init; }
    public long GameObjectFileId { get; init; }
    public UnityAssetReference Avatar { get; init; }
}

public sealed class AvatarPackageManifest
{
    public string SourcePath { get; init; } = "";
    public IReadOnlyList<VrcAvatarDefinition> Avatars { get; init; } = Array.Empty<VrcAvatarDefinition>();
    public IReadOnlyList<UnityAnimatorDefinition> Animators { get; init; } = Array.Empty<UnityAnimatorDefinition>();
    public IReadOnlyList<ModularAvatarComponentDefinition> ModularAvatarComponents { get; init; } = Array.Empty<ModularAvatarComponentDefinition>();
    public IReadOnlyList<VrcFuryComponentDefinition> VrcFuryComponents { get; init; } = Array.Empty<VrcFuryComponentDefinition>();

    public bool IsAvatarPrefab => Avatars.Count > 0;
    public bool HasVrcFuryComponents => VrcFuryComponents.Count > 0;
    public bool RequiresAuthoredSnapshot => HasVrcFuryComponents || ModularAvatarComponents.Count > 0 || Avatars.Any(avatar => avatar.CustomFxController != null);
    public IReadOnlyList<VrcFuryArmatureLinkDefinition> AllVrcFuryArmatureLinks =>
        VrcFuryComponents.SelectMany(c => c.ArmatureLinks).ToList();
    public int UnsupportedVrcFuryFeatureCount =>
        VrcFuryComponents.Sum(c => c.UnsupportedFeatures.Count);
    public bool HasUnsupportedVrcFuryFeatures => UnsupportedVrcFuryFeatureCount > 0;




    public bool IsModularAvatarAttachment =>
        Avatars.Count == 0 &&
        ModularAvatarComponents.Any(component => component.Kind == ModularAvatarComponentKind.MergeArmature);



    public bool ShouldSetUpHumanoid => !IsModularAvatarAttachment;
}






public static class AvatarPackageIndex
{

    public const long VrcAvatarDescriptorScriptFileId = 542108242;
    public const string VrcAvatarDescriptorScriptGuid = "67cc4cb7839cd3741b63733d5adf0442";
    public const long VrcHeadChopScriptFileId = -1888410255;
    public const long MonoScriptFileId = 11500000;

    public const string MergeArmatureScriptGuid = "2df373bf91cf30b4bbd495e11cb1a2ec";
    public const string OutfitRootScriptGuid = "1895bf16884f4064f8e9550e7493c205";
    public const string BoneProxyScriptGuid = "42581d8044b64899834d3d515ab3a144";
    public const string BlendshapeSyncScriptGuid = "6fd7cab7d93b403280f2f9da978d8a4f";
    public const string MenuInstallerScriptGuid = "7ef83cb0c23d4d7c9d41021e544a1978";
    public const string ParametersScriptGuid = "71a96d4ea0c344f39e277d82035bf9bd";
    public const string ObjectToggleScriptGuid = "a162bb8ec7e24a5abcf457887f1df3fa";
    public const string MeshSettingsScriptGuid = "560fdafd46c74b2db6422fdf0e7f2363";
    public const string FloorAdjusterScriptGuid = "ba18e6eae93342fd8774b3f3f132928a";
    public const string VisibleHeadAccessoryScriptGuid = "33dac8cfeaeb4c399ddd90597f849f70";
    public const string ConvertConstraintsScriptGuid = "e362b3df8a3d478c82bf5ffe18f622e6";
    public const string MaterialSwapScriptGuid = "b259b73280ead4e4fbbdafc5e29175d1";
    public const string MoveToScriptGuid = "e461f38d38bf4d1b82cb05c09a80e140";
    public const string WorldFixedObjectScriptGuid = "4031d25b90f4435987f6111f6c449553";
    public const string WorldScaleObjectScriptGuid = "945f8e65893a4b679469550785f269a8";
    public const string PBBlockerScriptGuid = "a5bf908a199a4648845ebe2fd3b5a4bd";
    public const string VrcFuryShowInFirstPersonScriptGuid = "7d465e07b92c48db912e2e20f6621536";


    public const string VrcFuryFullScriptGuid = "d9e94e501a2d4c95bff3d5601013d923";
    public const string VrcFuryScriptGuid = "e011eed4b7a4cf848a61cb4f56f3458d";
    public const string VrcFuryLegacyScriptGuid = "46fb26db4e6e4774caee952b7bcfda88";
    public const string VrcFuryTestScriptGuid = "8e6c7102e3a1f7e44a7276dfc5cb1d61";
    public const string VrcFuryArmatureLinkScriptGuid = "1a4502d9220f4186a2f7b71cec18fec3";

    public static readonly HashSet<string> RecognizedVrcFuryScriptGuids = new(StringComparer.OrdinalIgnoreCase)
    {
        VrcFuryFullScriptGuid,
        VrcFuryScriptGuid,
        VrcFuryLegacyScriptGuid,
        VrcFuryTestScriptGuid,
        VrcFuryArmatureLinkScriptGuid,
        VrcFuryShowInFirstPersonScriptGuid
    };

    private static readonly Regex HeaderPattern = new(
        @"^--- !u!(?<class>\d+) &(?<id>-?\d+)(?: stripped)?\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex StrippedHeaderPattern = new(
        @"(?m)^(--- !u!\d+ &-?\d+) stripped[ \t]*(?=\r?$)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex FileIdPattern = new(
        @"fileID:\s*(?<value>-?\d+)", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex GuidPattern = new(
        @"guid:\s*(?<value>[0-9a-fA-F]+)", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex TypePattern = new(
        @"type:\s*(?<value>-?\d+)", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly IReadOnlyDictionary<string, ModularAvatarComponentKind> ModularAvatarScripts =
        new Dictionary<string, ModularAvatarComponentKind>(StringComparer.OrdinalIgnoreCase)
        {
            [MergeArmatureScriptGuid] = ModularAvatarComponentKind.MergeArmature,
            [OutfitRootScriptGuid] = ModularAvatarComponentKind.OutfitRoot,
            [BoneProxyScriptGuid] = ModularAvatarComponentKind.BoneProxy,
            [BlendshapeSyncScriptGuid] = ModularAvatarComponentKind.BlendshapeSync,
            [MenuInstallerScriptGuid] = ModularAvatarComponentKind.MenuInstaller,
            [ParametersScriptGuid] = ModularAvatarComponentKind.Parameters,
            [ObjectToggleScriptGuid] = ModularAvatarComponentKind.ObjectToggle,
            [MeshSettingsScriptGuid] = ModularAvatarComponentKind.MeshSettings,
            [FloorAdjusterScriptGuid] = ModularAvatarComponentKind.FloorAdjuster,
            [VisibleHeadAccessoryScriptGuid] = ModularAvatarComponentKind.VisibleHeadAccessory,
            [ConvertConstraintsScriptGuid] = ModularAvatarComponentKind.ConvertConstraints,
            [MaterialSwapScriptGuid] = ModularAvatarComponentKind.MaterialSwap,
            [MoveToScriptGuid] = ModularAvatarComponentKind.MoveTo,
            [WorldFixedObjectScriptGuid] = ModularAvatarComponentKind.WorldFixedObject,
            [WorldScaleObjectScriptGuid] = ModularAvatarComponentKind.WorldScaleObject,
            [PBBlockerScriptGuid] = ModularAvatarComponentKind.PBBlocker
        };

    public static AvatarPackageManifest ParseFile(string filePath, IReadOnlyDictionary<string, string> prefabs = null)
    {
        if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("A prefab or scene path is required.", nameof(filePath));
        var manifest = ParseText(File.ReadAllText(filePath), filePath);
        if (prefabs != null && File.Exists(filePath))
        {
            string sourceGuid = PrefabVariantResolver.FindSourceGuidInPrefabFile(filePath);
            if (!string.IsNullOrEmpty(sourceGuid))
            {
                var ancestorFiles = PrefabVariantResolver.GetAncestorPrefabFiles(sourceGuid, prefabs);
                var inheritedAvatars = new List<VrcAvatarDefinition>(manifest.Avatars);
                var inheritedAnimators = new List<UnityAnimatorDefinition>(manifest.Animators);
                var inheritedModularAvatar = new List<ModularAvatarComponentDefinition>(manifest.ModularAvatarComponents);
                var inheritedVrcFury = new List<VrcFuryComponentDefinition>(manifest.VrcFuryComponents);

                foreach (var ancestorFile in ancestorFiles)
                {
                    if (File.Exists(ancestorFile))
                    {
                        var ancestorManifest = ParseFile(ancestorFile, prefabs);
                        if (inheritedAvatars.Count == 0 && ancestorManifest.Avatars.Count > 0)
                        {
                            inheritedAvatars.AddRange(ancestorManifest.Avatars);
                        }
                        foreach (var anim in ancestorManifest.Animators)
                        {
                            if (!inheritedAnimators.Any(existing => existing.ComponentFileId == anim.ComponentFileId))
                                inheritedAnimators.Add(anim);
                        }
                        foreach (var mac in ancestorManifest.ModularAvatarComponents)
                        {
                            if (!inheritedModularAvatar.Any(existing => existing.ComponentFileId == mac.ComponentFileId))
                                inheritedModularAvatar.Add(mac);
                        }
                        foreach (var vfc in ancestorManifest.VrcFuryComponents)
                        {
                            if (!inheritedVrcFury.Any(existing => existing.ComponentFileId == vfc.ComponentFileId))
                                inheritedVrcFury.Add(vfc);
                        }
                    }
                }

                if (inheritedAvatars.Count != manifest.Avatars.Count ||
                    inheritedAnimators.Count != manifest.Animators.Count ||
                    inheritedModularAvatar.Count != manifest.ModularAvatarComponents.Count ||
                    inheritedVrcFury.Count != manifest.VrcFuryComponents.Count)
                {
                    return new AvatarPackageManifest
                    {
                        SourcePath = filePath,
                        Avatars = inheritedAvatars,
                        Animators = inheritedAnimators,
                        ModularAvatarComponents = inheritedModularAvatar,
                        VrcFuryComponents = inheritedVrcFury
                    };
                }
            }
        }
        return manifest;
    }

    public static string NormalizeDocumentHeaders(string yaml)
    {
        if (yaml == null) throw new ArgumentNullException(nameof(yaml));
        return StrippedHeaderPattern.Replace(yaml, "$1");
    }

    public static AvatarPackageManifest ParseText(string yaml, string sourcePath = "")
    {
        if (yaml == null) throw new ArgumentNullException(nameof(yaml));

        var documents = SplitDocuments(yaml);
        var gameObjectNames = new Dictionary<long, string>();
        foreach (var document in documents.Where(d => d.ClassId == 1))
        {
            gameObjectNames.TryAdd(document.FileId, ReadScalar(document.Lines, "m_Name") ?? "");
        }
        var skinHierarchy = BuildSkinHierarchy(documents);

        var avatars = new List<VrcAvatarDefinition>();
        var animators = new List<UnityAnimatorDefinition>();
        var modularAvatarComponents = new List<ModularAvatarComponentDefinition>();
        var vrcFuryComponents = new List<VrcFuryComponentDefinition>();

        foreach (var document in documents.Where(document => document.ClassId == 95))
        {
            var gameObject = ReadReference(document.Lines, "m_GameObject");
            var avatar = ReadReference(document.Lines, "m_Avatar");
            if (gameObject == null || gameObject.FileId == 0 || avatar == null || (!avatar.HasGuid && avatar.FileId == 0)) continue;
            animators.Add(new UnityAnimatorDefinition
            {
                SourcePath = sourcePath,
                ComponentFileId = document.FileId,
                GameObjectFileId = gameObject.FileId,
                Avatar = avatar
            });
        }

        foreach (var document in documents.Where(document => document.ClassId == 114))
        {
            var script = ReadReference(document.Lines, "m_Script");
            if (script == null || !script.HasGuid) continue;

            var gameObject = ReadReference(document.Lines, "m_GameObject");
            long gameObjectFileId = gameObject?.FileId ?? 0;
            gameObjectNames.TryGetValue(gameObjectFileId, out string gameObjectName);

            var menu = ReadReference(document.Lines, "expressionsMenu");
            var parameters = ReadReference(document.Lines, "expressionParameters");
            bool hasDescriptorShape = menu != null && parameters != null;


            bool knownDescriptor = script.Guid.Equals(VrcAvatarDescriptorScriptGuid, StringComparison.OrdinalIgnoreCase) &&
                script.FileId == VrcAvatarDescriptorScriptFileId;
            if (knownDescriptor || hasDescriptorShape)
            {
                avatars.Add(new VrcAvatarDefinition
                {
                    SourcePath = sourcePath,
                    ComponentFileId = document.FileId,
                    GameObjectFileId = gameObjectFileId,
                    GameObjectName = gameObjectName ?? "",
                    ScriptGuid = script.Guid,
                    ViewPosition = ReadPosition(document.Lines, "ViewPosition"),
                    ExpressionsMenu = menu,
                    ExpressionParameters = parameters,
                    Visemes = AvatarVisemeSettings.Parse(string.Join("\n", document.Lines)),
                    EyeLook = AvatarEyeLookSettings.Parse(string.Join("\n", document.Lines)),
                    BaseAnimationLayers = ReadAnimationLayers(document.Lines),
                    CustomizeAnimationLayers = ReadInt(document.Lines, "customizeAnimationLayers") == 1
                });
            }

            if (RecognizedVrcFuryScriptGuids.Contains(script.Guid) || HasVrcFuryStructuralSignature(document.Lines))
            {
                var (armatureLinks, unsupportedFeatures) = ReadVrcFuryFeatures(document.Lines, sourcePath, document.FileId, gameObjectFileId, gameObjectName, skinHierarchy);
                string summary = ReadScalar(document.Lines, "content");
                if (string.IsNullOrEmpty(summary) && armatureLinks.Count > 0)
                {
                    summary = "ArmatureLink";
                }
                vrcFuryComponents.Add(new VrcFuryComponentDefinition
                {
                    SourcePath = sourcePath,
                    ComponentFileId = document.FileId,
                    GameObjectFileId = gameObjectFileId,
                    GameObjectName = gameObjectName ?? "",
                    ScriptGuid = script.Guid,
                    FeatureSummary = summary ?? "",
                    ArmatureLinks = armatureLinks,
                    UnsupportedFeatures = unsupportedFeatures
                });
            }

            if (!ModularAvatarScripts.TryGetValue(script.Guid, out var kind)) continue;

            modularAvatarComponents.Add(new ModularAvatarComponentDefinition
            {
                SourcePath = sourcePath,
                ComponentFileId = document.FileId,
                GameObjectFileId = gameObjectFileId,
                GameObjectName = gameObjectName ?? "",
                ScriptGuid = script.Guid,
                Kind = kind,
                MergeTargetPath = ReadNestedScalar(document.Lines, "mergeTarget", "referencePath") ?? "",
                MergeTargetObjectFileId = ReadNestedReference(document.Lines, "mergeTarget", "targetObject")?.FileId,
                ArmatureRootFileId = ReadReference(document.Lines, "armatureRoot")?.FileId,
                Prefix = ReadScalar(document.Lines, "prefix") ?? "",
                Suffix = ReadScalar(document.Lines, "suffix") ?? "",
                LockMode = ReadInt(document.Lines, "LockMode"),
                MangleNames = ReadInt(document.Lines, "mangleNames") != 0,
                BindingCount = CountSequenceEntries(document.Lines, "Bindings"),
                BoneReference = ReadInt(document.Lines, "boneReference", -1),
                BoneProxySubPath = ReadScalar(document.Lines, "subPath") ?? "",
                BoneProxyAttachmentMode = ReadInt(document.Lines, "attachmentMode"),
                BoneProxyMatchScale = ReadInt(document.Lines, "matchScale") != 0
            });
        }

        return new AvatarPackageManifest
        {
            SourcePath = sourcePath,
            Avatars = avatars,
            Animators = animators,
            ModularAvatarComponents = modularAvatarComponents,
            VrcFuryComponents = vrcFuryComponents
        };
    }

    private static IReadOnlyList<UnityYamlDocument> SplitDocuments(string yaml)
    {
        var result = new List<UnityYamlDocument>();
        UnityYamlDocument current = null;

        using var reader = new StringReader(yaml);
        string line;
        while ((line = reader.ReadLine()) != null)
        {
            var header = HeaderPattern.Match(line);
            if (header.Success)
            {
                if (current != null) result.Add(current);
                current = new UnityYamlDocument
                {
                    ClassId = int.Parse(header.Groups["class"].Value, CultureInfo.InvariantCulture),
                    FileId = long.Parse(header.Groups["id"].Value, CultureInfo.InvariantCulture)
                };
                continue;
            }

            current?.Lines.Add(line);
        }

        if (current != null) result.Add(current);
        return result;
    }

    private static int FindField(IReadOnlyList<string> lines, string field)
    {
        string prefix = "  " + field + ":";
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    private static string ReadScalar(IReadOnlyList<string> lines, string field)
    {
        int index = FindField(lines, field);
        if (index < 0) return null;
        int colon = lines[index].IndexOf(':');
        string value = colon >= 0 ? lines[index].Substring(colon + 1).Trim() : "";
        return Unquote(value);
    }

    private static int ReadInt(IReadOnlyList<string> lines, string field, int fallback = 0)
    {
        return int.TryParse(ReadScalar(lines, field), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : fallback;
    }

    private static UnityPosition? ReadPosition(IReadOnlyList<string> lines, string field)
    {
        int index = FindField(lines, field);
        if (index < 0) return null;
        int colon = lines[index].IndexOf(':');
        string value = colon >= 0 ? lines[index].Substring(colon + 1).Trim() : "";
        float[] coordinates = new float[3];
        string[] axes = { "x", "y", "z" };

        if (!string.IsNullOrEmpty(value) && value.Contains('{'))
        {
            for (int i = 0; i < axes.Length; i++)
            {
                var match = Regex.Match(value, @"(?:\{|,)\s*" + axes[i] + @":\s*(?<value>[^,}]+)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
                if (!match.Success || !float.TryParse(match.Groups["value"].Value.Trim(),
                        NumberStyles.Float, CultureInfo.InvariantCulture, out coordinates[i]) || !float.IsFinite(coordinates[i]))
                    return null;
            }
            return new UnityPosition(coordinates[0], coordinates[1], coordinates[2]);
        }

        int parentIndent = CountIndent(lines[index]);
        bool[] found = new bool[3];
        for (int i = index + 1; i < lines.Count; i++)
        {
            int indent = CountIndent(lines[i]);
            if (lines[i].Length > 0 && indent <= parentIndent) break;
            string trimmed = lines[i].Trim();
            for (int a = 0; a < axes.Length; a++)
            {
                string axisPrefix = axes[a] + ":";
                if (trimmed.StartsWith(axisPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    string raw = trimmed.Substring(axisPrefix.Length).Trim();
                    if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out coordinates[a]) &&
                        float.IsFinite(coordinates[a]))
                    {
                        found[a] = true;
                    }
                    break;
                }
            }
        }
        if (found[0] && found[1] && found[2])
            return new UnityPosition(coordinates[0], coordinates[1], coordinates[2]);

        return null;
    }

    private static UnityAssetReference ReadReference(IReadOnlyList<string> lines, string field)
    {
        int index = FindField(lines, field);
        return index < 0 ? null : ReadReferenceAt(lines, index);
    }

    private static UnityAssetReference ReadReferenceAt(IReadOnlyList<string> lines, int index)
    {
        string text = lines[index].Trim();
        int startingIndent = CountIndent(lines[index]);
        if (text.Contains('{'))
        {
            for (int i = index + 1; i < lines.Count && !text.Contains('}'); i++)
            {
                if (CountIndent(lines[i]) <= startingIndent) break;
                text += " " + lines[i].Trim();
            }
        }
        else
        {
            string bare = text.StartsWith("- ", StringComparison.Ordinal) ? text.Substring(2).TrimStart() : text;
            int colon = bare.IndexOf(':');
            bool hasEmptyValue = bare == "-" || (colon >= 0 && colon == bare.Length - 1);
            if (hasEmptyValue || bare.StartsWith("fileID:", StringComparison.Ordinal))
            {
                for (int i = index + 1; i < lines.Count; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    if (CountIndent(lines[i]) <= startingIndent) break;
                    string child = lines[i].Trim();
                    if (!child.StartsWith("fileID:", StringComparison.Ordinal) &&
                        !child.StartsWith("guid:", StringComparison.Ordinal) &&
                        !child.StartsWith("type:", StringComparison.Ordinal))
                        break;
                    text += " " + child;
                }
            }
        }

        var fileIdMatch = FileIdPattern.Match(text);
        if (!fileIdMatch.Success) return null;

        var guidMatch = GuidPattern.Match(text);
        var typeMatch = TypePattern.Match(text);
        return new UnityAssetReference
        {
            FileId = long.Parse(fileIdMatch.Groups["value"].Value, CultureInfo.InvariantCulture),
            Guid = guidMatch.Success ? guidMatch.Groups["value"].Value : "",
            Type = typeMatch.Success ? int.Parse(typeMatch.Groups["value"].Value, CultureInfo.InvariantCulture) : 0
        };
    }

    private static string ReadNestedScalar(IReadOnlyList<string> lines, string parentField, string field)
    {
        int parent = FindField(lines, parentField);
        if (parent < 0) return null;
        int parentIndent = CountIndent(lines[parent]);
        string prefix = new string(' ', parentIndent + 2) + field + ":";
        for (int i = parent + 1; i < lines.Count; i++)
        {
            int indent = CountIndent(lines[i]);
            if (lines[i].Length > 0 && indent <= parentIndent) break;
            if (lines[i].StartsWith(prefix, StringComparison.Ordinal))
                return Unquote(lines[i].Substring(prefix.Length).Trim());
        }
        return null;
    }

    private static UnityAssetReference ReadNestedReference(IReadOnlyList<string> lines, string parentField, string field)
    {
        int parent = FindField(lines, parentField);
        if (parent < 0) return null;
        int parentIndent = CountIndent(lines[parent]);
        string prefix = new string(' ', parentIndent + 2) + field + ":";
        for (int i = parent + 1; i < lines.Count; i++)
        {
            int indent = CountIndent(lines[i]);
            if (lines[i].Length > 0 && indent <= parentIndent) break;
            if (lines[i].StartsWith(prefix, StringComparison.Ordinal)) return ReadReferenceAt(lines, i);
        }
        return null;
    }

    private static IReadOnlyList<VrcAnimationLayerReference> ReadAnimationLayers(IReadOnlyList<string> lines)
    {
        int start = FindField(lines, "baseAnimationLayers");
        if (start < 0) return Array.Empty<VrcAnimationLayerReference>();

        var result = new List<VrcAnimationLayerReference>();
        int? type = null;
        bool enabled = false;
        bool isDefault = false;
        UnityAssetReference controller = null;

        void Flush()
        {
            if (!type.HasValue) return;
            result.Add(new VrcAnimationLayerReference
            {
                LayerType = type.Value,
                Enabled = enabled,
                IsDefault = isDefault,
                AnimatorController = controller
            });
            type = null;
            enabled = false;
            isDefault = false;
            controller = null;
        }

        for (int i = start + 1; i < lines.Count; i++)
        {
            string line = lines[i];
            int indent = CountIndent(line);
            if (line.Length > 0 && indent <= 2 && !line.StartsWith("  - ", StringComparison.Ordinal)) break;

            if (line.StartsWith("  - ", StringComparison.Ordinal))
            {
                Flush();
                string firstField = line.Substring(4);
                if (firstField.StartsWith("isEnabled:", StringComparison.Ordinal))
                    enabled = ParseInt(firstField.Substring("isEnabled:".Length)) != 0;
                continue;
            }

            if (indent != 4) continue;
            string trimmed = line.Trim();
            if (trimmed.StartsWith("isEnabled:", StringComparison.Ordinal))
                enabled = ParseInt(trimmed.Substring("isEnabled:".Length)) != 0;
            else if (trimmed.StartsWith("type:", StringComparison.Ordinal))
                type = ParseInt(trimmed.Substring("type:".Length));
            else if (trimmed.StartsWith("isDefault:", StringComparison.Ordinal))
                isDefault = ParseInt(trimmed.Substring("isDefault:".Length)) != 0;
            else if (trimmed.StartsWith("animatorController:", StringComparison.Ordinal))
                controller = ReadReferenceAt(lines, i);
        }

        Flush();
        return result;
    }

    private static int CountSequenceEntries(IReadOnlyList<string> lines, string field)
    {
        int start = FindField(lines, field);
        if (start < 0) return 0;
        int count = 0;
        for (int i = start + 1; i < lines.Count; i++)
        {
            int indent = CountIndent(lines[i]);
            if (lines[i].Length > 0 && indent <= 2 && !lines[i].StartsWith("  - ", StringComparison.Ordinal)) break;
            if (lines[i].StartsWith("  - ", StringComparison.Ordinal)) count++;
        }
        return count;
    }

    private static int ParseInt(string value) =>
        int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int result) ? result : 0;

    private static int CountIndent(string line)
    {
        int count = 0;
        while (count < line.Length && line[count] == ' ') count++;
        return count;
    }

    private static string Unquote(string value)
    {
        if (value.Length >= 2 && ((value[0] == '\'' && value[^1] == '\'') || (value[0] == '"' && value[^1] == '"')))
            return value.Substring(1, value.Length - 2);
        return value;
    }

    public static bool HasVrcFuryStructuralSignature(IReadOnlyList<string> lines)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            string trimmed = lines[i].TrimStart();
            if (trimmed.StartsWith("vrcfury:", StringComparison.OrdinalIgnoreCase))
                return true;
            if (trimmed.StartsWith("type:", StringComparison.Ordinal) &&
                (trimmed.Contains("asm: VRCFury", StringComparison.Ordinal) || trimmed.Contains("ns: VF.", StringComparison.Ordinal)))
                return true;
        }
        return false;
    }

    private static (List<VrcFuryArmatureLinkDefinition> ArmatureLinks, List<string> UnsupportedFeatures) ReadVrcFuryFeatures(
        IReadOnlyList<string> lines, string sourcePath, long componentFileId, long gameObjectFileId, string gameObjectName,
        SkinHierarchy skinHierarchy = null)
    {
        var armatureLinks = new List<VrcFuryArmatureLinkDefinition>();
        var unsupportedFeatures = new List<string>();
        YamlMappingNode body;
        try
        {
            var stream = new YamlStream();
            stream.Load(new StringReader(string.Join("\n", lines)));
            var root = stream.Documents.FirstOrDefault()?.RootNode as YamlMappingNode;
            body = root != null && root.Children.TryGetValue(new YamlScalarNode("MonoBehaviour"), out var behaviour)
                ? behaviour as YamlMappingNode : root;
        }
        catch (YamlException exception)
        {
            unsupportedFeatures.Add("VRCFURY_INVALID_REFERENCE_GRAPH: " + exception.Message);
            return (armatureLinks, unsupportedFeatures);
        }
        if (body == null)
        {
            unsupportedFeatures.Add("VRCFURY_INVALID_REFERENCE_GRAPH: MonoBehaviour must be a mapping.");
            return (armatureLinks, unsupportedFeatures);
        }
        bool managed = body.Children.TryGetValue(new YamlScalarNode("references"), out var references) &&
            (references is not YamlMappingNode referencesMapping || referencesMapping.Children.ContainsKey(new YamlScalarNode("RefIds"))) ||
            body.Children.ContainsKey(new YamlScalarNode("content")) ||
            body.Children.TryGetValue(new YamlScalarNode("config"), out var config) &&
            config is YamlMappingNode configMapping && configMapping.Children.ContainsKey(new YamlScalarNode("features"));
        if (managed)
        {
            var graph = VrcFuryManagedReferenceGraph.Read(body);
            foreach (var diagnostic in graph.Diagnostics)
                unsupportedFeatures.Add(diagnostic.Code + ": " + diagnostic.Message);
            if (!graph.IsValid) return (armatureLinks, unsupportedFeatures);
            foreach (var entry in graph.ReachableFeatures)
            {
                var type = (YamlMappingNode)entry.Children[new YamlScalarNode("type")];
                string className = ReadTargetScalar(type, "class");
                if (className != "ArmatureLink")
                {
                    unsupportedFeatures.Add(className);
                    continue;
                }
                if (!entry.Children.TryGetValue(new YamlScalarNode("data"), out var data) || data is not YamlMappingNode fields)
                {
                    unsupportedFeatures.Add("VRCFURY_INVALID_ARMATURE_DATA: ArmatureLink data must be a mapping.");
                    continue;
                }
                using var writer = new StringWriter(CultureInfo.InvariantCulture);
                new YamlStream(new YamlDocument(fields)).Save(writer, false);
                var link = ParseArmatureLinkFromLines(writer.ToString().Split('\n'), sourcePath, componentFileId, gameObjectFileId, gameObjectName, skinHierarchy);
                if (link != null) armatureLinks.Add(link);
            }
        }
        else if (FindField(lines, "propBone") >= 0 || FindField(lines, "linkTo") >= 0)
        {
            var link = ParseArmatureLinkFromLines(lines, sourcePath, componentFileId, gameObjectFileId, gameObjectName, skinHierarchy);
            if (link != null) armatureLinks.Add(link);
        }
        return (armatureLinks, unsupportedFeatures);
    }

    private static VrcFuryArmatureLinkDefinition ParseArmatureLinkFromLines(
        IReadOnlyList<string> lines, string sourcePath, long componentFileId, long gameObjectFileId, string gameObjectName,
        SkinHierarchy skinHierarchy = null)
    {
        int fieldIndent = lines.Where(line => !string.IsNullOrWhiteSpace(line)).Select(CountIndent).DefaultIfEmpty(0).Min();
        var fieldLines = lines.Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Substring(fieldIndent));
        var parseDiagnostics = new List<(string Code, string Message, bool IsError)>();
        YamlMappingNode fields = null;
        try
        {
            var stream = new YamlStream();
            stream.Load(new StringReader(string.Join("\n", fieldLines)));
            var root = stream.Documents.FirstOrDefault()?.RootNode;
            if (root is YamlSequenceNode entries) root = entries.Children.FirstOrDefault();
            if (root is YamlMappingNode mapping)
            {
                if (mapping.Children.TryGetValue(new YamlScalarNode("data"), out var data)) fields = data as YamlMappingNode;
                else if (mapping.Children.TryGetValue(new YamlScalarNode("MonoBehaviour"), out var behaviour)) fields = behaviour as YamlMappingNode;
                else fields = mapping;
            }
            if (fields == null)
                parseDiagnostics.Add(("VRCFURY_INVALID_ARMATURE_DATA", "ArmatureLink data must be a mapping.", true));
        }
        catch (YamlException exception)
        {
            parseDiagnostics.Add(("VRCFURY_INVALID_ARMATURE_DATA", "ArmatureLink YAML could not be decoded: " + exception.Message, true));
        }
        var scalars = new Dictionary<string, string>(StringComparer.Ordinal);
        if (fields != null)
            foreach (var field in fields.Children)
                if (field.Key is YamlScalarNode key && field.Value is YamlScalarNode value && key.Value != null)
                    scalars[key.Value] = value.Value ?? "";
        long? propBoneFileId = null;
        if (fields != null && fields.Children.TryGetValue(new YamlScalarNode("propBone"), out var propNode) &&
            propNode is YamlMappingNode prop && long.TryParse(ReadTargetScalar(prop, "fileID"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out long propId) && propId != 0)
            propBoneFileId = propId;
        bool? legacyAutoIsRecursive = skinHierarchy?.HasSkinnedDescendantBone(propBoneFileId ?? gameObjectFileId);
        var semantics = VrcFuryArmatureSemantics.Normalize(scalars, legacyAutoIsRecursive);
        parseDiagnostics.AddRange(semantics.Diagnostics);
        var linkToTargets = new List<VrcFuryLinkToTarget>();
        if (semantics.Version < 6 && semantics.Version >= 0)
        {
            string legacyPath = ReadTargetScalar(fields, "bonePathOnAvatar") ?? "";
            if (!string.IsNullOrWhiteSpace(legacyPath))
                linkToTargets.Add(new VrcFuryLinkToTarget { Offset = legacyPath });
            else
            {
                string boneText = ReadTargetScalar(fields, "boneOnAvatar");
                int bone = boneText == null ? 0 : int.TryParse(boneText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedBone) ? parsedBone : -1;
                linkToTargets.Add(new VrcFuryLinkToTarget { UseBone = true, Bone = bone });
                if (fields != null && fields.Children.TryGetValue(new YamlScalarNode("fallbackBones"), out var fallbackNode) && fallbackNode is YamlSequenceNode fallbacks)
                    foreach (var fallback in fallbacks.Children)
                        linkToTargets.Add(new VrcFuryLinkToTarget { UseBone = true,
                            Bone = fallback is YamlScalarNode scalar && int.TryParse(scalar.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fallbackBone) ? fallbackBone : -1 });
            }
        }
        else if (fields != null && fields.Children.TryGetValue(new YamlScalarNode("linkTo"), out var targets))
        {
            if (targets is YamlSequenceNode sequence)
            {
                foreach (var entry in sequence.Children)
                {
                    if (entry is not YamlMappingNode mapping ||
                        !IsTargetBoolean(mapping, "useBone") || !IsTargetBoolean(mapping, "useObj"))
                    {
                        linkToTargets.Add(new VrcFuryLinkToTarget { UseBone = true, Bone = -1 });
                        continue;
                    }
                    YamlMappingNode obj = null;
                    if (mapping.Children.TryGetValue(new YamlScalarNode("obj"), out var objNode)) obj = objNode as YamlMappingNode;
                    string boneText = ReadTargetScalar(mapping, "bone");
                    linkToTargets.Add(new VrcFuryLinkToTarget
                    {
                        UseBone = ReadTargetScalar(mapping, "useBone") == null || ReadTargetBool(mapping, "useBone"),
                        Bone = boneText == null ? 0 : int.TryParse(boneText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bone) ? bone : -1,
                        UseObj = ReadTargetBool(mapping, "useObj"),
                        ObjFileId = long.TryParse(ReadTargetScalar(obj, "fileID"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) && id != 0 ? id : null,
                        Offset = ReadTargetScalar(mapping, "offset") ?? ""
                    });
                }
            }
            else parseDiagnostics.Add(("VRCFURY_INVALID_LINK_TARGETS", "ArmatureLink linkTo must be a sequence.", true));
        }
        else linkToTargets.Add(new VrcFuryLinkToTarget { UseBone = true });
        return new VrcFuryArmatureLinkDefinition
        {
            SourcePath = sourcePath,
            ComponentFileId = componentFileId,
            GameObjectFileId = gameObjectFileId,
            GameObjectName = gameObjectName,
            PropBoneFileId = propBoneFileId,
            LinkToTargets = linkToTargets.AsReadOnly(),
            SerializedVersion = semantics.Version,
            LinkMode = semantics.LinkMode,
            Recursive = semantics.Recursive,
            RemoveBoneSuffix = ReadTargetScalar(fields, "removeBoneSuffix") ?? "",
            AlignPosition = semantics.AlignPosition,
            AlignRotation = semantics.AlignRotation,
            AlignScale = semantics.AlignScale,
            AutoScaleFactor = semantics.AutoScaleFactor,
            UseAutomaticRootScaleRatio = semantics.UseAutomaticRootScaleRatio,
            ForceOneWorldScale = semantics.ForceOneWorldScale,
            QuantizeAutomaticScaleToPowersOfTen = semantics.QuantizeAutomaticScaleToPowersOfTen,
            ExplicitScaleFactor = semantics.ExplicitScaleFactor,
            KeepOffsets = !semantics.AlignPosition || !semantics.AlignRotation || !semantics.AlignScale,
            SemanticDiagnostics = parseDiagnostics.AsReadOnly()
        };
    }

    private static SkinHierarchy BuildSkinHierarchy(IReadOnlyList<UnityYamlDocument> documents)
    {
        var knownTransforms = new HashSet<long>();
        var gameObjectToTransform = new Dictionary<long, long>();
        var children = new Dictionary<long, List<long>>();
        var skinnedBones = new HashSet<long>();
        void AddEdge(long parent, long child)
        {
            if (parent == 0 || child == 0) return;
            if (!children.TryGetValue(parent, out var list))
            {
                list = new List<long>();
                children[parent] = list;
            }
            if (!list.Contains(child)) list.Add(child);
        }
        foreach (var doc in documents)
        {
            if (doc.ClassId == 4)
            {
                knownTransforms.Add(doc.FileId);
                var go = ReadReference(doc.Lines, "m_GameObject");
                if (go != null && go.FileId != 0 && !go.HasGuid)
                    gameObjectToTransform.TryAdd(go.FileId, doc.FileId);
                var father = ReadReference(doc.Lines, "m_Father");
                if (father != null && father.FileId != 0 && !father.HasGuid)
                    AddEdge(father.FileId, doc.FileId);
                int childrenStart = FindField(doc.Lines, "m_Children");
                if (childrenStart >= 0)
                {
                    for (int i = childrenStart + 1; i < doc.Lines.Count; i++)
                    {
                        string line = doc.Lines[i];
                        if (line.Length > 0 && CountIndent(line) <= 2 && !line.StartsWith("  - ", StringComparison.Ordinal)) break;
                        if (!line.TrimStart().StartsWith("- ", StringComparison.Ordinal)) continue;
                        var childRef = ReadReferenceAt(doc.Lines, i);
                        if (childRef != null && childRef.FileId != 0 && !childRef.HasGuid)
                            AddEdge(doc.FileId, childRef.FileId);
                    }
                }
            }
            else if (doc.ClassId == 137)
            {
                int bonesStart = FindField(doc.Lines, "m_Bones");
                if (bonesStart < 0) continue;
                for (int i = bonesStart + 1; i < doc.Lines.Count; i++)
                {
                    string line = doc.Lines[i];
                    if (line.Length > 0 && CountIndent(line) <= 2 && !line.StartsWith("  - ", StringComparison.Ordinal)) break;
                    if (!line.TrimStart().StartsWith("- ", StringComparison.Ordinal)) continue;
                    var boneRef = ReadReferenceAt(doc.Lines, i);
                    if (boneRef != null && boneRef.FileId != 0 && !boneRef.HasGuid)
                        skinnedBones.Add(boneRef.FileId);
                }
            }
        }
        return new SkinHierarchy(knownTransforms, gameObjectToTransform, children, skinnedBones);
    }

    private sealed class SkinHierarchy
    {
        private readonly HashSet<long> knownTransforms;
        private readonly Dictionary<long, long> gameObjectToTransform;
        private readonly Dictionary<long, List<long>> children;
        private readonly HashSet<long> skinnedBones;

        public SkinHierarchy(HashSet<long> knownTransforms, Dictionary<long, long> gameObjectToTransform,
            Dictionary<long, List<long>> children, HashSet<long> skinnedBones)
        {
            this.knownTransforms = knownTransforms;
            this.gameObjectToTransform = gameObjectToTransform;
            this.children = children;
            this.skinnedBones = skinnedBones;
        }

        public bool? HasSkinnedDescendantBone(long sourceFileId)
        {
            if (sourceFileId == 0) return null;
            long rootTransformId;
            if (knownTransforms.Contains(sourceFileId)) rootTransformId = sourceFileId;
            else if (!gameObjectToTransform.TryGetValue(sourceFileId, out rootTransformId)) return null;
            var queue = new Queue<long>();
            var visited = new HashSet<long> { rootTransformId };
            if (children.TryGetValue(rootTransformId, out var direct))
                foreach (long child in direct)
                    if (visited.Add(child)) queue.Enqueue(child);
            while (queue.Count > 0)
            {
                long current = queue.Dequeue();
                if (skinnedBones.Contains(current)) return true;
                if (children.TryGetValue(current, out var next))
                    foreach (long child in next)
                        if (visited.Add(child)) queue.Enqueue(child);
            }
            return false;
        }
    }

    private static string ReadTargetScalar(YamlMappingNode mapping, string key) =>
        mapping != null && mapping.Children.TryGetValue(new YamlScalarNode(key), out var value) && value is YamlScalarNode scalar
            ? scalar.Value : null;

    private static bool ReadTargetBool(YamlMappingNode mapping, string key)
    {
        string value = ReadTargetScalar(mapping, key);
        return value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsTargetBoolean(YamlMappingNode mapping, string key)
    {
        if (!mapping.Children.TryGetValue(new YamlScalarNode(key), out var node)) return true;
        return node is YamlScalarNode scalar && (scalar.Value is "0" or "1" || bool.TryParse(scalar.Value, out _));
    }

    private sealed class UnityYamlDocument
    {
        public int ClassId { get; init; }
        public long FileId { get; init; }
        public List<string> Lines { get; } = new();
    }
}
