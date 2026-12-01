#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using YamlDotNet.Core;

namespace UnityPackageImporter.Models;

internal sealed class AvatarAnimationScope
{
    internal required long AvatarRootId { get; init; }
    internal required IReadOnlyDictionary<long, bool> AuthoredActive { get; init; }
    internal required IReadOnlyDictionary<long, InitialAppearanceRenderer> Renderers { get; init; }
    internal required Func<long, string, int, long> ResolvePath { get; init; }
    internal required Func<long, bool> IsSkinnedRenderer { get; init; }

    internal void AddClipWrites(UnityStaticClipResult clip, long owner, Action<InitialAppearanceWrite> add, Action<string, string> error) =>
        AddClipWrites(clip, owner, ResolvePath, Renderers, IsSkinnedRenderer, add, error);

    internal static void AddClipWrites(UnityStaticClipResult clip, long owner, Func<long, string, int, long> resolvePath,
        IReadOnlyDictionary<long, InitialAppearanceRenderer> renderers, Func<long, bool> isSkinnedRenderer,
        Action<InitialAppearanceWrite> add, Action<string, string> error)
    {
        foreach (var curve in clip.Curves)
        {
            long target = resolvePath(owner, curve.Path, curve.ClassId);
            if (target == 0) { error("CLIP_PATH", "Animation binding '" + curve.Path + "' has no exact owned target."); continue; }
            if (curve.ClassId == 1 && curve.Attribute == "m_IsActive") add(new(InitialAppearanceEffect.Active, target, "m_IsActive", Active: curve.Value != 0));
            else if (curve.ClassId == 137 && curve.Attribute.StartsWith("blendShape.", StringComparison.Ordinal))
            {
                string name = curve.Attribute.Substring("blendShape.".Length);
                var matches = renderers.Where(item => item.Value.GameObjectId == target && isSkinnedRenderer(item.Key)).ToArray();
                if (matches.Length != 1 || !matches[0].Value.Shapes.ContainsKey(name)) { error("CLIP_SHAPE", "Animation binding has missing/ambiguous Renderer or exact blendshape '" + name + "'."); continue; }
                add(new(InitialAppearanceEffect.Shape, matches[0].Key, name, Weight: curve.Value));
            }
            else error("CLIP_BINDING", "Clip resolver returned an unsupported binding.");
        }
    }

    internal InitialAppearanceWrite? Baseline(InitialAppearanceWrite write) => write.Effect switch
    {
        InitialAppearanceEffect.Active when AuthoredActive.TryGetValue(write.TargetId, out bool active) =>
            write with { Active = active },
        InitialAppearanceEffect.Shape when Renderers.TryGetValue(write.TargetId, out var renderer) &&
            renderer.Shapes.TryGetValue(write.Property, out float weight) => write with { Weight = weight },
        _ => null
    };
}

public static partial class VrcFuryInitialAppearance
{
    internal static AvatarAnimationScope? ReadAnimationScope(string yaml, InitialAppearanceContext context,
        Action<string, string, long, InitialAppearanceSeverity> report, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(context);
        Dictionary<long, Document> documents;
        try { documents = Read(yaml, token); }
        catch (Exception exception) when (exception is InvalidDataException or YamlException or FormatException or OverflowException or ArgumentException)
        {
            report("YAML", "Malformed composed Unity YAML: " + exception.Message, 0, InitialAppearanceSeverity.Error);
            return null;
        }
        var (objects, parents) = ReadHierarchy(documents, context, report);
        if (!objects.ContainsKey(context.AvatarRootId))
        {
            report("SCOPE", "A verified owning avatar GameObject is required.", context.AvatarRootId, InitialAppearanceSeverity.Error);
            return null;
        }
        bool Within(long candidate)
        {
            var visited = new HashSet<long>();
            while (candidate != 0 && visited.Add(candidate))
            {
                if (candidate == context.AvatarRootId) return true;
                candidate = parents.TryGetValue(candidate, out long parent) ? parent : 0;
            }
            return false;
        }
        var authored = new Dictionary<long, bool>();
        foreach (var item in objects.Values.Where(item => Within(item.Id)))
        {
            string value = Text(item.Body, "m_IsActive");
            if (value is "0" or "1") authored[item.Id] = value == "1";
            else report("ACTIVE", "Missing or malformed authored m_IsActive.", item.Id, InitialAppearanceSeverity.Error);
        }
        var animationPaths = new AvatarAnimationPathResolver(context.AvatarRootId,
            objects.Values.Select(item => new AvatarAnimationObject(item.Id, parents.GetValueOrDefault(item.Id), Text(item.Body, "m_Name"))));
        return new AvatarAnimationScope
        {
            AvatarRootId = context.AvatarRootId,
            AuthoredActive = authored,
            Renderers = context.Renderers.Where(item => Within(item.Value.GameObjectId)).ToDictionary(item => item.Key, item => item.Value),
            ResolvePath = (owner, path, classId) => animationPaths.Resolve(owner, path,
                identity => classId == 1 || (classId == 4 && context.AuthoredHierarchy?.Objects.ContainsKey(identity) == true) ||
                    documents.Values.Any(item => item.ClassId == classId && Reference(item.Body, "m_GameObject") == identity)),
            IsSkinnedRenderer = identity => documents.TryGetValue(identity, out var document) && document.ClassId == 137
        };
    }
}
