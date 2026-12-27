using HarmonyLib;
using MelonLoader;
using System;
using System.Collections;
using System.IO;
using Il2Cpp;
using Il2CppSystem.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TestMod
{
    public class Test : MelonMod
    {
        private Vector3 cameraLocalPos;
        InventoryCollector inventoryCollector;
        private float speed = 1f;
        private GameObject lootPrefab;
        GameObject canvasObject;
        private Application.LogCallback logCallback;

        /// <summary>
        /// Canvas is created but not interactable!
        /// </summary>
        private void CreateCanvas()
        {
            int layerUI = LayerMask.NameToLayer("UI");

            if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
            {
                GameObject eventSystem = new GameObject("EventSystem");
                eventSystem.AddComponent<EventSystem>();
                eventSystem.AddComponent<StandaloneInputModule>();
                eventSystem.layer = layerUI;
                LoggerInstance.Msg("+Event System Added!");
            }

            canvasObject = new GameObject("DebugCanvas");
            canvasObject.tag = "UI";
            canvasObject.layer = layerUI;
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.sortingOrder = 100;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            // Add CanvasScaler for UI scaling
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            // Add a Panel to hold the debug text
            GameObject panelObject = new GameObject("DebugPanel");
            panelObject.tag = "UI";
            panelObject.layer = layerUI;
            panelObject.transform.SetParent(canvasObject.transform);
            RectTransform panelRect = panelObject.AddComponent<RectTransform>();
            panelRect.sizeDelta = new Vector2(400, 100);
            panelRect.anchoredPosition = new Vector2(0, 300);

            Image panelImage = panelObject.AddComponent<Image>();
            panelImage.color = new Color(0, 0, 0, 0.5f); // Semi-transparent black

            // Create the Text UI element
            GameObject textObject = new GameObject("DebugText");
            textObject.tag = "UI";
            textObject.layer = layerUI;
            textObject.transform.SetParent(panelObject.transform);
            RectTransform textRect = textObject.AddComponent<RectTransform>();
            textRect.sizeDelta = new Vector2(400, 100);
            textRect.anchoredPosition = Vector2.zero;

            var debugText = textObject.AddComponent<Text>();
            debugText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            debugText.text = "Debug Info: ";
            debugText.fontSize = 24;
            debugText.alignment = TextAnchor.MiddleCenter;
            debugText.color = Color.white;

            // Create an Input Field
            GameObject inputFieldObject = new GameObject("InputField");
            inputFieldObject.tag = "UI";
            inputFieldObject.layer = layerUI;
            inputFieldObject.transform.SetParent(panelObject.transform);
            RectTransform inputFieldRect = inputFieldObject.AddComponent<RectTransform>();
            inputFieldRect.sizeDelta = new Vector2(300, 50);
            inputFieldRect.anchoredPosition = new Vector2(0, 25);

            Image inputFieldBg = inputFieldObject.AddComponent<Image>();
            inputFieldBg.color = Color.white; // Background color
            inputFieldBg.raycastTarget = true;
            var inputField = inputFieldObject.AddComponent<InputField>();

            // Create InputField Text
            GameObject inputTextObject = new GameObject("InputText");
            inputTextObject.tag = "UI";
            inputTextObject.layer = layerUI;
            inputTextObject.transform.SetParent(inputFieldObject.transform);
            RectTransform inputTextRect = inputTextObject.AddComponent<RectTransform>();
            inputTextRect.sizeDelta = new Vector2(280, 40);
            inputTextRect.anchoredPosition = Vector2.zero;

            Text inputText = inputTextObject.AddComponent<Text>();
            inputText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            inputText.text = "";
            inputText.fontSize = 24;
            inputText.alignment = TextAnchor.MiddleLeft;
            inputText.color = Color.black;

            inputField.textComponent = inputText;

            // Create a Button
            GameObject btnObject = new GameObject("Button");
            btnObject.tag = "UI";
            btnObject.layer = layerUI;
            btnObject.transform.SetParent(panelObject.transform);
            RectTransform btnRect = btnObject.AddComponent<RectTransform>();
            btnRect.sizeDelta = new Vector2(300, 50);
            btnRect.anchoredPosition = new Vector2(0, -25);

            Image btnImage = btnObject.AddComponent<Image>();
            btnImage.color = Color.gray;
            btnImage.raycastTarget = true;

            Button btn = btnObject.AddComponent<Button>();
            btn.interactable = true;
            btn.targetGraphic = btnImage;
            UnityEngine.Events.UnityAction collectAction = (UnityEngine.Events.UnityAction)(() =>
            {
                if (inventoryCollector != null)
                {
                    inventoryCollector.Collect(inputField.text, 0, 100);
                    MelonLogger.Msg($"Collected item: {inputField.text}");
                }
                else
                {
                    MelonLogger.Error("inventoryCollector is null!");
                }
            });
            btn.onClick.AddListener(collectAction);

            // Create Button Text
            GameObject btnTextObject = new GameObject("ButtonText");
            btnTextObject.tag = "UI";
            btnTextObject.layer = layerUI;
            btnTextObject.transform.SetParent(btnObject.transform);
            RectTransform btnTextRect = btnTextObject.AddComponent<RectTransform>();
            btnTextRect.sizeDelta = new Vector2(280, 40);
            btnTextRect.anchoredPosition = Vector2.zero;

            Text btnText = btnTextObject.AddComponent<Text>();
            btnText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            btnText.text = "Collect";
            btnText.fontSize = 24;
            btnText.alignment = TextAnchor.MiddleCenter;
            btnText.color = Color.white;
        }

        int modId16 = 300;

        // Simple runtime transform tuner (keyboard-only)
        private bool showTuner = false;
        private int tunerIndex = 0;
        private int tunerField = 3; // 0..8: PosX,PosY,PosZ,RotX,RotY,RotZ,ScaleX,ScaleY,ScaleZ
        private readonly string[] tunerNames = new string[] { "CustomBow", "SusSword", "RainbowRod" };
        private readonly string[] tunerFields = new string[] { "PosX", "PosY", "PosZ", "RotX", "RotY", "RotZ", "ScaleX", "ScaleY", "ScaleZ" };
        private Vector3 tunerPos = Vector3.zero;
        private Vector3 tunerRot = Vector3.zero;
        private Vector3 tunerScale = Vector3.one;

        // Sword swing animation
        private float swordAnimSpeed = 8f;
        private float swordAnimT = 0f;
        private bool swordAnimPlaying = false;
        private bool swordAnimForward = true;
        private Vector3 swordAnimBasePos = new Vector3(35f, 80f, 0f);
        private Vector3 swordAnimTargetPos = new Vector3(35f, 40f, 135f);

        private void LoadTunerFromCurrent()
        {
            string name = tunerNames[tunerIndex];
            if (LoadModResource.SpawnedModels.TryGetValue(name, out var go) && go != null)
            {
                tunerPos = go.transform.localPosition;
                tunerRot = go.transform.localEulerAngles;
                tunerScale = go.transform.localScale;
            }
        }

        private void ApplyTuner()
        {
            string name = tunerNames[tunerIndex];
            if (LoadModResource.SpawnedModels.TryGetValue(name, out var go) && go != null)
            {
                go.transform.localPosition = tunerPos;
                go.transform.localEulerAngles = tunerRot;
                go.transform.localScale = tunerScale;
            }
        }

        private float GetTunerValue()
        {
            switch (tunerField)
            {
                case 0: return tunerPos.x;
                case 1: return tunerPos.y;
                case 2: return tunerPos.z;
                case 3: return tunerRot.x;
                case 4: return tunerRot.y;
                case 5: return tunerRot.z;
                case 6: return tunerScale.x;
                case 7: return tunerScale.y;
                case 8: return tunerScale.z;
            }
            return 0f;
        }

        private void AddTunerValue(float delta)
        {
            switch (tunerField)
            {
                case 0: tunerPos.x += delta; break;
                case 1: tunerPos.y += delta; break;
                case 2: tunerPos.z += delta; break;
                case 3: tunerRot.x = NormalizeAngle(tunerRot.x + delta); break;
                case 4: tunerRot.y = NormalizeAngle(tunerRot.y + delta); break;
                case 5: tunerRot.z = NormalizeAngle(tunerRot.z + delta); break;
                case 6: tunerScale.x = Math.Max(0.001f, tunerScale.x + delta); break;
                case 7: tunerScale.y = Math.Max(0.001f, tunerScale.y + delta); break;
                case 8: tunerScale.z = Math.Max(0.001f, tunerScale.z + delta); break;
            }
            ApplyTuner();
        }

        private static float NormalizeAngle(float a)
        {
            a %= 360f;
            if (a > 180f) a -= 360f;
            if (a < -180f) a += 360f;
            return a;
        }

        // Simple free camera (detached)
        private bool freeCam = false;
        private Vector3 freeCamPos;
        private Vector3 freeCamRot;
        private Transform freeCamOrigParent;
        private Vector3 freeCamOrigLocalPos;
        private Quaternion freeCamOrigLocalRot;
        private bool freeCamOrigSaved = false;
        private readonly System.Collections.Generic.List<Behaviour> disabledForFreeCam = new System.Collections.Generic.List<Behaviour>();
        private readonly System.Collections.Generic.List<CharacterController> disabledCharControllers = new System.Collections.Generic.List<CharacterController>();
        private readonly System.Collections.Generic.List<Canvas> disabledCanvasesForFreeCam = new System.Collections.Generic.List<Canvas>();

        // Third person
        private bool thirdPerson = false;
        private GameObject thirdPersonCapsule;
        private Vector3 camOrigLocalPos;
        private Quaternion camOrigLocalRot;
        private bool camOrigSaved = false;
        private float thirdPersonDistance = 2.5f;

        private void HandleTunerKeys()
        {
            if (Input.GetKeyDown(KeyCode.Insert))
            {
                showTuner = !showTuner;
                if (showTuner) LoadTunerFromCurrent();
            }
            if (Input.GetKeyDown(KeyCode.Home))
            {
                freeCam = !freeCam;
                var cam = Camera.main;
                if (cam != null)
                {
                    freeCamPos = cam.transform.position;
                    freeCamRot = cam.transform.eulerAngles;
                }
                SetFreeCamState(freeCam);
            }
            if (!showTuner) return;

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                tunerIndex = (tunerIndex + 1) % tunerNames.Length;
                LoadTunerFromCurrent();
            }
            // [ = up/prev field, ] = down/next field
            if (Input.GetKeyDown(KeyCode.LeftBracket))
                tunerField = (tunerField - 1 + tunerFields.Length) % tunerFields.Length;
            if (Input.GetKeyDown(KeyCode.RightBracket))
                tunerField = (tunerField + 1) % tunerFields.Length;

            float step = 0f;
            if (tunerField >= 0 && tunerField <= 2) step = 5f;          // position
            else if (tunerField >= 3 && tunerField <= 5) step = 5f;      // rotation
            else step = 25f;                                              // scale

            // hold LeftShift for bigger step
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) step *= 5f;

            bool plus = Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus);
            bool minus = Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus);
            if (plus) AddTunerValue(step);
            if (minus) AddTunerValue(-step);

            if (Input.GetKeyDown(KeyCode.P)) // log
            {
                MelonLogger.Msg($"[Tuner] {tunerNames[tunerIndex]} pos={tunerPos} rot={tunerRot} scale={tunerScale}");
            }
            if (Input.GetKeyDown(KeyCode.R)) // reset
            {
                string name = tunerNames[tunerIndex];
                if (LoadModResource.DefaultPos.TryGetValue(name, out var p)) tunerPos = p;
                if (LoadModResource.DefaultRot.TryGetValue(name, out var r)) tunerRot = r;
                if (LoadModResource.DefaultScale.TryGetValue(name, out var s)) tunerScale = s;
                ApplyTuner();
                MelonLogger.Msg($"[Tuner] Reset {name}");
            }

            // Sword anim speed tuning (N/M)
            if (Input.GetKeyDown(KeyCode.N)) { swordAnimSpeed = Mathf.Max(0.1f, swordAnimSpeed - 0.5f); MelonLogger.Msg("[Tuner] swordAnimSpeed=" + swordAnimSpeed); }
            if (Input.GetKeyDown(KeyCode.M)) { swordAnimSpeed += 0.5f; MelonLogger.Msg("[Tuner] swordAnimSpeed=" + swordAnimSpeed); }
        }

        public override void OnGUI()
        {
            if (!showTuner) return;
            GUI.Box(new Rect(20, 20, 430, 260), "TestMod Tuner");
            GUI.Label(new Rect(30, 45, 400, 20), "Ins: hide | Tab: item | [: up | ]: down | +/-: change | P: log | R: reset");
            GUI.Label(new Rect(30, 65, 400, 20), "Shift=bigger step. Pos 5, Rot 5deg, Scale 25. Home=FreeCam");
            GUI.Label(new Rect(30, 90, 400, 22), "Item: " + tunerNames[tunerIndex]);

            string[] labels = new string[]
            {
                $"PosX: {tunerPos.x:F3}",
                $"PosY: {tunerPos.y:F3}",
                $"PosZ: {tunerPos.z:F3}",
                $"RotX: {tunerRot.x:F1}",
                $"RotY: {tunerRot.y:F1}",
                $"RotZ: {tunerRot.z:F1}",
                $"ScaleX: {tunerScale.x:F3}",
                $"ScaleY: {tunerScale.y:F3}",
                $"ScaleZ: {tunerScale.z:F3}",
            };
            for (int i = 0; i < labels.Length; i++)
            {
                string prefix = (i == tunerField) ? ">> " : "   ";
                GUI.Label(new Rect(30, 115 + i * 14, 400, 20), prefix + labels[i]);
            }
            GUI.Label(new Rect(30, 245, 400, 20), $"Current: {tunerFields[tunerField]} = {GetTunerValue():F3}");
            GUI.Label(new Rect(30, 260, 400, 20), $"SwordAnimSpeed: {swordAnimSpeed:F2} (N/M)  target={swordAnimTargetPos}");
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            LoggerInstance.Msg($"Scene {sceneName} with build index {buildIndex} has been loaded!");
            if (buildIndex == 2)
            {
                try
                {
                    if (inventoryCollector == null)
                    {
                        inventoryCollector = UnityEngine.Object.FindObjectOfType<InventoryCollector>();
                    }
                }
                catch (System.Exception ex) { LoggerInstance.Error("inventoryCollector init failed: " + ex); }

                try { InitNewBow(); }
                catch (System.Exception ex) { LoggerInstance.Error("InitNewBow failed: " + ex); }

                try
                {
                    InvDatabase lootDataBase = GameObject.Find("LootDatabase").GetComponent<InvDatabase>();
                    InvDatabase toolDataBase = GameObject.Find("ToolsDatabase").GetComponent<InvDatabase>();

                    try { Register(CopyItem("MirrorOfElves", lootDataBase, 4).SetPrice(250)); }
                    catch (System.Exception ex) { LoggerInstance.Error("Register MirrorOfElves failed: " + ex); }
                    try { Register(CopyItem("RainbowOre", lootDataBase, 8).SetPrice(140)); }
                    catch (System.Exception ex) { LoggerInstance.Error("Register RainbowOre failed: " + ex); }

                    try { InitRainbowRod(); }
                    catch (System.Exception ex) { LoggerInstance.Error("InitRainbowRod failed: " + ex); }

                    try { Register(CopyItem("Amogus", lootDataBase, 4)); }
                    catch (System.Exception ex) { LoggerInstance.Error("Register Amogus failed: " + ex); }
                    try { InitPotions(); }
                    catch (System.Exception ex) { LoggerInstance.Error("InitPotions failed: " + ex); }

                    try { InitSusSword(); }
                    catch (System.Exception ex) { LoggerInstance.Error("InitSusSword failed: " + ex); }
                }
                catch (System.Exception ex) { LoggerInstance.Error("Item registration block failed: " + ex); }

                try { LoadRecipes(); }
                catch (System.Exception ex) { LoggerInstance.Error("LoadRecipes failed: " + ex); }
            }
            else if (buildIndex == 1)
            {
                inventoryCollector = null;
                GameObject original = GameObject.Find("Link");
                if (original != null)
                {
                    GameObject clone = UnityEngine.Object.Instantiate<GameObject>(original);
                    if (clone != null)
                    {
                        UITransform utr = clone.GetComponent<UITransform>();
                        if (utr != null)
                        {
                            utr.transform.SetParent(original.transform.parent, false);
                            utr.transform.localPosition = new Vector3(original.transform.localPosition.x, original.transform.localPosition.y + 360, original.transform.localPosition.z);
                            if (utr.customTrans.Length > 0)
                            {
                                utr.customTrans[0].position = utr.transform.localPosition * 2;
                            }
                            UILabel label = utr.GetComponentInChildren<UILabel>();
                            if (label != null)
                            {
                                label.transform.SetParent(utr.transform, false);
                                GameObject.Destroy(label.GetComponent<TextDisplay>());
                                label.text = "[00FF00]TestMod by gifi47 Loaded![-]";
                            }
                            GameObject boxColliderGo = utr.GetComponentInChildren<BoxCollider>(true)?.gameObject;
                            if (boxColliderGo != null)
                            {
                                GameObject.Destroy(boxColliderGo);
                            }
                        }
                    }
                }
                else
                {
                    LoggerInstance.Msg("Link not Found!");
                }
            }
        }

        public override void OnInitializeMelon()
        {
            logCallback = (Application.LogCallback)OnLogMessageReceived;
            Application.add_logMessageReceived(logCallback);
            var harmony = new HarmonyLib.Harmony("com.testmod.translationpatch");
            harmony.PatchAll();
            Debug.Log("MyMod: Harmony patches applied!");
            LoggerInstance.Msg("[TestMod] Build marker: 2026-12-27 v11 (sword-anim+tunerspeed+bow-cooldown+layerfix)");
            LoggerInstance.Msg(Path.Combine(Application.persistentDataPath, "recipe"));
        }

        private void SetFreeCamState(bool enabled)
        {
            try
            {
                var cam = Camera.main;
                if (enabled)
                {
                    disabledForFreeCam.Clear();
                    disabledCharControllers.Clear();
                    disabledCanvasesForFreeCam.Clear();

                    if (cam != null)
                    {
                        freeCamOrigParent = cam.transform.parent;
                        freeCamOrigLocalPos = cam.transform.localPosition;
                        freeCamOrigLocalRot = cam.transform.localRotation;
                        freeCamOrigSaved = true;
                        freeCamPos = cam.transform.position;
                        freeCamRot = cam.transform.eulerAngles;
                        cam.transform.SetParent(null, true);
                    }

                    foreach (var cc in UnityEngine.Object.FindObjectsOfType<CharacterController>())
                    {
                        if (cc != null && cc.enabled) { cc.enabled = false; disabledCharControllers.Add(cc); }
                    }
                    foreach (var mb in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
                    {
                        if (mb == null || !mb.enabled) continue;
                        var n = mb.GetType().Name.ToLowerInvariant();
                        if ((n.Contains("look") || n.Contains("mouse") || n.Contains("camera") || n.Contains("player") || n.Contains("controller") || n.Contains("input")) &&
                            !n.Contains("event"))
                        {
                            mb.enabled = false;
                            disabledForFreeCam.Add(mb);
                        }
                    }

                    foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                    {
                        if (c == null || !c.enabled) continue;
                        if (c.gameObject != null && c.gameObject.name == "DebugCanvas") continue;
                        c.enabled = false;
                        disabledCanvasesForFreeCam.Add(c);
                    }

                    try { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } catch { }

                    // show capsule body in freecam too
                    if (thirdPersonCapsule == null)
                    {
                        thirdPersonCapsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                        thirdPersonCapsule.name = "TestMod_PlayerCapsule";
                        var col = thirdPersonCapsule.GetComponent<Collider>();
                        if (col != null) UnityEngine.Object.Destroy(col);
                        var r = thirdPersonCapsule.GetComponent<MeshRenderer>();
                        if (r != null)
                        {
                            var mat = LoadModResource.CreatePlainMaterial(Color.white);
                            if (mat != null) r.sharedMaterial = mat;
                        }
                    }
                    thirdPersonCapsule.SetActive(true);

                    MelonLogger.Msg("[Tuner] FreeCam ON (detached). Home to disable.");
                }
                else
                {
                    foreach (var mb in disabledForFreeCam) { try { if (mb != null) mb.enabled = true; } catch { } }
                    foreach (var cc in disabledCharControllers) { try { if (cc != null) cc.enabled = true; } catch { } }
                    foreach (var c in disabledCanvasesForFreeCam) { try { if (c != null) c.enabled = true; } catch { } }
                    disabledForFreeCam.Clear();
                    disabledCharControllers.Clear();
                    disabledCanvasesForFreeCam.Clear();

                    if (cam != null && freeCamOrigSaved && freeCamOrigParent != null)
                    {
                        cam.transform.SetParent(freeCamOrigParent, false);
                        cam.transform.localPosition = freeCamOrigLocalPos;
                        cam.transform.localRotation = freeCamOrigLocalRot;
                    }
                    try { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } catch { }
                    if (thirdPersonCapsule != null && !thirdPerson) thirdPersonCapsule.SetActive(false);
                    MelonLogger.Msg("[Tuner] FreeCam OFF.");
                }
            }
            catch (System.Exception ex)
            {
                MelonLogger.Warning("[Tuner] SetFreeCamState error: " + ex.Message);
            }
        }

        private void HandleFreeCamKeys()
        {
            if (!freeCam) return;
            var cam = Camera.main;
            if (cam == null) return;
            try { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } catch { }

            float speed = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) ? 20f : 6f;
            Vector3 move = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) move += cam.transform.forward;
            if (Input.GetKey(KeyCode.S)) move -= cam.transform.forward;
            if (Input.GetKey(KeyCode.A)) move -= cam.transform.right;
            if (Input.GetKey(KeyCode.D)) move += cam.transform.right;
            if (Input.GetKey(KeyCode.Space)) move += Vector3.up;
            if (Input.GetKey(KeyCode.LeftControl)) move -= Vector3.up;
            if (move.sqrMagnitude > 0.0001f)
                freeCamPos += move.normalized * speed * Time.deltaTime;

            float mx = 0f, my = 0f;
            try { mx = Input.GetAxis("Mouse X"); my = Input.GetAxis("Mouse Y"); } catch { }
            freeCamRot.y += mx * 2.5f;
            freeCamRot.x -= my * 2.5f;
            if (freeCamRot.x > 89f) freeCamRot.x = 89f;
            if (freeCamRot.x < -89f) freeCamRot.x = -89f;
        }

        private bool dumpedBowRenderers = false;

        private void EnforceCustomModelHide()
        {
            try
            {
                foreach (var kv in LoadModResource.HideRoots)
                {
                    string name = kv.Key;
                    var root = kv.Value;
                    if (root == null) continue;
                    if (!root.activeInHierarchy) continue;

                    // hide all renderers under root
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        r.enabled = false;
                    }

                    var cam = Camera.main;
                    if (name == "CustomBow" && (Input.GetKeyDown(KeyCode.Delete) || !dumpedBowRenderers))
                    {
                        dumpedBowRenderers = true;
                        var searchRoot = cam != null ? (cam.transform.root != null ? cam.transform.root.gameObject : cam.gameObject) : null;
                        if (searchRoot != null)
                        {
                            int i = 0;
                            foreach (var r in searchRoot.GetComponentsInChildren<Renderer>(true))
                            {
                                if (r == null) continue;
                                var go = r.gameObject;
                                string nm = go != null ? go.name : "?";
                                string p = (go != null && go.transform.parent != null) ? go.transform.parent.name : "?";
                                MelonLogger.Msg("[TestMod][Dump] renderer " + i + " name=" + nm + " parent=" + p + " enabled=" + r.enabled + " type=" + r.GetType().Name);
                                i++; if (i > 120) break;
                            }
                        }
                        // also dump from whole scene (inactive included) for bow-like names
                        try
                        {
                            foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>())
                            {
                                if (r == null) continue;
                                var go = r.gameObject;
                                if (go == null) continue;
                                string nm = go.name.ToLowerInvariant();
                                if (!(nm.Contains("bow") || nm.Contains("elven") || nm.Contains("arrow") || nm.Contains("custom"))) continue;
                                string p = go.transform.parent != null ? go.transform.parent.name : "?";
                                MelonLogger.Msg("[TestMod][DumpBow] name=" + go.name + " parent=" + p + " enabled=" + r.enabled + " active=" + go.activeInHierarchy + " type=" + r.GetType().Name);
                            }
                        } catch { }
                    }

                    // Global fallback: hide vanilla bow/sword renderers in camera/player hierarchy.
                    if (cam != null)
                    {
                        var searchRoot = cam.transform.root != null ? cam.transform.root.gameObject : cam.gameObject;
                        foreach (var r in searchRoot.GetComponentsInChildren<Renderer>(true))
                        {
                            if (r == null) continue;
                            var go = r.gameObject;
                            if (go == null) continue;
                            if (LoadModResource.SpawnedModels.TryGetValue(name, out var sm) && sm != null && (go == sm || go.transform.IsChildOf(sm.transform))) continue;
                            if (thirdPersonCapsule != null && (go == thirdPersonCapsule || go.transform.IsChildOf(thirdPersonCapsule.transform))) continue;

                            string n = go.name.ToLowerInvariant();
                            string pn = "";
                            try { pn = go.transform.parent != null ? go.transform.parent.name.ToLowerInvariant() : ""; } catch { }
                            bool match = false;
                            if (name == "CustomBow")
                            {
                                if (n.Contains("elven") || n.Contains("longbow") || (n.Contains("bow") && !n.Contains("cross"))) match = true;
                                if (!match && (pn.Contains("bow") || pn.Contains("assassin") || pn.Contains("elven"))) match = true;
                                // also hide generic renderers directly under camera weapon view when bow active
                                if (!match && cam.transform != null && go.transform.IsChildOf(cam.transform))
                                {
                                    if ((r is MeshRenderer || r is SkinnedMeshRenderer) && !n.Contains("arm") && !n.Contains("hand") && !n.Contains("player")) match = true;
                                }
                            }
                            if (name == "SusSword" && (n.Contains("sword") || n.Contains("blade") || n.Contains("knife"))) match = true;
                            if (!match && name == "SusSword" && (pn.Contains("sword") || pn.Contains("blade") || pn.Contains("knife"))) match = true;
                            if (match) r.enabled = false;
                        }
                    }

                    // re-enable our custom model
                    if (LoadModResource.SpawnedModels.TryGetValue(name, out var sm2) && sm2 != null)
                    {
                        foreach (var r in sm2.GetComponentsInChildren<Renderer>(true))
                            if (r != null) r.enabled = true;
                        var mr = sm2.GetComponent<Renderer>();
                        if (mr != null) mr.enabled = true;
                    }
                }
            }
            catch { }
        }

        public override void OnLateUpdate()
        {
            EnforceCustomModelHide();

            if (freeCam)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    try { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } catch { }
                    cam.transform.position = freeCamPos;
                    cam.transform.rotation = Quaternion.Euler(freeCamRot);
                }
                if (thirdPersonCapsule != null)
                {
                    var body = freeCamOrigParent != null ? freeCamOrigParent.root : null;
                    if (body != null)
                    {
                        thirdPersonCapsule.transform.position = body.position + Vector3.up * 1.0f;
                        thirdPersonCapsule.transform.rotation = Quaternion.Euler(0f, body.eulerAngles.y, 0f);
                    }
                }
                return;
            }

            if (thirdPerson)
            {
                try { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } catch { }
                if (Input.GetKeyDown(KeyCode.PageUp)) thirdPersonDistance = Mathf.Max(0.5f, thirdPersonDistance - 0.5f);
                if (Input.GetKeyDown(KeyCode.PageDown)) thirdPersonDistance = Mathf.Min(10f, thirdPersonDistance + 0.5f);
                try
                {
                    float scroll = Input.GetAxis("Mouse ScrollWheel");
                    if (scroll != 0f) thirdPersonDistance = Mathf.Clamp(thirdPersonDistance - scroll * 2f, 0.5f, 10f);
                }
                catch { }

                var cam = Camera.main;
                if (cam != null)
                {
                    var root = cam.transform.root;
                    if (root != null)
                    {
                        Vector3 pivot = root.position + Vector3.up * 1.0f;
                        cam.transform.position = pivot - cam.transform.forward * thirdPersonDistance;
                    }
                }
                if (thirdPersonCapsule != null)
                {
                    var root = Camera.main != null ? Camera.main.transform.root : null;
                    if (root != null)
                    {
                        thirdPersonCapsule.transform.position = root.position + Vector3.up * 1.0f;
                        thirdPersonCapsule.transform.rotation = Quaternion.Euler(0f, root.eulerAngles.y, 0f);
                    }
                }
            }
        }

        private void ToggleThirdPerson()
        {
            thirdPerson = !thirdPerson;
            var cam = Camera.main;
            if (cam == null) return;
            if (thirdPerson)
            {
                if (!camOrigSaved)
                {
                    camOrigLocalPos = cam.transform.localPosition;
                    camOrigLocalRot = cam.transform.localRotation;
                    camOrigSaved = true;
                }

                if (thirdPersonCapsule == null)
                {
                    thirdPersonCapsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    thirdPersonCapsule.name = "TestMod_PlayerCapsule";
                    var col = thirdPersonCapsule.GetComponent<Collider>();
                    if (col != null) UnityEngine.Object.Destroy(col);
                    var r = thirdPersonCapsule.GetComponent<MeshRenderer>();
                    if (r != null)
                    {
                        var mat = LoadModResource.CreatePlainMaterial(Color.white);
                        if (mat != null) r.sharedMaterial = mat;
                    }
                }
                var root = cam.transform.root;
                thirdPersonCapsule.transform.SetParent(root, false);
                thirdPersonCapsule.transform.localPosition = new Vector3(0f, 1f, 0f);
                thirdPersonCapsule.transform.localRotation = Quaternion.identity;
                thirdPersonCapsule.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
                thirdPersonCapsule.SetActive(true);
                MelonLogger.Msg("[TestMod] Third person ON (PageUp/PageDown zoom)");
            }
            else
            {
                if (camOrigSaved)
                {
                    cam.transform.localPosition = camOrigLocalPos;
                    cam.transform.localRotation = camOrigLocalRot;
                }
                if (thirdPersonCapsule != null) thirdPersonCapsule.SetActive(false);
                MelonLogger.Msg("[TestMod] Third person OFF");
            }
        }

        private void UpdateSwordAnim()
        {
            if (!LoadModResource.SpawnedModels.TryGetValue("SusSword", out var sm) || sm == null) return;
            if (!sm.activeInHierarchy) { swordAnimPlaying = false; swordAnimT = 0f; swordAnimForward = true; return; }

            if (Input.GetMouseButtonDown(0) && !swordAnimPlaying)
            {
                swordAnimPlaying = true;
                swordAnimForward = true;
                swordAnimT = 0f;
                swordAnimBasePos = sm.transform.localPosition;
            }

            if (!swordAnimPlaying) return;

            float dt = Time.deltaTime * swordAnimSpeed;
            if (swordAnimForward)
            {
                swordAnimT += dt;
                if (swordAnimT >= 1f) { swordAnimT = 1f; swordAnimForward = false; }
            }
            else
            {
                swordAnimT -= dt;
                if (swordAnimT <= 0f)
                {
                    swordAnimT = 0f;
                    swordAnimPlaying = false;
                    sm.transform.localPosition = swordAnimBasePos;
                    return;
                }
            }
            sm.transform.localPosition = Vector3.Lerp(swordAnimBasePos, swordAnimTargetPos, swordAnimT);
        }

        public override void OnUpdate()
        {
            HandleTunerKeys();
            HandleFreeCamKeys();
            UpdateSwordAnim();
            if (Input.GetKeyDown(KeyCode.F4))
            {
                ToggleThirdPerson();
            }
            if (Input.GetKeyDown(KeyCode.F5))
            {
                LoggerInstance.Msg("F5 was pressed!");
            }
            if (Input.GetKeyDown(KeyCode.F6))
            {
                inventoryCollector.Collect(InvDatabase.CreateItem("RainbowOre", 0, 1));
                inventoryCollector.Collect(InvDatabase.CreateItem("Amogus", 0, 1));
                inventoryCollector.Collect(InvDatabase.CreateItem("MirrorOfElves", 0, 1));
                inventoryCollector.Collect(InvDatabase.CreateItem("ExperiencePotion", 0, 1));
            }
            if (Input.GetKeyDown(KeyCode.F7))
            {
                inventoryCollector.Collect(InvDatabase.CreateItem("CustomBow", 0, 250));
            }
            if (Input.GetKeyDown(KeyCode.F8))
            {
                inventoryCollector.Collect(InvDatabase.CreateItem("RainbowRod", 0, 70));
            }
            if (Input.GetKeyDown(KeyCode.F9))
            {
                inventoryCollector.Collect("Stick", 0, 100);
            }
            if (Input.GetKeyDown(KeyCode.F10))
            {
                if (lootPrefab == null)
                {
                    lootPrefab = Resources.Load<GameObject>("loot/Diamond");
                    LoggerInstance.Msg($"loaded: {lootPrefab}");
                }
                int num = UnityEngine.Random.Range(1, 100);
                GameObject gameObject = UnityEngine.Object.Instantiate<GameObject>(
                    lootPrefab,
                    Camera.main.transform.position + UnityEngine.Random.insideUnitSphere * 0.3f + new Vector3(0, 4, 0),
                    Quaternion.identity);
                Loot loot = gameObject.GetComponent<Loot>();
                if (loot != null)
                {
                    gameObject.SendMessage("SetCount", num);
                    loot.SetPickup(true);
                }
            }
            if (Input.GetKeyDown(KeyCode.F11))
            {
                //Cursor.lockState = CursorLockMode.None;
                //Cursor.visible = true;
            }
            if (Input.GetKeyDown(KeyCode.F12))
            {
                inventoryCollector.Collect("Bow", 0, 100);
                inventoryCollector.Collect("Arrow", 0, 100);
            }
        }

        private void InitPotions()
        {
            InvDatabase toolDataBase = GameObject.Find("LootDatabase").GetComponent<InvDatabase>();

            toolDataBase.items[15].options = (InvBaseItem.Option.Collectable | InvBaseItem.Option.Consumable);
            toolDataBase.items[15].slot = InvBaseItem.Slot.Weapon;

            GameObject eatToolAttachment = toolDataBase.items[29].attachment;

            GameObject spiderVenomTool = UnityEngine.Object.Instantiate<GameObject>(eatToolAttachment, eatToolAttachment.transform.parent);
            spiderVenomTool.transform.localPosition = eatToolAttachment.transform.localPosition;
            spiderVenomTool.transform.localRotation = eatToolAttachment.transform.localRotation;
            spiderVenomTool.transform.localScale = eatToolAttachment.transform.localScale;
            spiderVenomTool.gameObject.name = "SpiderVenomPotion";

            GameObject hand = spiderVenomTool.GetComponent<EatTool>().handTool;
            GameObject spiderVenomHand = UnityEngine.Object.Instantiate<GameObject>(hand, hand.transform.parent);
            spiderVenomHand.transform.localPosition = hand.transform.localPosition;
            spiderVenomHand.transform.localRotation = hand.transform.localRotation;
            spiderVenomHand.transform.localScale = hand.transform.localScale;
            spiderVenomHand.gameObject.name = "SpiderVenomPotion";
            GameObject.Destroy(spiderVenomHand.GetComponent<AutoLoadResource>());

            spiderVenomTool.GetComponent<EatTool>().handTool = spiderVenomHand;

            GameObject originalPotion = Resources.Load<GameObject>("toolsprefab/HealthPotion");
            GameObject potion = UnityEngine.Object.Instantiate<GameObject>(originalPotion, originalPotion.transform.localPosition, originalPotion.transform.localRotation);
            foreach (var mr in potion.GetComponentsInChildren<MeshRenderer>())
            {
                var mat = new Material(mr.sharedMaterial);
                var tex = LoadModResource.LoadResource<Texture2D>("BottleSpiderVenom");
                if (tex != null) mat.mainTexture = tex;
                else MelonLogger.Warning("[TestMod] BottleSpiderVenom texture missing, keeping original");
                mr.sharedMaterial = mat;
            }
            LoadModResource.AssignChild(spiderVenomHand, potion);

            toolDataBase.items[15].attachment = spiderVenomTool;
            toolDataBase.items[15].effects.Add(
                new InvEffect()
                {
                    id = InvEffect.Identifier.PoisonDamage,
                    modifier = InvEffect.Modifier.Added,
                    amount = 50,
                    duration = 10
                }
            );
            //Register(toolDataBase.items[15]);

            GameObject potion2 = UnityEngine.Object.Instantiate<GameObject>(originalPotion, originalPotion.transform.localPosition, originalPotion.transform.localRotation);
            foreach (var mr in potion2.GetComponentsInChildren<MeshRenderer>())
            {
                var mat = new Material(mr.sharedMaterial);
                var tex = LoadModResource.LoadResource<Texture2D>("BottleExperiencePotion");
                if (tex != null) mat.mainTexture = tex;
                else MelonLogger.Warning("[TestMod] BottleExperiencePotion texture missing, keeping original");
                mr.sharedMaterial = mat;
            }

            InvBaseItem experiencePotion = CopyItem("ExperiencePotion", toolDataBase, 29);

            GameObject experiencePotionTool = UnityEngine.Object.Instantiate<GameObject>(eatToolAttachment, eatToolAttachment.transform.parent);
            experiencePotionTool.transform.localPosition = eatToolAttachment.transform.localPosition;
            experiencePotionTool.transform.localRotation = eatToolAttachment.transform.localRotation;
            experiencePotionTool.transform.localScale = eatToolAttachment.transform.localScale;
            experiencePotionTool.gameObject.name = "ExperiencePotion";

            GameObject experiencePotionHand = UnityEngine.Object.Instantiate<GameObject>(hand, hand.transform.parent);
            experiencePotionHand.transform.localPosition = hand.transform.localPosition;
            experiencePotionHand.transform.localRotation = hand.transform.localRotation;
            experiencePotionHand.transform.localScale = hand.transform.localScale;
            experiencePotionHand.gameObject.name = "ExperiencePotion";
            GameObject.Destroy(experiencePotionHand.GetComponent<AutoLoadResource>());
            LoadModResource.AssignChild(experiencePotionHand, potion2);

            experiencePotionTool.GetComponent<EatTool>().handTool = experiencePotionHand;

            experiencePotion.attachment = experiencePotionTool;

            experiencePotion.effects = new List<InvEffect>();
            experiencePotion.effects.Add(
                new InvEffect()
                {
                    id = (InvEffect.Identifier)((byte)126),
                    modifier = InvEffect.Modifier.Added,
                    amount = 50,
                    duration = 0
                }
            );

            Register(experiencePotion);
        }

        private void InitSusSword()
        {
            InvDatabase toolDataBase = GameObject.Find("ToolsDatabase").GetComponent<InvDatabase>();

            InvBaseItem susSword = CopyItem("SusSword", toolDataBase, 2);

            try
            {
                var orig = susSword.attachment;
                if (orig != null)
                {
                    var tool = UnityEngine.Object.Instantiate<GameObject>(orig, orig.transform.parent);
                    tool.transform.localPosition = orig.transform.localPosition;
                    tool.transform.localRotation = orig.transform.localRotation;
                    tool.transform.localScale = orig.transform.localScale;
                    tool.name = "SusSword";
                    var sa = tool.GetComponent<SwordAttack>();
                    if (sa != null)
                    {
                        var hand = sa.handTool;
                        if (hand == null)
                        {
                            // fallback: try to find a child named like sword/hand
                            var t = tool.transform.Find("Sword");
                            if (t != null) hand = t.gameObject;
                        }
                        if (hand != null)
                        {
                            LoadModResource.ReplaceVisual(hand, "SusSword", tool);
                            LoadModResource.HideRoots["SusSword"] = tool;
                            LoadModResource.HideRenderers(tool);
                            if (LoadModResource.SpawnedModels.TryGetValue("SusSword", out var sm) && sm != null)
                            {
                                foreach (var r in sm.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = true;
                                var mr = sm.GetComponent<Renderer>(); if (mr != null) mr.enabled = true;
                            }
                            LoggerInstance.Msg("SusSword ReplaceVisual called");
                        }
                        else
                        {
                            LoggerInstance.Warning("SusSword: handTool not found");
                        }
                    }
                    else
                    {
                        LoggerInstance.Warning("SusSword: SwordAttack not found");
                    }
                    susSword.attachment = tool;
                }
            }
            catch (System.Exception ex)
            {
                LoggerInstance.Warning("SusSword visual attach failed: " + ex.Message);
            }

            susSword.effects = new List<InvEffect>();
            susSword.effects.Add(new InvEffect() { id = InvEffect.Identifier.NormalDamage, modifier = InvEffect.Modifier.Percent, amount = 0.075f, duration = 0 });
            susSword.effects.Add(new InvEffect() { id = InvEffect.Identifier.EarthMagic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 0 });
            susSword.effects.Add(new InvEffect() { id = InvEffect.Identifier.FireMagic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 5 });
            susSword.effects.Add(new InvEffect() { id = InvEffect.Identifier.LightningMagic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 5 });
            susSword.effects.Add(new InvEffect() { id = InvEffect.Identifier.IceMagic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 0 });
            susSword.effects.Add(new InvEffect() { id = InvEffect.Identifier.Magic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 0 });
            susSword.effects.Add(new InvEffect() { id = InvEffect.Identifier.DarkMagic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 0 });
            susSword.effects.Add(new InvEffect() { id = InvEffect.Identifier.HealingMagic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 0 });
            susSword.effects.Add(new InvEffect() { id = InvEffect.Identifier.HealingMagic, modifier = InvEffect.Modifier.Added, amount = 20, duration = 20 });

            susSword.price = 1500;

            Register(susSword);
        }

        private void InitRainbowRod()
        {
            InvDatabase toolDataBase = GameObject.Find("ToolsDatabase").GetComponent<InvDatabase>();

            InvBaseItem rod = CopyItem("RainbowRod", toolDataBase, 1);

            GameObject origStaffTool = rod.attachment;
            GameObject rainbowStaffTool = UnityEngine.Object.Instantiate<GameObject>(origStaffTool, origStaffTool.transform.parent);
            rainbowStaffTool.transform.localPosition = origStaffTool.transform.localPosition;
            rainbowStaffTool.transform.localRotation = origStaffTool.transform.localRotation;
            rainbowStaffTool.transform.localScale = origStaffTool.transform.localScale;
            rainbowStaffTool.gameObject.name = "RainbowRod";
            MagicAttack magicAttackComponent = rainbowStaffTool.GetComponent<MagicAttack>();
            magicAttackComponent.needMana = 60;
            magicAttackComponent.coolDown = 1.1f;
            GameObject particles = LoadModResource.LoadResource<GameObject>("RainbowParticles");
            if (particles != null)
            {
                particles.AddComponent<DestroyThisTimed>().destroyTime = 2f;
                magicAttackComponent.magicEffect = particles;
            }
            else
            {
                LoggerInstance.Warning("RainbowParticles not loaded, using default magic effect");
            }

            if (magicAttackComponent.staffObj != null)
            {
                GameObject newStaffObj = UnityEngine.Object.Instantiate<GameObject>(magicAttackComponent.staffObj, magicAttackComponent.staffObj.transform.parent);
                newStaffObj.transform.localPosition = magicAttackComponent.staffObj.transform.localPosition;
                newStaffObj.transform.localRotation = magicAttackComponent.staffObj.transform.localRotation;
                newStaffObj.transform.localScale = magicAttackComponent.staffObj.transform.localScale;
                newStaffObj.gameObject.name = "RainbowRod";
                var rodModel = LoadModResource.LoadResource<GameObject>("RainbowRod");
                if (rodModel != null)
                {
                    var auto = newStaffObj.GetComponent<AutoLoadResource>();
                    if (auto != null) GameObject.Destroy(auto);
                    LoadModResource.Attach(newStaffObj, "RainbowRod");
                }

                var handTools = newStaffObj.GetComponent<HandTools>();
                if (handTools != null)
                {
                    handTools.PositionOffset += new Vector3(0, 0.1f, 0);
                }

                magicAttackComponent.staffObj = newStaffObj;
            }

            rod.attachment = rainbowStaffTool;

            rod.extraOptions = InvBaseItem.ExtraOption.RequestDrop;
            rod.effects = new List<InvEffect>();
            rod.effects.Add(
                new InvEffect()
                {
                    id = InvEffect.Identifier.EarthMagic,
                    modifier = InvEffect.Modifier.Added,
                    amount = 5,
                    duration = 0
                }
            );
            rod.effects.Add(
                new InvEffect()
                {
                    id = InvEffect.Identifier.FireMagic,
                    modifier = InvEffect.Modifier.Added,
                    amount = 5,
                    duration = 0
                }
            );
            rod.effects.Add(
                new InvEffect()
                {
                    id = InvEffect.Identifier.FireMagic,
                    modifier = InvEffect.Modifier.Added,
                    amount = 5,
                    duration = 5
                }
            );
            rod.effects.Add(
                new InvEffect()
                {
                    id = InvEffect.Identifier.LightningMagic,
                    modifier = InvEffect.Modifier.Added,
                    amount = 5,
                    duration = 5
                }
            );
            rod.effects.Add(
                new InvEffect()
                {
                    id = InvEffect.Identifier.IceMagic,
                    modifier = InvEffect.Modifier.Added,
                    amount = 5,
                    duration = 0
                }
            );
            rod.effects.Add(
                new InvEffect()
                {
                    id = InvEffect.Identifier.Magic,
                    modifier = InvEffect.Modifier.Added,
                    amount = 5,
                    duration = 0
                }
            );
            rod.effects.Add(
                new InvEffect()
                {
                    id = InvEffect.Identifier.DarkMagic,
                    modifier = InvEffect.Modifier.Added,
                    amount = 5,
                    duration = 0
                }
            );
            rod.effects.Add(
                new InvEffect()
                {
                    id = InvEffect.Identifier.HealingMagic,
                    modifier = InvEffect.Modifier.Added,
                    amount = 5,
                    duration = 0
                }
            );
            rod.effects.Add(
                new InvEffect()
                {
                    id = InvEffect.Identifier.HealingMagic,
                    modifier = InvEffect.Modifier.Added,
                    amount = 20,
                    duration = 20
                }
            );
            rod.price = 680;
            rod.durability = 70;
            Register(rod);
        }

        private void InitNewBow()
        {
            InvDatabase invBase = GameObject.Find("ToolsDatabase").GetComponent<InvDatabase>();
            InvBaseItem originalBow = invBase.items[3];

            GameObject attachment = originalBow.attachment;
            try
            {
                Bow bow = originalBow.attachment != null ? originalBow.attachment.GetComponent<Bow>() : null;
                if (bow == null) bow = UnityEngine.Object.FindObjectOfType<Bow>();
                if (bow != null)
                {
                    Bow bowComponent = UnityEngine.Object.Instantiate<Bow>(bow, bow.transform.parent);
                    bowComponent.transform.localPosition = bow.transform.localPosition;
                    bowComponent.transform.localRotation = bow.transform.localRotation;
                    bowComponent.transform.localScale = bow.transform.localScale;
                    bowComponent.gameObject.name = "CustomBow";
                    bowComponent.coolDown = 0.14f; // 5x faster
                    // Keep all references vanilla for shooting reliability.
                    // Attach visual non-destructively to the gun tool (no reference replacement).
                    var gunEnabler = bowComponent.gameObject.GetComponent<GunEnabler>();
                    if (gunEnabler != null)
                    {
                        var gunTool = gunEnabler.gunTool;
                        if (gunTool == null)
                        {
                            // fallback: search common names
                            var t = bowComponent.transform.Find("Bow");
                            if (t == null) t = bowComponent.transform.Find("ElvenLongBow");
                            if (t != null) gunTool = t.gameObject;
                        }
                        if (gunTool != null)
                        {
                            LoadModResource.ReplaceVisual(gunTool, "CustomBow", bowComponent.gameObject);
                            LoadModResource.HideRoots["CustomBow"] = bowComponent.gameObject;
                            LoadModResource.HideRenderers(bowComponent.gameObject);
                            if (bowComponent.bowObject != null) LoadModResource.HideRenderers(bowComponent.bowObject);
                            if (gunTool != null) LoadModResource.HideRenderers(gunTool);
                            if (LoadModResource.SpawnedModels.TryGetValue("CustomBow", out var sm) && sm != null)
                            {
                                foreach (var r in sm.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = true;
                                var mr = sm.GetComponent<Renderer>(); if (mr != null) mr.enabled = true;
                            }
                            LoggerInstance.Msg("CustomBow ReplaceVisual called");
                        }
                        else
                        {
                            LoggerInstance.Warning("CustomBow: gunTool not found");
                        }
                    }
                    else
                    {
                        LoggerInstance.Warning("CustomBow: GunEnabler not found");
                    }
                    attachment = bowComponent.gameObject;
                }
            }
            catch (System.Exception ex)
            {
                LoggerInstance.Warning("CustomBow setup failed, using vanilla attachment: " + ex.Message);
                attachment = originalBow.attachment;
            }

            GameObject newLoot = LootParentHack.Make(originalBow.loot, "CustomBow");

            var bowEffects = new List<InvEffect>();
            if (originalBow.effects != null)
            {
                foreach (var e in originalBow.effects) bowEffects.Add(e);
            }
            bowEffects.Add(new InvEffect() { id = InvEffect.Identifier.EarthMagic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 0 });
            bowEffects.Add(new InvEffect() { id = InvEffect.Identifier.FireMagic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 5 });
            bowEffects.Add(new InvEffect() { id = InvEffect.Identifier.LightningMagic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 5 });
            bowEffects.Add(new InvEffect() { id = InvEffect.Identifier.IceMagic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 0 });
            bowEffects.Add(new InvEffect() { id = InvEffect.Identifier.Magic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 0 });
            bowEffects.Add(new InvEffect() { id = InvEffect.Identifier.DarkMagic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 0 });
            bowEffects.Add(new InvEffect() { id = InvEffect.Identifier.HealingMagic, modifier = InvEffect.Modifier.Added, amount = 5, duration = 0 });
            bowEffects.Add(new InvEffect() { id = InvEffect.Identifier.HealingMagic, modifier = InvEffect.Modifier.Added, amount = 20, duration = 20 });

            InvBaseItem customBow = new InvBaseItem()
            {
                id16 = modId16++,
                attachment = attachment,
                category = originalBow.category,
                color = originalBow.color,
                durability = 250,
                effects = bowEffects,
                extraOptions = originalBow.extraOptions,
                iconAtlas = LoadModResource.IconAtlas,
                iconName = "CustomBow",
                loot = newLoot,
                name = "CustomBow",
                options = originalBow.options,
                price = originalBow.price,
                slot = originalBow.slot,
                stats = originalBow.stats
            };
            invBase.items.Add(customBow);

            Register("CustomBow", customBow);
        }

        public InvBaseItem CopyItemExact(string itemName, InvDatabase invDataBase, int originalItemId)
        {
            InvBaseItem originalItem = invDataBase.items[originalItemId];

            InvBaseItem item = new InvBaseItem()
            {
                id16 = modId16++,
                attachment = originalItem.attachment,
                category = originalItem.category,
                color = originalItem.color,
                durability = originalItem.durability,
                effects = originalItem.effects,
                extraOptions = originalItem.extraOptions,

                iconAtlas = originalItem.iconAtlas,
                iconName = originalItem.iconName,

                loot = originalItem.loot,
                name = itemName,                        //originalItem.name,
                options = originalItem.options,
                price = originalItem.price,
                slot = originalItem.slot,
                stats = originalItem.stats
            };
            invDataBase.items.Add(item);

            return item;
        }

        public InvBaseItem CopyItem(string itemName, InvDatabase invDataBase, int originalItemId)
        {
            InvBaseItem originalItem = invDataBase.items[originalItemId];

            var iconAtlas = LoadModResource.IconAtlas;
            InvBaseItem item = new InvBaseItem()
            {
                id16 = modId16++,
                attachment = originalItem.attachment,
                category = originalItem.category,
                color = originalItem.color,
                durability = originalItem.durability,
                effects = originalItem.effects,
                extraOptions = originalItem.extraOptions,

                iconAtlas = iconAtlas != null ? iconAtlas : originalItem.iconAtlas,
                iconName = iconAtlas != null ? itemName : originalItem.iconName,

                loot = LootParentHack.Make(originalItem.loot, itemName),
                name = itemName,                        //originalItem.name,
                options = originalItem.options,
                price = originalItem.price,
                slot = originalItem.slot,
                stats = originalItem.stats
            };
            invDataBase.items.Add(item);

            return item;
        }

        public void Register(string itemName, InvBaseItem itemBase)
        {
            var field = InvDatabase.byNames;
            if (field.ContainsKey(itemName))
            {
                field[itemName] = itemBase;
            }
            else
            {
                field.Add(itemName, itemBase);
            }

            LoggerInstance.Msg($"Item {itemName} registred");
        }

        public void Register(InvBaseItem itemBase)
        {
            var field = InvDatabase.byNames;
            field[itemBase.name] = itemBase;

            LoggerInstance.Msg($"Item {itemBase.name} registred");
        }

        private void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            MelonLogger.Msg($"[HOOKED LOG] {type}: {condition}");
        }


        protected void LoadRecipes()
        {
            string path = Application.dataPath + "/../" + "Mods/Recipes";
            if (!Directory.Exists(path))
            {
                LoggerInstance.Msg($"Directory {path} for mod recipes doesn't exist!");
                return;
            }
            RecipeManager recipeManager = GameObject.Find("RecipeManager").GetComponent<RecipeManager>();
            if (recipeManager == null)
            {
                LoggerInstance.Msg($"RecipeManager not Found!");
                return;
            }
            // Scan the Recipes folder recursively, so recipes placed in the
            // standard category subfolders (Craft Table, Furnace, Cauldron)
            // and in a TestMod subfolder are all found.
            System.Collections.Generic.IEnumerable<string> files = Directory.GetFiles(path, "*.xml", SearchOption.AllDirectories);
            var seenRecipeFiles = new System.Collections.Generic.HashSet<string>();
            foreach (string text in files)
            {
                if (!seenRecipeFiles.Add(Path.GetFileName(text)))
                {
                    continue;
                }
                try
                {
                    Recipe recipe = recipeManager.parse(File.ReadAllText(text));
                    if (recipe == null)
                    {
                        LoggerInstance.Msg("Recipe parse failed for file " + text);
                        continue;
                    }
                    if (recipeManager.categorized.ContainsKey(recipe.result.baseItem.category))
                    {
                        recipeManager.AddRecipe(recipeManager.categorized[recipe.result.baseItem.category], recipe);
                        LoggerInstance.Msg("Mod recipe added " + recipe.name);
                    }
                    else
                    {
                        recipeManager.AddRecipe(recipeManager.categorized[InvBaseItem.CreativeCategory.Weapons], recipe);
                        LoggerInstance.Msg("Mod recipe added " + recipe.name);
                    }
                }
                catch (System.Exception message)
                {
                    LoggerInstance.Msg("Unable to load user recipe from file " + text);
                    LoggerInstance.Msg($"Error msg:{message.Message}");
                    UnityEngine.Debug.Log("Unable to load user recipe from file " + text);
                    UnityEngine.Debug.LogError(message.ToString());
                }
            }
        }
    }

}
