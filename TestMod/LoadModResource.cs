using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace TestMod
{
    public static class LoadModResource
    {
        private static readonly Dictionary<string, UnityEngine.Object> resources = new Dictionary<string, UnityEngine.Object>();
        public static readonly Dictionary<string, GameObject> SpawnedModels = new Dictionary<string, GameObject>();
        public static readonly Dictionary<string, GameObject> HideRoots = new Dictionary<string, GameObject>();
        public static readonly Dictionary<string, Vector3> DefaultPos = new Dictionary<string, Vector3>();
        public static readonly Dictionary<string, Vector3> DefaultRot = new Dictionary<string, Vector3>();
        public static readonly Dictionary<string, Vector3> DefaultScale = new Dictionary<string, Vector3>();

        public static void AddResource<T>(T resource, string name) where T : UnityEngine.Object
        {
            if (!resources.ContainsKey(name))
                resources.Add(name, resource);
        }

        public static T LoadResource<T>(string name) where T : UnityEngine.Object
        {
            if (!resources.ContainsKey(name))
            {
                UnityEngine.Object loaded = null;
                try
                {
                    if (typeof(T) == typeof(Texture2D))
                        loaded = LoadTextureFromDisk(name);
                    else if (typeof(T) == typeof(AudioClip))
                        loaded = LoadAudioFromDisk(name);
                    else if (typeof(T) == typeof(GameObject))
                        loaded = BuildRuntimeModel(name);
                }
                catch (Exception ex)
                {
                    MelonLoader.MelonLogger.Warning("[TestMod] LoadResource failed for '" + name + "': " + ex.Message);
                }

                // Generic disk texture fallback for any request (some callers may ask as Object)
                if (loaded == null)
                {
                    // no bundle loading: old bundle contains Unity-5 shaders that break Unity 6 lighting
                }

                resources[name] = loaded;
            }
            return resources[name] != null ? resources[name].TryCast<T>() : null;
        }

        private static string ModsDir()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Mods"));
        }

        private static string FindFile(params string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
                if (File.Exists(candidates[i])) return candidates[i];
            return null;
        }

        private static UnityEngine.Object LoadTextureFromDisk(string name)
        {
            try
            {
                string baseDir = ModsDir();
                string found = FindFile(
                    Path.Combine(baseDir, name + ".png"),
                    Path.Combine(baseDir, "Textures", name + ".png"),
                    Path.Combine(baseDir, "Extracted", name + ".png"),
                    Path.Combine(baseDir, name + ".jpg"),
                    Path.Combine(baseDir, "Textures", name + ".jpg")
                );
                if (found == null) return null;

                byte[] data = File.ReadAllBytes(found);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                bool ok = false;
                try { ok = UnityEngine.ImageConversion.LoadImage(tex, new Il2CppStructArray<byte>(data), false); }
                catch (Exception ex) { MelonLoader.MelonLogger.Warning("[TestMod] ImageConversion.LoadImage failed: " + ex.Message); }
                if (!ok)
                {
                    try { ok = UnityEngine.ImageConversion.LoadImage(tex, data, false); } catch (Exception) { }
                }
                if (!ok)
                {
                    MelonLoader.MelonLogger.Warning("[TestMod] Failed to decode texture: " + found);
                    UnityEngine.Object.Destroy(tex);
                    return null;
                }
                tex.name = name;
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Repeat;
                MelonLoader.MelonLogger.Msg("[TestMod] Loaded texture from disk: " + found + " (" + tex.width + "x" + tex.height + ")");
                return tex;
            }
            catch (Exception ex)
            {
                MelonLoader.MelonLogger.Warning("[TestMod] LoadTextureFromDisk failed for '" + name + "': " + ex.Message);
                return null;
            }
        }

        private static UnityEngine.Object LoadAudioFromDisk(string name)
        {
            try
            {
                string baseDir = ModsDir();
                string found = FindFile(
                    Path.Combine(baseDir, name + ".wav"),
                    Path.Combine(baseDir, "Extracted", name + ".wav")
                );
                if (found == null) return null;
                return LoadWav(name, File.ReadAllBytes(found), found);
            }
            catch (Exception ex)
            {
                MelonLoader.MelonLogger.Warning("[TestMod] LoadAudioFromDisk failed for '" + name + "': " + ex.Message);
                return null;
            }
        }

        private static UnityEngine.Object LoadWav(string name, byte[] wav, string path)
        {
            if (wav.Length < 44) return null;
            int channels = BitConverter.ToInt16(wav, 22);
            int sampleRate = BitConverter.ToInt32(wav, 24);
            int bitsPerSample = BitConverter.ToInt16(wav, 34);
            int pos = 12;
            int dataPos = -1; int dataSize = 0;
            while (pos + 8 <= wav.Length)
            {
                int chunkId = BitConverter.ToInt32(wav, pos);
                int chunkSize = BitConverter.ToInt32(wav, pos + 4);
                if (chunkId == 0x61746164) { dataPos = pos + 8; dataSize = chunkSize; break; }
                pos += 8 + chunkSize + (chunkSize % 2);
            }
            if (dataPos < 0 || dataPos + dataSize > wav.Length) return null;
            if (bitsPerSample != 16) { MelonLoader.MelonLogger.Warning("[TestMod] WAV not 16-bit: " + path); return null; }
            int sampleCount = dataSize / 2;
            int frameCount = sampleCount / channels;
            var data = new Il2CppStructArray<float>(sampleCount);
            for (int i = 0; i < sampleCount; i++)
                data[i] = BitConverter.ToInt16(wav, dataPos + i * 2) / 32768f;
            var clip = AudioClip.Create(name, frameCount, channels, sampleRate, false);
            clip.SetData(data, 0);
            MelonLoader.MelonLogger.Msg("[TestMod] Loaded audio from disk: " + path);
            return clip;
        }

        // ---------- Runtime model building (replaces broken old-Unity bundle loading) ----------

        private static UnityEngine.Object BuildRuntimeModel(string name)
        {
            // RainbowParticles: skip (fallback exists). Building particle systems is not practical.
            if (name == "RainbowParticles") return null;

            string meshName;
            string textureName;
            Vector3 localPos;
            Vector3 localEuler;
            Vector3 localScale;

            switch (name)
            {
                case "RainbowRod":
                    meshName = "Cube_1";
                    textureName = "RainbowStarRod";
                    localPos = new Vector3(-0.0018f, 0.011f, 0.0017f);
                    localEuler = new Vector3(-45f, 0f, 0f);
                    localScale = new Vector3(0.8f, 0.85f, 0.8f);
                    break;
                case "SusSword":
                    meshName = "Cube";
                    textureName = "SusSword";
                    localPos = new Vector3(35f, 80f, 0f);
                    localEuler = new Vector3(120f, 160f, 170f);
                    localScale = new Vector3(2500f, 2500f, 2500f);
                    break;
                case "CustomBow":
                    meshName = "Elven Long Bow";
                    textureName = "Elven Long Bow Diffuse";
                    localPos = new Vector3(0f, 0f, 0f);
                    localEuler = new Vector3(0f, 60f, -90f);
                    localScale = new Vector3(3.65f, 2.8f, 2.5f);
                    break;
                default:
                    return null;
            }

            Mesh mesh = LoadMeshFromJson(meshName);
            if (mesh == null)
            {
                MelonLoader.MelonLogger.Warning("[TestMod] No mesh for model '" + name + "' (mesh " + meshName + ")");
                return null;
            }

            Texture2D tex = LoadResource<Texture2D>(textureName);
            Material mat = CreateModelMaterial(tex);
            if (mat == null)
            {
                MelonLoader.MelonLogger.Warning("[TestMod] No material/shader found for model '" + name + "'");
                return null;
            }

            var go = new GameObject(name);
            go.SetActive(false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = localScale;

            MelonLoader.MelonLogger.Msg("[TestMod] Built runtime model '" + name + "' (mesh=" + meshName + ", tex=" + textureName + ")");
            return go;
        }

        private static Shader FindShader(string name)
        {
            try { var s = Shader.Find(name); if (s != null) return s; } catch (Exception) { }
            return null;
        }

        private static Material CreateModelMaterial(Texture2D tex)
        {
            try
            {
                // Clone a real in-game mesh material so shader/pipeline keywords match exactly.
                foreach (var r in Resources.FindObjectsOfTypeAll<MeshRenderer>())
                {
                    if (r == null) continue;
                    var sm = r.sharedMaterial;
                    if (sm == null || sm.shader == null) continue;
                    string sn = sm.shader.name ?? "";
                    if (sn.Contains("Hidden") || sn.Contains("GUI") || sn.Contains("Sprite") || sn.Contains("Particle") || sn.Contains("UI")) continue;
                    // Prefer a simple diffuse/lit shader
                    var mat = new Material(sm);
                    if (tex != null) mat.mainTexture = tex;
                    return mat;
                }
                foreach (var r in Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>())
                {
                    if (r == null) continue;
                    var sm = r.sharedMaterial;
                    if (sm == null || sm.shader == null) continue;
                    string sn = sm.shader.name ?? "";
                    if (sn.Contains("Hidden") || sn.Contains("GUI") || sn.Contains("Sprite")) continue;
                    var mat = new Material(sm);
                    if (tex != null) mat.mainTexture = tex;
                    return mat;
                }
            }
            catch (Exception ex)
            {
                MelonLoader.MelonLogger.Warning("[TestMod] CreateModelMaterial borrow failed: " + ex.Message);
            }

            // Fallback: shader by name
            Shader shader = FindSafeShader();
            if (shader == null) return null;
            var m2 = new Material(shader);
            if (tex != null) m2.mainTexture = tex;
            return m2;
        }

        private static Shader FindSafeShader()
        {
            // Prefer known-good pipeline shaders by name.
            var s =
                FindShader("Universal Render Pipeline/Lit")
                ?? FindShader("Universal Render Pipeline/Simple Lit")
                ?? FindShader("Standard")
                ?? FindShader("Mobile/Diffuse")
                ?? FindShader("Unlit/Texture");
            if (s != null) return s;

            // Last resort: borrow from an existing mesh renderer.
            try
            {
                foreach (var r in Resources.FindObjectsOfTypeAll<MeshRenderer>())
                {
                    if (r == null) continue;
                    var m = r.sharedMaterial;
                    if (m == null) continue;
                    var sh = m.shader;
                    if (sh == null) continue;
                    string sn = sh.name ?? "";
                    if (sn.Contains("Hidden") || sn.Contains("GUI") || sn.Contains("Sprite") || sn.Contains("Particle")) continue;
                    return sh;
                }
            }
            catch (Exception) { }
            return null;
        }

        private static Mesh LoadMeshFromJson(string meshName)
        {
            try
            {
                string baseDir = ModsDir();
                string found = FindFile(
                    Path.Combine(baseDir, "Meshes", meshName + ".json"),
                    Path.Combine(baseDir, meshName + ".json")
                );
                if (found == null)
                {
                    MelonLoader.MelonLogger.Warning("[TestMod] Mesh json not found: " + meshName);
                    return null;
                }
                string json = File.ReadAllText(found);
                float[] v = ParseFloatArray(json, "v");
                float[] n = ParseFloatArray(json, "n");
                float[] uv = ParseFloatArray(json, "uv");
                int[] t = ParseIntArray(json, "t");
                if (v == null || t == null || v.Length < 9 || t.Length < 3) return null;

                int vcount = v.Length / 3;
                var vertices = new Il2CppStructArray<Vector3>(vcount);
                for (int i = 0; i < vcount; i++)
                    vertices[i] = new Vector3(v[i * 3], v[i * 3 + 1], v[i * 3 + 2]);

                Vector3[] normsManaged = null;
                var normals = new Il2CppStructArray<Vector3>(vcount);
                bool hasN = n != null && n.Length == vcount * 3;
                if (hasN)
                {
                    for (int i = 0; i < vcount; i++)
                        normals[i] = new Vector3(n[i * 3], n[i * 3 + 1], n[i * 3 + 2]);
                }

                var uvs = new Il2CppStructArray<Vector2>(vcount);
                bool hasUv = uv != null && uv.Length == vcount * 2;
                if (hasUv)
                {
                    for (int i = 0; i < vcount; i++)
                        uvs[i] = new Vector2(uv[i * 2], uv[i * 2 + 1]);
                }

                var tris = new Il2CppStructArray<int>(t.Length);
                for (int i = 0; i < t.Length; i++) tris[i] = t[i];

                var mesh = new Mesh();
                mesh.name = meshName;
                mesh.vertices = vertices;
                if (hasN) mesh.normals = normals;
                if (hasUv) mesh.uv = uvs;
                mesh.triangles = tris;
                if (!hasN) mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                MelonLoader.MelonLogger.Msg("[TestMod] Loaded mesh: " + meshName + " v=" + vcount + " t=" + (t.Length / 3) + " from " + found);
                return mesh;
            }
            catch (Exception ex)
            {
                MelonLoader.MelonLogger.Warning("[TestMod] LoadMeshFromJson failed for '" + meshName + "': " + ex.Message);
                return null;
            }
        }

        // Minimal JSON array parsers for our own mesh format: {"v":[...],"n":[...],"uv":[...],"t":[...]}
        private static float[] ParseFloatArray(string json, string key)
        {
            string inner = ExtractArray(json, key);
            if (inner == null) return null;
            return ParseFloats(inner);
        }
        private static int[] ParseIntArray(string json, string key)
        {
            string inner = ExtractArray(json, key);
            if (inner == null) return null;
            return ParseInts(inner);
        }
        private static string ExtractArray(string json, string key)
        {
            string needle = "\"" + key + "\"";
            int i = json.IndexOf(needle, StringComparison.Ordinal);
            if (i < 0) return null;
            int colon = json.IndexOf(':', i + needle.Length);
            if (colon < 0) return null;
            int start = json.IndexOf('[', colon);
            if (start < 0) return null;
            int depth = 0;
            for (int j = start; j < json.Length; j++)
            {
                if (json[j] == '[') depth++;
                else if (json[j] == ']') { depth--; if (depth == 0) return json.Substring(start + 1, j - start - 1); }
            }
            return null;
        }
        private static float[] ParseFloats(string s)
        {
            var list = new List<float>(1024);
            int start = -1;
            for (int i = 0; i <= s.Length; i++)
            {
                bool isNum = i < s.Length && (char.IsDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E');
                if (isNum) { if (start < 0) start = i; }
                else if (start >= 0)
                {
                    if (float.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out float val)) list.Add(val);
                    start = -1;
                }
            }
            return list.ToArray();
        }
        private static int[] ParseInts(string s)
        {
            var list = new List<int>(1024);
            int start = -1;
            for (int i = 0; i <= s.Length; i++)
            {
                bool isNum = i < s.Length && (char.IsDigit(s[i]) || s[i] == '-');
                if (isNum) { if (start < 0) start = i; }
                else if (start >= 0)
                {
                    if (int.TryParse(s.Substring(start, i - start), NumberStyles.Integer, CultureInfo.InvariantCulture, out int val)) list.Add(val);
                    start = -1;
                }
            }
            return list.ToArray();
        }

        // ---------- Attach helpers ----------

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            if (go == null) return;
            try
            {
                go.layer = layer;
                foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                    if (t != null) t.gameObject.layer = layer;
            }
            catch { }
        }

        public static void Attach(GameObject parent, string resourceName)
        {
            GameObject child = LoadResource<GameObject>(resourceName);
            if (child == null) return;
            Vector3 pos = child.transform.localPosition;
            Quaternion rot = child.transform.localRotation;
            Vector3 scl = child.transform.localScale;
            child.transform.parent = parent.transform;
            child.transform.localPosition = pos;
            child.transform.localRotation = rot;
            child.transform.localScale = scl;
            if (parent.layer != 0) SetLayerRecursively(child, parent.layer);
            child.SetActive(true);
            SpawnedModels[resourceName] = child;
            if (!DefaultPos.ContainsKey(resourceName))
            {
                DefaultPos[resourceName] = child.transform.localPosition;
                DefaultRot[resourceName] = child.transform.localEulerAngles;
                DefaultScale[resourceName] = child.transform.localScale;
            }
        }

        /// <summary>
        /// Replace mesh/material on existing renderer, preserving animation/components.
        /// Hides extra vanilla renderers to avoid double-visual.
        /// Falls back to AttachVisual if no suitable renderer found.
        /// </summary>
        public static void HideRenderers(GameObject root)
        {
            if (root == null) return;
            try { foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = false; } catch { }
        }

        public static Material CreatePlainMaterial(Color color)
        {
            var shader = FindSafeShader();
            if (shader == null) return null;
            var mat = new Material(shader);
            mat.color = color;
            return mat;
        }

        public static void ReplaceVisual(GameObject handTool, string resourceName, GameObject extraHideRoot = null)
        {
            GameObject model = LoadResource<GameObject>(resourceName);
            if (model == null || handTool == null) return;
            try
            {
                var srcMf = model.GetComponent<MeshFilter>();
                var srcMr = model.GetComponent<MeshRenderer>();
                if (srcMf == null || srcMr == null) { AttachVisual(handTool, resourceName, extraHideRoot); return; }

                // Collect candidate targets from handTool first, then extraHideRoot.
                var candidates = new System.Collections.Generic.List<MeshRenderer>();
                var skinnedCandidates = new System.Collections.Generic.List<SkinnedMeshRenderer>();
                void Collect(GameObject root)
                {
                    if (root == null) return;
                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                        if (r != null && !candidates.Contains(r)) candidates.Add(r);
                    foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (r != null && !skinnedCandidates.Contains(r)) skinnedCandidates.Add(r);
                }
                Collect(handTool);
                if (extraHideRoot != null && extraHideRoot != handTool) Collect(extraHideRoot);

                MeshRenderer targetMr = candidates.Count > 0 ? candidates[0] : null;
                SkinnedMeshRenderer targetSr = (targetMr == null && skinnedCandidates.Count > 0) ? skinnedCandidates[0] : null;

                // Hide all mesh/skinned renderers in both roots except chosen target.
                void HideAll(GameObject root)
                {
                    if (root == null) return;
                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                        if (r != null && r != targetMr) r.enabled = false;
                    foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (r != null && r != targetSr) r.enabled = false;
                    // catch any other renderer types
                    try {
                        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                        {
                            if (r == null) continue;
                            bool isTarget = (targetMr != null && r == targetMr) || (targetSr != null && r == targetSr);
                            if (!isTarget) r.enabled = false;
                        }
                    } catch { }
                }
                HideAll(handTool);
                if (extraHideRoot != null) HideAll(extraHideRoot);

                // hide parent renderers too (some visuals live above handTool)
                try
                {
                    var p = handTool.transform != null ? handTool.transform.parent : null;
                    int up = 0;
                    while (p != null && up < 4)
                    {
                        var pr = p.GetComponent<MeshRenderer>();
                        if (pr != null && pr != targetMr) pr.enabled = false;
                        var psr = p.GetComponent<SkinnedMeshRenderer>();
                        if (psr != null && psr != targetSr) psr.enabled = false;
                        p = p.parent; up++;
                    }
                }
                catch { }

                if (targetMr == null && targetSr == null)
                {
                    MelonLoader.MelonLogger.Warning("[TestMod] ReplaceVisual: no renderer target for " + resourceName + ", falling back");
                    AttachVisual(handTool, resourceName, extraHideRoot);
                    return;
                }

                if (targetMr != null)
                {
                    var targetMf = targetMr.GetComponent<MeshFilter>();
                    if (targetMf == null) targetMf = targetMr.gameObject.AddComponent<MeshFilter>();
                    targetMf.sharedMesh = srcMf.sharedMesh;
                    targetMr.sharedMaterial = srcMr.sharedMaterial;
                    targetMr.enabled = true;

                    var t = targetMr.transform;
                    t.localPosition = model.transform.localPosition;
                    t.localRotation = model.transform.localRotation;
                    t.localScale = model.transform.localScale;
                    int layer = handTool.layer;
                    if (layer == 0 && handTool.transform.parent != null) layer = handTool.transform.parent.gameObject.layer;
                    if (layer != 0) SetLayerRecursively(targetMr.gameObject, layer);

                    SpawnedModels[resourceName] = targetMr.gameObject;
                    if (!DefaultPos.ContainsKey(resourceName))
                    {
                        DefaultPos[resourceName] = t.localPosition;
                        DefaultRot[resourceName] = t.localEulerAngles;
                        DefaultScale[resourceName] = t.localScale;
                    }
                    MelonLoader.MelonLogger.Msg("[TestMod] ReplaceVisual applied " + resourceName + " on MeshRenderer " + t.name + " (mr=" + candidates.Count + " sr=" + skinnedCandidates.Count + ")");
                }
                else
                {
                    // Skinned target: swap mesh/material, keep its bones/transform animation.
                    targetSr.sharedMesh = srcMf.sharedMesh;
                    targetSr.sharedMaterial = srcMr.sharedMaterial;
                    targetSr.enabled = true;

                    var t = targetSr.transform;
                    t.localPosition = model.transform.localPosition;
                    t.localRotation = model.transform.localRotation;
                    t.localScale = model.transform.localScale;
                    int layer2 = handTool.layer;
                    if (layer2 == 0 && handTool.transform.parent != null) layer2 = handTool.transform.parent.gameObject.layer;
                    if (layer2 != 0) SetLayerRecursively(targetSr.gameObject, layer2);

                    SpawnedModels[resourceName] = targetSr.gameObject;
                    if (!DefaultPos.ContainsKey(resourceName))
                    {
                        DefaultPos[resourceName] = t.localPosition;
                        DefaultRot[resourceName] = t.localEulerAngles;
                        DefaultScale[resourceName] = t.localScale;
                    }
                    MelonLoader.MelonLogger.Msg("[TestMod] ReplaceVisual applied " + resourceName + " on SkinnedMeshRenderer " + t.name + " (mr=" + candidates.Count + " sr=" + skinnedCandidates.Count + ")");
                }
            }
            catch (Exception ex)
            {
                MelonLoader.MelonLogger.Warning("[TestMod] ReplaceVisual failed: " + ex.Message);
                AttachVisual(handTool, resourceName, extraHideRoot);
            }
        }

        /// <summary>
        /// Non-destructive: hide existing visual renderers on the hand tool and attach our model as a child.
        /// Keeps all weapon logic/components intact.
        /// </summary>
        public static void AttachVisual(GameObject handTool, string resourceName, GameObject extraHideRoot = null)
        {
            GameObject model = LoadResource<GameObject>(resourceName);
            if (model == null || handTool == null) return;

            // Collect original renderers so we can place our model at the same spot.
            var targets = new System.Collections.Generic.List<Transform>();
            try
            {
                void HideIn(GameObject root)
                {
                    if (root == null) return;
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        targets.Add(r.transform);
                        r.enabled = false;
                    }
                }

                HideIn(handTool);
                if (extraHideRoot != null && extraHideRoot != handTool) HideIn(extraHideRoot);

                // Also hide on parent chain
                var p = handTool.transform != null ? handTool.transform.parent : null;
                int up = 0;
                while (p != null && up < 4)
                {
                    foreach (var r in p.GetComponents<Renderer>())
                        if (r != null) { targets.Add(p); r.enabled = false; }
                    p = p.parent;
                    up++;
                }
            }
            catch (Exception ex)
            {
                MelonLoader.MelonLogger.Warning("[TestMod] AttachVisual hide renderers failed: " + ex.Message);
            }

            // Prefer attaching next to the first original renderer's transform (most accurate placement).
            Transform parent = handTool.transform;
            Vector3 pos = model.transform.localPosition;
            Quaternion rot = model.transform.localRotation;
            Vector3 scl = model.transform.localScale;
            if (targets.Count > 0 && targets[0] != null)
            {
                parent = targets[0].parent != null ? targets[0].parent : targets[0];
                // if we attached to renderer's own transform parent, keep model local defaults
            }

            try
            {
                var inst = UnityEngine.Object.Instantiate(model);
                inst.name = resourceName;
                inst.transform.SetParent(parent, false);
                inst.transform.localPosition = pos;
                inst.transform.localRotation = rot;
                inst.transform.localScale = scl;
                int layer = handTool.layer;
                if (layer == 0 && handTool.transform.parent != null) layer = handTool.transform.parent.gameObject.layer;
                if (layer != 0) SetLayerRecursively(inst, layer);
                inst.SetActive(true);
                SpawnedModels[resourceName] = inst;
                if (!DefaultPos.ContainsKey(resourceName))
                {
                    DefaultPos[resourceName] = inst.transform.localPosition;
                    DefaultRot[resourceName] = inst.transform.localEulerAngles;
                    DefaultScale[resourceName] = inst.transform.localScale;
                }
            }
            catch (Exception ex)
            {
                MelonLoader.MelonLogger.Warning("[TestMod] AttachVisual instantiate failed: " + ex.Message);
            }
        }

        public static void AssignChild(GameObject parent, GameObject child)
        {
            if (child == null) return;
            Vector3 pos = child.transform.localPosition;
            Quaternion rot = child.transform.localRotation;
            Vector3 scl = child.transform.localScale;
            child.transform.parent = parent.transform;
            child.transform.localPosition = pos;
            child.transform.localRotation = rot;
            child.transform.localScale = scl;
            child.SetActive(true);
        }

        // ---------- Icon atlas ----------

        private static UIAtlas iconAtlas;
        public static UIAtlas IconAtlas
        {
            get
            {
                if (iconAtlas == null)
                {
                    Material originalMat = null;
                    try { originalMat = QuestManager.FindAtlas("Icons").spriteMaterial; }
                    catch (Exception)
                    {
                        try
                        {
                            foreach (var atlas in Resources.FindObjectsOfTypeAll<UIAtlas>())
                            {
                                if (atlas != null && atlas.name == "Icons") { originalMat = atlas.spriteMaterial; break; }
                            }
                        }
                        catch (Exception) { }
                    }
                    if (originalMat == null)
                    {
                        MelonLoader.MelonLogger.Warning("[TestMod] IconAtlas: original Icons material not found");
                        return null;
                    }
                    Material newMat = new Material(originalMat);
                    Texture2D tex = LoadResource<Texture2D>("ModIcons");
                    if (tex != null) newMat.mainTexture = tex;
                    else MelonLoader.MelonLogger.Warning("[TestMod] IconAtlas: ModIcons texture not loaded, using fallback");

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
