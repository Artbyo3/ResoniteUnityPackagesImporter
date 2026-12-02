using System;
using System.Collections.Generic;
using System.IO;
using UnityPackageImporter.Models;

internal static class ModelTexturePathResolverTests
{
    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("ModelTexturePathResolver accepts embedded texture indices only within range", () =>
        {
            check(ModelTexturePathResolver.IsResolvableTexturePath("Assets/Model.fbx", "*0", 2, _ => false), "Valid *0 embedded index should resolve.");
            check(!ModelTexturePathResolver.IsResolvableTexturePath("Assets/Model.fbx", "*2", 2, _ => false), "Out-of-range *2 index must not resolve.");
            check(!ModelTexturePathResolver.IsResolvableTexturePath("Assets/Model.fbx", "*-1", 2, _ => false), "Negative index must not resolve.");
            check(!ModelTexturePathResolver.IsResolvableTexturePath("Assets/Model.fbx", "*abc", 2, _ => false), "Malformed index must not resolve.");
        });

        test("ModelTexturePathResolver checks disk existence for rooted and relative paths", () =>
        {
            string root = Path.GetPathRoot(Path.GetTempPath()) ?? Path.DirectorySeparatorChar.ToString();
            string modelPath = Path.Combine(root, "work", "Props", "Prop.fbx");
            string existingRooted = Path.Combine(root, "shared", "Present.png");
            string missingRooted = Path.Combine(root, "missing", "Missing.png");
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                Path.Combine(root, "work", "Props", "Textures", "Albedo.png"),
                existingRooted
            };
            bool Exists(string p) => existing.Contains(p);

            check(ModelTexturePathResolver.IsResolvableTexturePath(modelPath, "Textures/Albedo.png", 0, Exists), "Existing relative texture should resolve.");
            check(ModelTexturePathResolver.IsResolvableTexturePath(modelPath, "Some/Author/Folder/Albedo.png", 0, Exists), "Existing sibling Textures folder fallback should resolve.");
            check(ModelTexturePathResolver.IsResolvableTexturePath(modelPath, existingRooted, 0, Exists), "Existing rooted texture should resolve.");
            check(!ModelTexturePathResolver.IsResolvableTexturePath(modelPath, "Author/Sub/Missing_roughness.tif", 0, Exists), "Missing relative texture must not resolve.");
            check(!ModelTexturePathResolver.IsResolvableTexturePath(modelPath, missingRooted, 0, Exists), "Missing rooted texture must not resolve.");
            check(!ModelTexturePathResolver.IsResolvableTexturePath(modelPath, "", 0, Exists), "Empty path must not resolve.");
            check(!ModelTexturePathResolver.IsResolvableTexturePath(modelPath, "bad\0path.png", 0, Exists), "Invalid path chars must not resolve.");
        });
    }
}
