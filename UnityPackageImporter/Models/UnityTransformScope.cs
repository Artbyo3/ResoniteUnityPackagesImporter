#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using YamlDotNet.RepresentationModel;

namespace UnityPackageImporter.Models;

internal sealed class UnityTransformScope
{
    private readonly long avatarRootId;
    private readonly long avatarRootTransform;
    private readonly long avatarRootPrefabInstance;
    private readonly AuthoredAppearanceHierarchy? authoredHierarchy;
    private readonly Dictionary<long, long> gameObjectToTransform = new();
    private readonly Dictionary<long, long> gameObjectToPrefabInstance = new();
    private readonly Dictionary<long, long> transformParents = new();
    private readonly Dictionary<long, long> transformToPrefabInstance = new();
    private readonly Dictionary<long, long> prefabInstanceParents = new();
    private readonly Dictionary<long, long> authoredGameObjectToTransform = new();

    internal long AvatarRootTransformId => avatarRootTransform;
    internal bool HasScope => avatarRootTransform != 0 || avatarRootPrefabInstance != 0 || authoredHierarchy != null;

    internal UnityTransformScope(IEnumerable<YamlDocument> documents, long avatarRootId, AuthoredAppearanceHierarchy? authoredHierarchy = null)
    {
        this.avatarRootId = avatarRootId;
        this.authoredHierarchy = authoredHierarchy;

        if (authoredHierarchy != null)
        {
            foreach (var pair in authoredHierarchy.TransformOwners)
                authoredGameObjectToTransform.TryAdd(pair.Value, pair.Key);
        }

        foreach (var doc in documents)
        {
            if (doc.RootNode is not YamlMappingNode rootNode || rootNode.Children.Count != 1) continue;
            var entry = rootNode.Children.First();
            if (entry.Value is not YamlMappingNode body) continue;
            long fileId = ParseHeaderId(rootNode);
            int classId = ParseClassId(rootNode.Tag.Value ?? "");
            if (fileId == 0) continue;

            if (classId == 1)
            {
                long pi = ReferenceNode(Get(body, "m_PrefabInstance"));
                if (pi != 0) gameObjectToPrefabInstance[fileId] = pi;
            }
            else if (classId == 4)
            {
                long goId = ReferenceNode(Get(body, "m_GameObject"));
                if (goId != 0) gameObjectToTransform[goId] = fileId;
                long father = ReferenceNode(Get(body, "m_Father"));
                if (father != 0) transformParents[fileId] = father;
                long pi = ReferenceNode(Get(body, "m_PrefabInstance"));
                if (pi != 0) transformToPrefabInstance[fileId] = pi;
            }
            else if (classId == 1001)
            {
                if (Get(body, "m_Modification") is YamlMappingNode mod)
                {
                    long parent = ReferenceNode(Get(mod, "m_TransformParent"));
                    if (parent != 0) prefabInstanceParents[fileId] = parent;
                }
            }
        }

        avatarRootTransform = gameObjectToTransform.GetValueOrDefault(avatarRootId);
        if (avatarRootTransform == 0 && authoredGameObjectToTransform.TryGetValue(avatarRootId, out long authoredRootTrans))
            avatarRootTransform = authoredRootTrans;
        avatarRootPrefabInstance = gameObjectToPrefabInstance.GetValueOrDefault(avatarRootId);
        if (avatarRootPrefabInstance == 0 && avatarRootTransform != 0)
            avatarRootPrefabInstance = transformToPrefabInstance.GetValueOrDefault(avatarRootTransform);
    }

    internal long ResolveTransformId(long gameObjectId)
    {
        if (gameObjectId == 0) return 0;
        if (gameObjectToTransform.TryGetValue(gameObjectId, out long transId) && transId != 0)
            return transId;
        return authoredGameObjectToTransform.GetValueOrDefault(gameObjectId);
    }

    internal bool IsOwnedTarget(long gameObjectId, long transformId)
    {
        if (!HasScope) return true;
        if (transformId != 0) return Descends(transformId, avatarRootTransform);
        if (gameObjectId == 0) return false;
        if (gameObjectId == avatarRootId) return true;
        if (AuthoredGameObjectDescends(gameObjectId, avatarRootId)) return true;
        if (gameObjectToPrefabInstance.TryGetValue(gameObjectId, out long piId) && piId != 0)
            return PrefabInstanceDescends(piId, avatarRootTransform);
        return false;
    }

