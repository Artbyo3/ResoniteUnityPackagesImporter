# Unity package content

**Unity `.unitypackage` files: Supported.** The importer extracts a package and reconstructs supported prefab and scene content in Resonite.

**Content conversion: Partial.** Meshes, transforms, rigs, blendshape defaults, and selected material information are handled. Coverage depends on the data and components used by each package.

**Companion material packages: Supported.** If a package separates its materials into another Unity package, the importer can request that companion package during import.

## Missing meshes and nested prefabs

- A renderer that references a missing mesh subasset in an imported model is skipped with a warning; its owning object is kept.
- An unsupported plain nested prefab can be deferred only when its source and nested dependencies can be verified to contain no meshes. Its content and operations are not expanded or executed.
- A scene prefab instance whose source asset is absent from the package is skipped with a warning; proven unreferenced stripped Transform aliases from that missing prefab are also deferred from initial appearance analysis without blocking avatar creation.
- Missing external FBX texture references are stripped with a warning before native material mapping so unbundled texture paths do not abort model import.
- Humanoid rigs resolve from FBX `.meta` skeletons (using root-relative bone paths), standalone `.asset` `Avatar` assets, or inline `Avatar` definitions, and multi-avatar scenes isolate each avatar's structural operations independently.

These warnings indicate partial compatibility and do not by themselves block avatar creation. Real reconstruction failures, missing model files, and mesh-bearing or unverifiable unsupported nested prefabs still block output.

## Before evaluating a package

Check whether required materials are included or supplied separately. If a package separates materials, the importer can request a companion package during import.

Avatar creation and clothing installation have their own Resonite workflows. The framework and shader pages describe feature-specific compatibility.

Keep the original Unity project and package files as the source of truth. Imported results may differ from Unity or VRChat.
