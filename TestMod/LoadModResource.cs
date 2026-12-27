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
                EnsureBundleLoaded();
                Debug.Log($"Load res {name}");
                var loaded = LoadAssetCompat(assetBundle, name, Il2CppType.Of<T>());

                if (loaded == null && typeof(T) == typeof(Texture2D))
                {
                    loaded = LoadTextureFromDisk(name);
                }
                if (loaded == null && typeof(T) == typeof(AudioClip))
                {
                    loaded = LoadAudioFromDisk(name);
                }

                resources[name] = loaded;
            }
            Debug.Log("Loaded res: " + (resources[name] != null ? resources[name].name : "null"));
            return resources[name] != null ? resources[name].TryCast<T>() : null;
        }

        private static UnityEngine.Object LoadAudioFromDisk(string name)
        {
            try
            {
                string baseDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Mods"));
                string[] candidates = new string[]
                {
                    Path.Combine(baseDir, name + ".wav"),
                    Path.Combine(baseDir, "Extracted", name + ".wav"),
                    Path.Combine(baseDir, name + ".ogg"),
                    Path.Combine(baseDir, "Extracted", name + ".ogg"),
                };
                string found = null;
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (File.Exists(candidates[i])) { found = candidates[i]; break; }
                }
                if (found == null) return null;

                byte[] file = File.ReadAllBytes(found);
                if (found.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                {
                    return LoadWav(name, file, found);
                }

                MelonLoader.MelonLogger.Warning("[TestMod] Audio disk fallback only supports wav for now: " + found);
                return null;
            }
            catch (System.Exception ex)
            {
                MelonLoader.MelonLogger.Warning("[TestMod] LoadAudioFromDisk failed for '" + name + "': " + ex.Message);
                return null;
            }
        }

        private static UnityEngine.Object LoadWav(string name, byte[] wav, string path)
        {
            // Minimal PCM WAV parser
            if (wav.Length < 44) return null;
            int channels = BitConverter.ToInt16(wav, 22);
            int sampleRate = BitConverter.ToInt32(wav, 24);
            int bitsPerSample = BitConverter.ToInt16(wav, 34);
            // find "data" chunk
            int pos = 12;
            int dataPos = -1; int dataSize = 0;
            while (pos + 8 <= wav.Length)
            {
                int chunkId = BitConverter.ToInt32(wav, pos);
                int chunkSize = BitConverter.ToInt32(wav, pos + 4);
                // "data" = 0x61746164
                if (chunkId == 0x61746164)
                {
                    dataPos = pos + 8;
                    dataSize = chunkSize;
                    break;
                }
                pos += 8 + chunkSize + (chunkSize % 2);
            }
            if (dataPos < 0 || dataPos + dataSize > wav.Length) return null;
            if (bitsPerSample != 16) { MelonLoader.MelonLogger.Warning("[TestMod] WAV not 16-bit: " + path); return null; }
            int sampleCount = dataSize / 2; // 16-bit samples
            int frameCount = sampleCount / channels;
            var data = new Il2CppStructArray<float>(sampleCount);
            for (int i = 0; i < sampleCount; i++)
            {
                short s = BitConverter.ToInt16(wav, dataPos + i * 2);
                data[i] = s / 32768f;
            }
            var clip = AudioClip.Create(name, frameCount, channels, sampleRate, false);
            clip.SetData(data, 0);
            MelonLoader.MelonLogger.Msg("[TestMod] Loaded audio from disk: " + path + " (" + channels + "ch " + sampleRate + "Hz " + frameCount + " frames)");
            return clip;
        }

        private static void EnsureBundleLoaded()
        {
            if (isBundleLoaded) return;
            string bundlePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", bundleName));
            MelonLoader.MelonLogger.Msg($"[TestMod] Loading AssetBundle at: {bundlePath} (exists={File.Exists(bundlePath)})");
            try
            {
                // Prefer LoadFromFile (more reliable on il2cpp/Unity 6).
                assetBundle = AssetBundle.LoadFromFile(bundlePath);
                MelonLoader.MelonLogger.Msg("[TestMod] AssetBundle.LoadFromFile => " + (assetBundle != null ? "OK" : "null"));
            }
            catch (System.Exception ex)
            {
                MelonLoader.MelonLogger.Warning("[TestMod] LoadFromFile failed: " + ex.Message);
            }

            if (assetBundle == null)
            {
                try
                {
                    byte[] bundleData = System.IO.File.ReadAllBytes(bundlePath);
                    assetBundle = AssetBundle.LoadFromMemory(new Il2CppStructArray<byte>(bundleData));
                    MelonLoader.MelonLogger.Msg("[TestMod] AssetBundle.LoadFromMemory => " + (assetBundle != null ? "OK" : "null"));
                }
                catch (System.Exception ex)
                {
                    MelonLoader.MelonLogger.Warning("[TestMod] LoadFromMemory failed: " + ex.Message);
                }
            }

            // Diagnostics: list asset names if possible.
            try
            {
                if (assetBundle != null)
                {
                    var names = assetBundle.GetAllAssetNames();
                    if (names != null)
                    {
                        MelonLoader.MelonLogger.Msg("[TestMod] Bundle asset names count=" + names.Length);
                        for (int i = 0; i < names.Length; i++)
                            MelonLoader.MelonLogger.Msg("[TestMod]   asset[" + i + "]=" + names[i]);
                    }
                }
            }
            catch (System.Exception ex)
            {
                MelonLoader.MelonLogger.Warning("[TestMod] GetAllAssetNames failed: " + ex.Message);
            }

            isBundleLoaded = true;
        }

        private static UnityEngine.Object LoadTextureFromDisk(string name)
        {
            try
            {
                string baseDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Mods"));
                string[] candidates = new string[]
                {
                    Path.Combine(baseDir, name + ".png"),
                    Path.Combine(baseDir, "Textures", name + ".png"),
                    Path.Combine(baseDir, name + ".jpg"),
                    Path.Combine(baseDir, "Textures", name + ".jpg"),
                };
                string found = null;
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (File.Exists(candidates[i])) { found = candidates[i]; break; }
                }
                if (found == null) return null;

                byte[] data = File.ReadAllBytes(found);
                // Create texture and load image bytes. IL2CPP Unity usually exposes ImageConversion.LoadImage.
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                bool ok = false;
                try
                {
                    ok = UnityEngine.ImageConversion.LoadImage(tex, new Il2CppStructArray<byte>(data), false);
                }
                catch (System.Exception ex)
                {
                    MelonLoader.MelonLogger.Warning("[TestMod] ImageConversion.LoadImage(data[]) failed: " + ex.Message);
                }
                if (!ok)
                {
                    try
                    {
                        // Some interop versions expose byte[] differently
                        ok = UnityEngine.ImageConversion.LoadImage(tex, data, false);
                    }
                    catch (System.Exception) { }
                }
                if (!ok)
                {
                    // Try the instance method if present on this Unity version.
                    try
                    {
                        var mi = typeof(Texture2D).GetMethod("LoadImage", new System.Type[] { typeof(Il2CppStructArray<byte>) });
                        if (mi != null)
                        {
                            object r = mi.Invoke(tex, new object[] { new Il2CppStructArray<byte>(data) });
                            ok = r is bool b && b;
                        }
                    }
                    catch (System.Exception ex)
                    {
                        MelonLoader.MelonLogger.Warning("[TestMod] Texture2D.LoadImage reflection failed: " + ex.Message);
                    }
                }
                if (!ok)
                {
                    MelonLoader.MelonLogger.Warning("[TestMod] Failed to decode texture from disk: " + found);
                    return null;
                }
                tex.name = name;
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                MelonLoader.MelonLogger.Msg("[TestMod] Loaded texture from disk: " + found + " (" + tex.width + "x" + tex.height + ")");
                return tex;
            }
            catch (System.Exception ex)
            {
                MelonLoader.MelonLogger.Warning("[TestMod] LoadTextureFromDisk failed for '" + name + "': " + ex.Message);
                return null;
            }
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

                // Strategy 1: typed LoadAllAssets(type) - avoids parameterless ReadOnlySpan issue on some interop versions.
                try
                {
                    var all = bundle.LoadAllAssets(type);
                    if (all != null)
                    {
                        for (int i = 0; i < all.Length; i++)
                        {
                            var a = all[i];
                            if (a == null) continue;
                            if (string.Equals(a.name, name, StringComparison.Ordinal))
                                return a;
                        }
                    }
                }
                catch (System.Exception ex)
                {
                    MelonLoader.MelonLogger.Warning($"[TestMod] LoadAllAssets(type) failed for '{name}': {ex.Message}");
                }

                // Strategy 2: parameterless LoadAllAssets() (may throw ReadOnlySpan issue on this runtime).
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
                                return a;
                        }
                    }
                }
                catch (System.Exception ex)
                {
                    MelonLoader.MelonLogger.Warning($"[TestMod] LoadAllAssets() failed for '{name}': {ex.Message}");
                }

                // Strategy 3: direct name-based LoadAsset(name, type).
                try
                {
                    var a = bundle.LoadAsset(name, type);
                    if (a != null) return a;
                }
                catch (System.Exception ex)
                {
                    MelonLoader.MelonLogger.Warning($"[TestMod] LoadAsset(name,type) failed for '{name}': {ex.Message}");
                }

                // Strategy 4: direct name-based LoadAsset(name).
                try
                {
                    var a = bundle.LoadAsset(name);
                    if (a != null) return a;
                }
                catch (System.Exception ex)
                {
                    MelonLoader.MelonLogger.Warning($"[TestMod] LoadAsset(name) failed for '{name}': {ex.Message}");
                }

                // Strategy 5: try FindObjectsOfTypeAll for already-loaded assets (last resort).
                try
                {
                    var all = Resources.FindObjectsOfTypeAll<UnityEngine.Object>();
                    for (int i = 0; i < all.Length; i++)
                    {
                        var a = all[i];
                        if (a == null) continue;
                        if (string.Equals(a.name, name, StringComparison.Ordinal))
                            return a;
                    }
                }
                catch (System.Exception ex)
                {
                    MelonLoader.MelonLogger.Warning($"[TestMod] FindObjectsOfTypeAll fallback failed for '{name}': {ex.Message}");
                }

                MelonLoader.MelonLogger.Warning($"[TestMod] Could not load asset '{name}' (all strategies failed)");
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
