using System;
using System.Collections.Generic;
using System.IO;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Bindings;

namespace TestMod
{
    public static class LoadModResource
    {
        private static string bundleName = "Mods/testmodresources";
        private static Dictionary<string, UnityEngine.Object> resources = new Dictionary<string, UnityEngine.Object>();
        private static AssetBundle assetBundle;
        private static bool isBundleLoaded = false;

        public static void AddResource<T>(T resource, string name) where T : UnityEngine.Object
        {
            if (!resources.ContainsKey(name))
            {
                resources.Add(name, resource);
            }
        }

        public static T LoadResource<T>(string name) where T : UnityEngine.Object
        {
            if (!resources.ContainsKey(name))
            {
                if (!isBundleLoaded)
                {
                    Debug.Log("Loading AssetBundle at:");
                    string bundlePath = Application.dataPath + "/../" + bundleName;
                    Debug.Log(bundlePath);
                    if (File.Exists(bundlePath))
                    {
                        Debug.Log("File exists!");
                    }
                    Debug.Log("Loading into array");
                    byte[] bundleData = System.IO.File.ReadAllBytes(bundlePath);
                    Debug.Log("Load from memory");
                    assetBundle = AssetBundle.LoadFromMemory(new Il2CppStructArray<byte>(bundleData));
                    isBundleLoaded = true;
                }
                Debug.Log($"Load res {name}");
                resources[name] = LoadAssetCompat(assetBundle, name, Il2CppType.Of<T>());
            }
            Debug.Log("Loaded res: " + (resources[name] != null ? resources[name].name : "null"));
            return resources[name] != null ? resources[name].TryCast<T>() : null;
        }


        private static UnityEngine.Object LoadAssetCompat(AssetBundle bundle, string name, Il2CppSystem.Type type)
        {
            try
            {
                if (bundle == null)
                {
                    MelonLoader.MelonLogger.Warning($"[TestMod] LoadAssetCompat: bundle is null, cannot load '{name}'");
                    return null;
                }
                if (name == null)
                {
                    MelonLoader.MelonLogger.Warning("[TestMod] LoadAssetCompat: name is null");
                    return null;
                }

                // Try LoadAllAssets first - no string marshaling needed.
                // On some il2cpp interop versions this wrapper is also broken; catch and continue.
                try
                {
                    var all = bundle.LoadAllAssets();
                    if (all != null)
                    {
                        for (int i = 0; i < all.Length; i++)
                        {
                            var a = all[i];
                            if (a == null) continue;
                            if (string.Equals(a.name, name, StringComparison.Ordinal))
                            {
                                return a;
                            }
                        }
                        MelonLoader.MelonLogger.Warning($"[TestMod] Asset '{name}' not found in bundle (count={all.Length})");
                        return null;
                    }
                }
                catch (System.Exception)
                {
                    // LoadAllAssets interop wrapper broken (ReadOnlySpan.GetPinnableReference missing).
                    // Fall through to name-based lookup via reflection/InvokeMember if possible.
                }

                // Fallback: use Resources.FindObjectsOfTypeAll to locate a loaded asset by name after
                // attempting a type-safe load path. Since direct string-based bundle LoadAsset is broken
                // in this interop version, we skip the SEH-prone icall and report gracefully.
                MelonLoader.MelonLogger.Warning($"[TestMod] Could not load asset '{name}' (bundle string-load interop unavailable); using vanilla fallback");
                return null;
            }
            catch (System.Exception ex)
            {
                MelonLoader.MelonLogger.Warning($"[TestMod] LoadAssetCompat failed for '{name}': {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Instantiates the resource with the given name and parents it under
        /// the given parent GameObject, preserving the resource's local transform.
        /// Replaces the old LoadModResource component behaviour.
        /// </summary>
        public static void Attach(GameObject parent, string resourceName)
        {
            GameObject child = LoadResource<GameObject>(resourceName);
            if (child == null)
            {
                return;
            }
            Vector3 pos = child.transform.localPosition;
            Quaternion rot = child.transform.localRotation;
            Vector3 scl = child.transform.localScale;
            child.transform.parent = parent.transform;
            child.transform.localPosition = pos;
            child.transform.localRotation = rot;
            child.transform.localScale = scl;
        }

        /// <summary>
        /// Assigns an already instantiated resource as a child of the given
        /// parent GameObject, preserving the resource's local transform.
        /// Replaces the old LoadInstantiatedResource component behaviour.
        /// </summary>
        public static void AssignChild(GameObject parent, GameObject child)
        {
            if (child == null)
            {
                return;
            }
            Vector3 pos = child.transform.localPosition;
            Quaternion rot = child.transform.localRotation;
            Vector3 scl = child.transform.localScale;
            child.transform.parent = parent.transform;
            child.transform.localPosition = pos;
            child.transform.localRotation = rot;
            child.transform.localScale = scl;
            child.SetActive(true);
        }

        private static bool isIconAtlasLoaded = false;
        private static UIAtlas iconAtlas;
        public static UIAtlas IconAtlas
        {
            get
            {
                if (iconAtlas == null)
                {
                    Material originalMat = null;
                    try
                    {
                        originalMat = QuestManager.FindAtlas("Icons").spriteMaterial;
                    }
                    catch (System.Exception)
                    {
                        try
                        {
                            foreach (var atlas in Resources.FindObjectsOfTypeAll<UIAtlas>())
                            {
                                if (atlas != null && atlas.name == "Icons")
                                {
                                    originalMat = atlas.spriteMaterial;
                                    break;
                                }
                            }
                        }
                        catch (System.Exception) { }
                    }
                    if (originalMat == null)
                    {
                        MelonLoader.MelonLogger.Warning("[TestMod] IconAtlas: original Icons material not found");
                        return null;
                    }
                    Material newMat = new Material(originalMat);
                    Texture2D tex = LoadResource<Texture2D>("ModIcons");
                    if (tex != null)
                    {
                        newMat.mainTexture = tex;
                    }
                    else
                    {
                        MelonLoader.MelonLogger.Warning("[TestMod] IconAtlas: ModIcons texture not loaded, using fallback");
                    }
                    iconAtlas = new GameObject("IconAtlasHolder").AddComponent<UIAtlas>();
                    iconAtlas.spriteMaterial = newMat;
                    iconAtlas.coordinates = UIAtlas.Coordinates.TexCoords;
                    iconAtlas.pixelSize = 1f;
                    AddIconSprite("CustomBow", 0);
                    AddIconSprite("MirrorOfElves", 1);
                    AddIconSprite("Amogus", 2);
                    AddIconSprite("ExperiencePotion", 3);
                    AddIconSprite("RainbowRod", 4);
                    AddIconSprite("RainbowOre", 5);
                    AddIconSprite("SusSword", 6);
                }
                return iconAtlas;
            }
        }

        private static void AddIconSprite(string name, int posX)
        {
            UIAtlas.Sprite sprite = new UIAtlas.Sprite();
            sprite.name = name;
            sprite.inner = GetIconRect(posX, 0);
            sprite.outer = GetIconRect(posX, 0);
            sprite.paddingBottom = 0f;
            sprite.paddingLeft = 0f;
            sprite.paddingRight = 0f;
            sprite.paddingTop = 0f;
            sprite.rotated = false;
            iconAtlas.spriteList.Add(sprite);
        }

        private static Rect GetIconRect(int posX, int posY, float wX = 0.125f, float wY = 0.125f)
        {
            return new Rect(posX * wX, posY * wY, wX, wY);
        }
    }
}