    internal bool Descends(long childTrans, long ancestorTrans)
    {
        if (childTrans == 0) return false;
        if (AuthoredDescends(childTrans, ancestorTrans)) return true;
        if (ancestorTrans == 0 && (avatarRootTransform != 0 || avatarRootPrefabInstance == 0)) return false;

        var visited = new HashSet<long>();
        long cur = childTrans;
        while (cur != 0 && visited.Add(cur))
        {
            if (ancestorTrans != 0 && cur == ancestorTrans) return true;
            if (transformParents.TryGetValue(cur, out long parent) && parent != 0)
            {
                cur = parent;
                continue;
            }
            if (transformToPrefabInstance.TryGetValue(cur, out long piId) && piId != 0)
                return PrefabInstanceDescends(piId, ancestorTrans);
            break;
        }
        return false;
    }

    private bool PrefabInstanceDescends(long piId, long ancestorTrans)
    {
        var visitedPi = new HashSet<long>();
        var visitedTrans = new HashSet<long>();
        long curPi = piId;
        while (curPi != 0 && visitedPi.Add(curPi))
        {
            if (ancestorTrans == avatarRootTransform && avatarRootPrefabInstance != 0 && curPi == avatarRootPrefabInstance)
                return true;
            if (!prefabInstanceParents.TryGetValue(curPi, out long piParent) || piParent == 0)
                return false;

            long cur = piParent;
            bool switchedToPi = false;
            while (cur != 0 && visitedTrans.Add(cur))
            {
                if (ancestorTrans != 0 && cur == ancestorTrans) return true;
                if (AuthoredDescends(cur, ancestorTrans)) return true;
                if (transformParents.TryGetValue(cur, out long parent) && parent != 0)
                {
                    cur = parent;
                    continue;
                }
                if (transformToPrefabInstance.TryGetValue(cur, out long nextPi) && nextPi != 0)
                {
                    curPi = nextPi;
                    switchedToPi = true;
                    break;
                }
                return false;
            }
            if (!switchedToPi) return false;
        }
        return false;
    }

    private bool AuthoredDescends(long childTrans, long ancestorTrans)
    {
        if (authoredHierarchy == null || childTrans == 0) return false;
        if (!authoredHierarchy.TransformOwners.TryGetValue(childTrans, out long curGo)) return false;
        long targetGo = ancestorTrans == avatarRootTransform
            ? avatarRootId
            : (ancestorTrans != 0 && authoredHierarchy.TransformOwners.TryGetValue(ancestorTrans, out long resolvedAncGo) ? resolvedAncGo : 0);
        if (targetGo == 0) return false;
        return AuthoredGameObjectDescends(curGo, targetGo);
    }

    private bool AuthoredGameObjectDescends(long curGo, long targetGo)
    {
        if (authoredHierarchy == null || curGo == 0 || targetGo == 0) return false;
        var visited = new HashSet<long>();
        while (curGo != 0 && visited.Add(curGo))
        {
            if (curGo == targetGo) return true;
            if (!authoredHierarchy.Objects.TryGetValue(curGo, out var obj)) break;
            curGo = obj.ParentId;
        }
        return false;
    }

    private static YamlNode? Get(YamlMappingNode? node, string key) =>
        node != null && node.Children.TryGetValue(new YamlScalarNode(key), out var value) ? value : null;

    private static long ReferenceNode(YamlNode? node) =>
        node is YamlMappingNode mapping && Get(mapping, "fileID") is YamlScalarNode scalar &&
        long.TryParse(scalar.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ? id : 0;

    private static long ParseHeaderId(YamlMappingNode rootNode) =>
        !string.IsNullOrEmpty(rootNode.Anchor.Value) &&
        long.TryParse(rootNode.Anchor.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ? id : 0;

    private static int ParseClassId(string tag) =>
        tag.StartsWith("tag:unity3d.com,2011:", StringComparison.Ordinal) &&
        int.TryParse(tag["tag:unity3d.com,2011:".Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int classId)
            ? classId : 0;
}
