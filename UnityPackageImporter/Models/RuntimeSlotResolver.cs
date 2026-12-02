#nullable enable
using System.Collections.Generic;
using FrooxEngine;
using UnityPackageImporter.FrooxEngineRepresentation;
using UnityGameObject = UnityPackageImporter.FrooxEngineRepresentation.GameObjectTypes.GameObject;
using UnityTransform = UnityPackageImporter.FrooxEngineRepresentation.GameObjectTypes.Transform;

namespace UnityPackageImporter.Models;

internal static class RuntimeSlotResolver
{
    internal static Slot? ResolveOwnedSlot(
        long fileId,
        Slot avatarRoot,
        IReadOnlyDictionary<ulong, IUnityObject> unityObjects,
        AuthoredAppearanceSnapshot? authoredSnapshot)
    {
        if (fileId == 0) return null;
        if (unityObjects.TryGetValue(unchecked((ulong)fileId), out var obj))
        {
            Slot? slot = null;
            if (obj is UnityGameObject go)
                slot = go.frooxEngineSlot;
            else if (obj is UnityTransform trans)
            {
                slot = trans.parentHashedGameObj?.frooxEngineSlot;
                if ((slot == null || slot.IsDestroyed) &&
                    trans.m_GameObjectID != 0 &&
                    unityObjects.TryGetValue(trans.m_GameObjectID, out var goObj) &&
                    goObj is UnityGameObject go2)
                    slot = go2.frooxEngineSlot;
            }
            if (slot != null && !slot.IsDestroyed && PreparedImportItem.Contains(avatarRoot, slot))
                return slot;
        }
        if (authoredSnapshot != null &&
            authoredSnapshot.TryGetSlot(fileId, out var snapSlot) &&
            !snapSlot.IsDestroyed &&
            PreparedImportItem.Contains(avatarRoot, snapSlot))
            return snapSlot;
        return null;
    }
}
