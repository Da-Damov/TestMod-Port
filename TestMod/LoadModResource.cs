using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppInterop.Runtime.Runtime;
using UnityEngine;

namespace TestMod
{
    public static class LoadModResource
    {
        private static string bundleName = "Mods/testmodresources";
        private static Dictionary<string, UnityEngine.Object> resources = new Dictionary<string, UnityEngine.Object>();
        private static AssetBundle assetBundle;
        private static bool isBundleLoaded = false;

        private static MethodInfo _loadAssetInjected;
        private static Type _spanType;
        private static FieldInfo _spanBegin;
        private static FieldInfo _spanLength;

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
            Debug.Log("Loaded res: " + resources[name].name);
            return resources[name].TryCast<T>();
        }

        private static unsafe UnityEngine.Object LoadAssetCompat(AssetBundle bundle, string name, Il2CppSystem.Type type)
        {
            EnsureInjected();
            fixed (char* ptr = name)
            {
                object span = Activator.CreateInstance(_spanType);
                _spanBegin.SetValue(span, (IntPtr)ptr);
                _spanLength.SetValue(span, name?.Length ?? 0);
                object[] args = new object[] { IL2CPP.Il2CppObjectBaseToPtrNotNull(bundle), span, type };
                IntPtr gcHandle = (IntPtr)_loadAssetInjected.Invoke(null, args);
                if (gcHandle == IntPtr.Zero)
                {
                    return null;
                }
                return UnityEngine.Bindings.Unmarshal.UnmarshalUnityObject<UnityEngine.Object>(gcHandle);
            }
        }

        private static void EnsureInjected()
        {
            if (_loadAssetInjected != null)
            {
                return;
            }
            _loadAssetInjected = typeof(AssetBundle).GetMethod("LoadAsset_Internal_Injected", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            _spanType = typeof(UnityEngine.Object).Assembly.GetType("UnityEngine.Bindings.ManagedSpanWrapper");
            if (_spanType == null)
            {
                throw new InvalidOperationException("ManagedSpanWrapper type not found");
            }
            _spanBegin = _spanType.GetField("begin", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
            _spanLength = _spanType.GetField("length", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
            if (_loadAssetInjected == null || _spanBegin == null || _spanLength == null)
            {
                throw new InvalidOperationException($"AssetBundle injected load members not found (method={_loadAssetInjected != null}, span={_spanType != null}, begin={_spanBegin != null}, length={_spanLength != null})");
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
                    catch (System.NullReferenceException)
                    {
                        foreach (var atlas in Resources.FindObjectsOfTypeAll<UIAtlas>())
                        {
                            if (atlas.name == "Icons")
                            {
                                originalMat = atlas.spriteMaterial;
                            }
                        }
                    }
                    Material newMat = new Material(originalMat);
                    newMat.mainTexture = LoadResource<Texture2D>("ModIcons");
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
