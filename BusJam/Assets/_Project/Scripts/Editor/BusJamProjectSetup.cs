using System.IO;
using System.Linq;
using BusJam.Game.Bootstrap;
using BusJam.Game.Config;
using BusJam.Game.LevelEditor;
using BusJam.Game.Presentation.Animation;
using BusJam.Game.Presentation.InputHandling;
using BusJam.Game.Presentation.UI;
using BusJam.Game.Presentation.Views;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BusJam.EditorTools
{
    /// <summary>
    /// One-click project setup. Generates the assets a designer would normally author by hand:
    /// materials, prefabs (Passenger, Bus, Tile, Obstacle), the GameConfig asset, the UI prefab,
    /// and both scenes with the environment and layout anchors. After running it once, every
    /// result is an ordinary asset that can be edited in the Editor.
    /// </summary>
    public static class BusJamProjectSetup
    {
        private const string Root = "Assets/_Project";
        private const string ModelsDir = Root + "/Art/Models";
        private const string MaterialsDir = Root + "/Art/Materials";
        private const string UiArtDir = Root + "/Art/UI";
        private const string AnimationsDir = Root + "/Art/Animations";
        private const string PrefabsDir = Root + "/Prefabs";
        private const string ConfigDir = Root + "/Config";
        private const string ScenesDir = Root + "/Scenes";

        private const string ConfigPath = ConfigDir + "/GameConfig.asset";
        private const string GameScenePath = ScenesDir + "/" + LevelEditorBridge.GameScene + ".unity";
        private const string EditorScenePath = ScenesDir + "/" + LevelEditorBridge.EditorScene + ".unity";

        // Layout numbers used to place the scene anchors (designers can move them afterwards).
        private const float BusLength = 4.4f;
        private const float BusWidth = BusLength * 0.39f;
        private const float AuthoredBusLength = 2.82f;   // Bus.fbx as exported from Blender
        private const float AuthoredSeatHeight = 0.52f;
        private const float AuthoredSeatSpacing = 0.85f;
        private const float PassengerHeight = 0.7f;
        private const float WaitingZ = 1.75f;
        private const float SlotSpacing = 1.05f;
        private const float SlotTop = 0.06f;
        private const float RoadHeight = -0.1f;
        private const int WaitingSlots = 5;

        // RoadSegment.fbx is baked to game units in Blender (process_road.py): origin on the road's
        // centre line, sidewalk top at height 0, road band 2.316 wide, segment 11.02 long.
        private const float RoadSegmentLength = 11.02f;
        private const int RoadSegmentsEachSide = 3;

        private static readonly Color GrassColor = new Color(0.47f, 0.76f, 0.33f);

        [MenuItem("Bus Jam/Setup Project (Prefabs, Config, Scenes)", priority = 0)]
        public static void SetupProject()
        {
            if (!EnsureTextMeshPro()) return;

            bool scenesExist = File.Exists(GameScenePath) || File.Exists(EditorScenePath);
            if (scenesExist && !EditorUtility.DisplayDialog("Bus Jam setup",
                    "This rebuilds the Game and LevelEditor scenes and the generated prefabs.\n" +
                    "Changes made by hand to those will be replaced.", "Rebuild", "Cancel"))
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolders();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); // clean workspace

            var materials = CreateMaterials();
            var rounded = CreateRoundedSprite();

            var tile = CreateTilePrefab();
            var slot = CreateSlotPrefab();
            var obstacle = CreateObstaclePrefab();
            var bus = CreateBusPrefab();
            var passenger = CreatePassengerPrefab(FindPassengerModel());

            var config = CreateOrUpdateConfig(passenger, bus, tile, obstacle, materials);

            BuildGameScene(config, slot, materials, rounded);
            BuildLevelEditorScene(config);
            ApplyBuildOrder();

            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            Selection.activeObject = config;
            Debug.Log("[BusJam] Setup complete. Prefabs in " + PrefabsDir + ", config at " + ConfigPath + ". Press Play.");
        }

        [MenuItem("Bus Jam/Rebuild Passenger Prefab From Selected Model", priority = 1)]
        public static void RebuildPassengerFromSelection()
        {
            var model = Selection.activeObject as GameObject;
            if (model == null || !AssetDatabase.Contains(model))
            {
                EditorUtility.DisplayDialog("Bus Jam", "Select a character model (FBX) or prefab in the Project window first.", "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string openScene = SceneManager.GetActiveScene().path;

            EnsureFolders();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var passenger = CreatePassengerPrefab(model);

            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (config != null)
            {
                config.passengerPrefab = passenger;
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }

            if (!string.IsNullOrEmpty(openScene)) EditorSceneManager.OpenScene(openScene, OpenSceneMode.Single);
            Selection.activeObject = passenger;
            Debug.Log($"[BusJam] Passenger prefab rebuilt from '{model.name}'.");
        }

        [MenuItem("Bus Jam/Rebuild UI Only", priority = 2)]
        public static void RebuildUiOnly()
        {
            if (!EnsureTextMeshPro()) return;
            if (!File.Exists(GameScenePath))
            {
                EditorUtility.DisplayDialog("Bus Jam", "Game scene not found. Run Bus Jam > Setup Project first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            var bootstrapper = Object.FindObjectOfType<GameBootstrapper>();
            if (bootstrapper == null)
            {
                EditorUtility.DisplayDialog("Bus Jam", "No GameBootstrapper in the Game scene. Run Bus Jam > Setup Project.", "OK");
                return;
            }

            // Replace the UI instance only; prefabs, layout and environment stay untouched.
            var oldUi = Object.FindObjectOfType<HudView>(true);
            if (oldUi != null)
            {
                var canvas = oldUi.GetComponentInParent<Canvas>(true);
                Object.DestroyImmediate(canvas != null ? canvas.gameObject : oldUi.gameObject);
            }

            var ui = BuildUi(CreateRoundedSprite());
            EnsureEventSystem();
            Set(bootstrapper, "hud", ui.GetComponentInChildren<HudView>(true));
            Set(bootstrapper, "endScreen", ui.GetComponentInChildren<EndScreenView>(true));

            EditorSceneManager.SaveScene(scene);
            Debug.Log("[BusJam] Game UI rebuilt (HUD + end screen). Prefabs and scene layout were not changed.");
        }

        /// <summary>Game first (the app opens there), then LevelEditor.</summary>
        private static void ApplyBuildOrder()
        {
            var order = new[] { GameScenePath, EditorScenePath };
            EditorBuildSettings.scenes = order.Where(File.Exists).Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
        }

        // ------------------------------------------------------------------ prerequisites

        private static bool EnsureTextMeshPro()
        {
            var settings = Resources.Load<TMP_Settings>("TMP Settings");
            if (settings != null && TMP_Settings.defaultFontAsset != null) return true;

            EditorUtility.DisplayDialog("Bus Jam setup",
                "TextMeshPro resources are not imported yet.\n\n" +
                "In the window that opens, click 'Import TMP Essentials', wait for the import, " +
                "then run Bus Jam > Setup Project again.", "OK");
            EditorApplication.ExecuteMenuItem("Window/TextMeshPro/Import TMP Essential Resources");
            return false;
        }

        private static void EnsureFolders()
        {
            foreach (var dir in new[] { ModelsDir, MaterialsDir, UiArtDir, AnimationsDir, PrefabsDir, PrefabsDir + "/UI", ConfigDir, ScenesDir })
                Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------------ materials & sprites

        private sealed class Materials
        {
            public Material Ground, Sidewalk, Road, Curb, Dash, Board, Frame;
        }

        private static Materials CreateMaterials() => new Materials
        {
            Ground = CreateMaterial("Ground", GrassColor),
            Sidewalk = CreateMaterial("Sidewalk", new Color(0.93f, 0.89f, 0.80f)),
            Road = CreateMaterial("Road", new Color(0.36f, 0.36f, 0.45f)),
            Curb = CreateMaterial("Curb", new Color(0.97f, 0.95f, 0.90f)),
            Dash = CreateMaterial("LaneDash", Color.white),
            Board = CreateMaterial("BoardPlate", new Color(0.80f, 0.82f, 0.95f)),
            Frame = CreateMaterial("BoardFrame", new Color(0.98f, 0.94f, 0.84f))
        };

        private static Material CreateMaterial(string name, Color color)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.color = color;
            material.SetFloat("_Glossiness", 0.15f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Sprite CreateRoundedSprite()
        {
            const int size = 64;
            const int radius = 22;
            string path = UiArtDir + "/RoundedRect.png";

            if (!File.Exists(path))
            {
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                        float dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f));
                    }
                texture.SetPixels32(pixels);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(radius, radius, radius, radius);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ------------------------------------------------------------------ prefabs

        private static GameObject CreateTilePrefab()
        {
            var root = new GameObject("Tile");
            var model = InstantiateModel("GridTile,RoundedTile", root.transform, PrimitiveType.Cube, new Vector3(0.92f, 0.12f, 0.92f));
            ModelFitter.FitFootprint(root.transform, model.transform, 0.92f);
            // Pivot on the top surface: passengers stand at the tile's position.
            float height = WorldBounds(model).size.y;
            model.transform.position += Vector3.down * height;
            return SavePrefab(root, "Tile");
        }

        private static GameObject CreateSlotPrefab()
        {
            var root = new GameObject("Slot");
            var model = InstantiateModel("SlotPlate,GridTile,RoundedTile", root.transform, PrimitiveType.Cube, new Vector3(0.95f, 0.08f, 0.95f));
            ModelFitter.FitFootprint(root.transform, model.transform, 0.98f);
            // Pivot on the top surface: waiting passengers stand at the slot's position.
            float height = WorldBounds(model).size.y;
            model.transform.position += Vector3.down * height;
            return SavePrefab(root, "Slot");
        }

        private static GameObject CreateObstaclePrefab()
        {
            var root = new GameObject("Obstacle");
            var model = InstantiateModel("Barrier", root.transform, PrimitiveType.Cube, new Vector3(0.9f, 0.6f, 0.9f));
            ModelFitter.FitFootprint(root.transform, model.transform, 0.9f);
            return SavePrefab(root, "Obstacle");
        }

        private static BusView CreateBusPrefab()
        {
            var root = new GameObject("Bus");
            var model = InstantiateModel("Bus", root.transform, PrimitiveType.Cube, new Vector3(AuthoredBusLength, 0.8f, 1.05f));
            ModelFitter.FitLengthX(root.transform, model.transform, BusLength);

            // Seats: use anchors authored inside the model (empties named Seat0..n) when present,
            // otherwise fall back to the layout of the original procedural bus.
            var modelSeats = model.GetComponentsInChildren<Transform>(true)
                .Where(t => t != model.transform && t.name.StartsWith("Seat"))
                .OrderBy(t => t.position.x)
                .ToArray();

            Vector3[] seatPositions;
            if (modelSeats.Length > 0)
            {
                seatPositions = modelSeats.Select(t => t.position).ToArray();
            }
            else
            {
                float k = BusLength / AuthoredBusLength;
                seatPositions = Enumerable.Range(0, 3)
                    .Select(i => new Vector3((-AuthoredSeatSpacing + i * AuthoredSeatSpacing) * k, AuthoredSeatHeight * k, 0f))
                    .ToArray();
            }

            var seats = new Transform[seatPositions.Length];
            for (int i = 0; i < seats.Length; i++)
            {
                var seat = new GameObject($"Seat{i}").transform;
                seat.SetParent(root.transform, false);
                seat.position = seatPositions[i];
                seat.localRotation = Quaternion.Euler(0f, 90f, 0f); // seated passengers face the driving direction (+X)
                seats[i] = seat;
            }

            // Only the body takes the bus colour when the model separates it (BusBody / BusDetails).
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            var tinted = renderers.Where(r => r.name.Contains("Body")).ToArray();
            if (tinted.Length == 0) tinted = renderers;

            var view = root.AddComponent<BusView>();
            SetArray(view, "tintRenderers", tinted.Cast<Object>().ToArray());
            SetArray(view, "seats", seats.Cast<Object>().ToArray());
            return SavePrefab(root, "Bus").GetComponent<BusView>();
        }

        private static PassengerView CreatePassengerPrefab(GameObject modelAsset)
        {
            if (modelAsset != null)
            {
                // Reimport (loop flags) must happen BEFORE an instance exists, otherwise the
                // instance and its Animator reference can be invalidated by the reimport.
                string modelPath = AssetDatabase.GetAssetPath(modelAsset);
                EnsureLoopingClips(modelPath);
                modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            }

            var root = new GameObject("Passenger");
            GameObject model;

            if (modelAsset != null)
            {
                model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
                model.transform.SetParent(root.transform, false);
                model.name = "Model";
            }
            else
            {
                model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                model.name = "Model (placeholder)";
                Object.DestroyImmediate(model.GetComponent<Collider>());
                model.transform.SetParent(root.transform, false);
                model.transform.localScale = new Vector3(0.55f, 0.42f, 0.55f);
                model.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            }

            ModelFitter.FitHeight(root.transform, model.transform, PassengerHeight);

            var collider = root.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.45f, 0f);
            collider.height = 0.9f;
            collider.radius = 0.32f;

            var animator = model.GetComponentInChildren<Animator>(true);
            if (modelAsset != null) animator = SetupAnimator(modelAsset, model, animator);

            var view = root.AddComponent<PassengerView>();
            SetArray(view, "tintRenderers", model.GetComponentsInChildren<Renderer>(true).Cast<Object>().ToArray());
            Set(view, "animator", animator);
            Set(view, "hitCollider", collider);
            return SavePrefab(root, "Passenger").GetComponent<PassengerView>();
        }

        /// <summary>Builds an Idle/Walk controller from the clips inside the model file, if any.</summary>
        private static Animator SetupAnimator(GameObject modelAsset, GameObject model, Animator animator)
        {
            string modelPath = AssetDatabase.GetAssetPath(modelAsset);
            var clips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToList();

            if (clips.Count == 0)
            {
                if (animator != null && animator.runtimeAnimatorController == null)
                    Debug.Log("[BusJam] Passenger model has no animation clips; passengers will slide without animation.");
                return animator;
            }

            AnimationClip Find(params string[] keys) =>
                clips.FirstOrDefault(c => keys.Any(k => c.name.ToLowerInvariant().Contains(k)));

            var idle = Find("idle", "stand") ?? clips[0];
            var walk = Find("walk", "run", "jog") ?? clips.FirstOrDefault(c => c != idle) ?? idle;

            string controllerPath = AnimationsDir + "/Passenger.controller";
            AssetDatabase.DeleteAsset(controllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var machine = controller.layers[0].stateMachine;
            var idleState = machine.AddState("Idle");
            idleState.motion = idle;
            var walkState = machine.AddState("Walk");
            walkState.motion = walk;
            machine.defaultState = idleState;

            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            Debug.Log($"[BusJam] Passenger animations: Idle = '{idle.name}', Walk = '{walk.name}'.");
            return animator;
        }

        /// <summary>Imported clips do not loop by default; idle and walk cycles must.</summary>
        private static void EnsureLoopingClips(string modelPath)
        {
            if (!(AssetImporter.GetAtPath(modelPath) is ModelImporter importer)) return;

            bool changed = false;
            if (importer.animationType == ModelImporterAnimationType.None)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                changed = true;
            }

            var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                if (clip.loopTime) continue;
                clip.loopTime = true;
                changed = true;
            }

            if (!changed) return;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        private static GameObject FindPassengerModel()
        {
            // The project's own stickman (tint-ready, rigged, Idle/Walk) is preferred.
            var bundled = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/Stickman.fbx");
            if (bundled != null) return bundled;

            foreach (var query in new[] { "stickman t:Model", "stickman t:Prefab", "stick t:Model", "character t:Model" })
            {
                foreach (var guid in AssetDatabase.FindAssets(query))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (path.StartsWith(PrefabsDir)) continue; // skip our own generated prefabs
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (asset != null)
                    {
                        Debug.Log($"[BusJam] Using '{path}' as the passenger model.");
                        return asset;
                    }
                }
            }

            Debug.LogWarning("[BusJam] No stickman model found; the Passenger prefab uses a capsule. " +
                             "Select your model and run Bus Jam > Rebuild Passenger Prefab From Selected Model.");
            return null;
        }

        private static GameObject InstantiateModel(string modelNames, Transform parent, PrimitiveType fallback, Vector3 fallbackSize)
        {
            // modelNames: comma-separated candidates, first one found wins (e.g. "GridTile,RoundedTile").
            GameObject asset = null;
            foreach (var candidate in modelNames.Split(','))
            {
                asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/{candidate.Trim()}.fbx");
                if (asset != null) break;
            }
            GameObject model;
            if (asset != null)
            {
                model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            }
            else
            {
                Debug.LogWarning($"[BusJam] {modelNames} not found in {ModelsDir}; using a primitive.");
                model = GameObject.CreatePrimitive(fallback);
                Object.DestroyImmediate(model.GetComponent<Collider>());
                model.transform.localScale = fallbackSize;
                model.transform.localPosition = Vector3.up * fallbackSize.y * 0.5f;
            }

            model.name = "Model";
            model.transform.SetParent(parent, false);
            return model;
        }

        private static GameObject SavePrefab(GameObject root, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/{name}.prefab");
            Object.DestroyImmediate(root);
            Debug.Log(prefab != null ? $"[BusJam] Prefab saved: {name}" : $"[BusJam] FAILED to save prefab: {name}");
            return prefab;
        }

        private static GameConfig CreateOrUpdateConfig(PassengerView passenger, BusView bus, GameObject tile, GameObject obstacle, Materials m)
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<GameConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            config.passengerPrefab = passenger;
            config.busPrefab = bus;
            config.tilePrefab = tile;
            config.obstaclePrefab = obstacle;
            config.boardMaterial = m.Board;
            config.frameMaterial = m.Frame;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            return config;
        }

        // ------------------------------------------------------------------ road segment (environment)

        private static GameObject CreateRoadSegmentPrefab()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/RoadSegment.fbx");
            if (asset == null) return null;

            var material = CreateRoadMaterial();
            var root = new GameObject("RoadSegment");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);

            // The origin is baked in the file; only correct the import scale (FBX unit settings vary).
            float length = WorldBounds(model).size.x;
            if (length > 0.001f) model.transform.localScale *= RoadSegmentLength / length;

            if (material != null)
            {
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();
            }

            GameObjectUtility.SetStaticEditorFlags(model, StaticEditorFlags.BatchingStatic);
            return SavePrefab(root, "RoadSegment");
        }

        private static Material CreateRoadMaterial()
        {
            string albedoPath = ModelsDir + "/RoadSegment_BaseColor.jpg";
            string normalPath = ModelsDir + "/RoadSegment_Normal.png";
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            if (albedo == null) return null;

            if (AssetImporter.GetAtPath(normalPath) is TextureImporter normalImporter && normalImporter.textureType != TextureImporterType.NormalMap)
            {
                normalImporter.textureType = TextureImporterType.NormalMap;
                normalImporter.SaveAndReimport();
            }
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);

            var material = CreateMaterial("RoadSegment", Color.white);
            material.mainTexture = albedo;
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
            }
            material.SetFloat("_Glossiness", 0.1f);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ------------------------------------------------------------------ Game scene

        private static void BuildGameScene(GameConfig config, GameObject slotPrefab, Materials m, Sprite rounded)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera and light.
            var cameraGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(CameraFitter));
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = GrassColor;

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.05f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.45f;
            light.transform.rotation = Quaternion.Euler(65f, -25f, 0f);

            // Layout anchors (designers move these).
            float roadNear = WaitingZ + 0.5f + 0.3f;
            float roadFar = roadNear + BusWidth + 0.6f;
            float roadCenter = (roadNear + roadFar) * 0.5f;

            var layoutGo = new GameObject("Layout");
            var layout = layoutGo.AddComponent<SceneLayout>();
            var boardAnchor = Anchor("BoardAnchor", layoutGo.transform, new Vector3(0f, 0f, 0.5f));
            var waitingRoot = Anchor("WaitingArea", layoutGo.transform, Vector3.zero);
            var slots = new Transform[WaitingSlots];
            for (int i = 0; i < WaitingSlots; i++)
            {
                slots[i] = Anchor($"Slot{i}", waitingRoot, new Vector3((i - (WaitingSlots - 1) * 0.5f) * SlotSpacing, SlotTop, WaitingZ));
                var slotTile = (GameObject)PrefabUtility.InstantiatePrefab(slotPrefab);
                slotTile.transform.SetParent(slots[i], false);
            }
            var roadSegment = CreateRoadSegmentPrefab();
            float busY = roadSegment != null ? 0f : RoadHeight; // the segment's road surface sits at ~0

            var busStop = Anchor("BusStop", layoutGo.transform, new Vector3(0f, busY, roadCenter));
            var busDoor = Anchor("BusDoor", layoutGo.transform, new Vector3(0f, 0f, roadNear - 0.05f));
            var busDeparture = Anchor("BusDeparture", layoutGo.transform, new Vector3(BusLength * 2f + 12f, busY, roadCenter));

            Set(layout, "boardAnchor", boardAnchor);
            SetArray(layout, "waitingSlots", slots.Cast<Object>().ToArray());
            Set(layout, "busStop", busStop);
            Set(layout, "busDoor", busDoor);
            Set(layout, "busDeparture", busDeparture);
            SetFloat(layout, "busSpacing", BusLength + 0.35f);

            // Static environment.
            var env = new GameObject("Environment").transform;
            const float wide = 200f;
            float walkNear = 0.5f + config.boardPadding + config.frameThickness;
            Block("Grass", env, m.Ground, new Vector3(0f, -0.25f, -2f), new Vector3(wide, 0.2f, wide));
            if (roadSegment != null)
            {
                // Modular road + grass segments in a row; a slightly lower sidewalk strip fills the
                // gap between the board frame and the segments' own sidewalk.
                Block("SidewalkUnderlay", env, m.Sidewalk, new Vector3(0f, -0.062f, (walkNear + roadNear) * 0.5f), new Vector3(wide, 0.1f, roadNear - walkNear));
                var road = new GameObject("Road").transform;
                road.SetParent(env, false);
                for (int i = -RoadSegmentsEachSide; i <= RoadSegmentsEachSide; i++)
                {
                    var segment = (GameObject)PrefabUtility.InstantiatePrefab(roadSegment);
                    segment.transform.SetParent(road, false);
                    segment.transform.position = new Vector3(i * RoadSegmentLength, 0f, roadCenter);
                }
            }
            else
            {
                Block("Sidewalk", env, m.Sidewalk, new Vector3(0f, -0.05f, (walkNear + roadNear) * 0.5f), new Vector3(wide, 0.1f, roadNear - walkNear));
                Block("Road", env, m.Road, new Vector3(0f, RoadHeight - 0.05f, roadCenter), new Vector3(wide, 0.1f, roadFar - roadNear));
                Block("CurbNear", env, m.Curb, new Vector3(0f, -0.04f, roadNear), new Vector3(wide, 0.12f, 0.16f));
                Block("CurbFar", env, m.Curb, new Vector3(0f, -0.04f, roadFar), new Vector3(wide, 0.12f, 0.16f));
                var dashes = new GameObject("LaneDashes").transform;
                dashes.SetParent(env, false);
                for (int i = -14; i <= 14; i++)
                    Block($"Dash{i + 14}", dashes, m.Dash, new Vector3(i * 1.8f, RoadHeight + 0.005f, roadFar - 0.3f), new Vector3(0.8f, 0.01f, 0.08f));
            }

            // Runtime roots and systems.
            var boardRoot = new GameObject("Board").transform;
            var systems = new GameObject("Systems");
            var bootstrapper = systems.AddComponent<GameBootstrapper>();
            var animations = systems.AddComponent<AnimationQueue>();
            var input = systems.AddComponent<InputHandler>();
            Set(input, "inputCamera", camera);

            // UI (saved as a prefab, instance in the scene). Buttons need an EventSystem.
            var ui = BuildUi(rounded);
            EnsureEventSystem();

            Set(bootstrapper, "config", config);
            Set(bootstrapper, "sceneLayout", layout);
            Set(bootstrapper, "boardRoot", boardRoot);
            Set(bootstrapper, "cameraFitter", cameraGo.GetComponent<CameraFitter>());
            Set(bootstrapper, "animationQueue", animations);
            Set(bootstrapper, "inputHandler", input);
            Set(bootstrapper, "hud", ui.GetComponentInChildren<HudView>(true));
            Set(bootstrapper, "endScreen", ui.GetComponentInChildren<EndScreenView>(true));

            // Frame a 6x6 board so the Scene/Game view looks right before pressing Play.
            var preview = new Bounds(new Vector3(0f, 0f, (roadFar - 6.6f) * 0.5f), new Vector3(7.2f, 0.5f, roadFar + 6.6f));
            cameraGo.GetComponent<CameraFitter>().Fit(preview, config.cameraPitch, config.cameraFieldOfView, config.cameraPadding, config.cameraTopOffset);

            EditorSceneManager.SaveScene(scene, GameScenePath);
        }

        private static GameObject BuildUi(Sprite rounded)
        {
            var ink = new Color(0.16f, 0.22f, 0.38f);
            var dim = new Color(0.05f, 0.08f, 0.15f, 0.6f);

            var canvasGo = new GameObject("GameUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            // HUD
            var hud = CreateScreen<HudView>("HUD", canvasGo.transform);
            var levelBadge = Badge("LevelBadge", hud.transform, rounded, new Vector2(0.04f, 0.885f), new Vector2(0.26f, 0.975f));
            Label("LevelCaption", levelBadge.transform, "Level", 38, ink, TextAlignmentOptions.Center, new Vector2(0f, 0.58f), new Vector2(1f, 0.95f));
            Set(hud, "levelNumber", Label("LevelNumber", levelBadge.transform, "1", 78, ink, TextAlignmentOptions.Center, new Vector2(0f, 0.02f), new Vector2(1f, 0.66f)));
            var timerBadge = Badge("TimerBadge", hud.transform, rounded, new Vector2(0.70f, 0.905f), new Vector2(0.96f, 0.965f));
            Set(hud, "timerBadge", timerBadge);
            Set(hud, "timerLabel", Label("Timer", timerBadge.transform, "1:00", 60, ink, TextAlignmentOptions.Center, Vector2.zero, Vector2.one));

            // End screen
            var end = CreateScreen<EndScreenView>("EndScreen", canvasGo.transform);
            Panel("Dim", end.transform, dim, null, Vector2.zero, Vector2.one);
            Set(end, "titleLabel", Label("Title", end.transform, "LEVEL COMPLETE!", 110, Color.white, TextAlignmentOptions.Center, new Vector2(0f, 0.56f), new Vector2(1f, 0.70f)));
            Set(end, "subtitleLabel", Label("Subtitle", end.transform, "", 56, Color.white, TextAlignmentOptions.Center, new Vector2(0.05f, 0.46f), new Vector2(0.95f, 0.56f)));
            Set(end, "hintLabel", Label("Hint", end.transform, "TAP TO CONTINUE", 60, Color.white, TextAlignmentOptions.Center, new Vector2(0f, 0.22f), new Vector2(1f, 0.30f)));

            hud.gameObject.SetActive(false);
            end.gameObject.SetActive(false);

            PrefabUtility.SaveAsPrefabAssetAndConnect(canvasGo, PrefabsDir + "/UI/GameUI.prefab", InteractionMode.AutomatedAction);
            return canvasGo;
        }

        // ------------------------------------------------------------------ LevelEditor scene

        private static void BuildLevelEditorScene(GameConfig config)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.18f, 0.22f);

            var editor = new GameObject("LevelEditor").AddComponent<LevelEditorController>();
            Set(editor, "config", config);

            EditorSceneManager.SaveScene(scene, EditorScenePath);
        }

        // ------------------------------------------------------------------ helpers

        private static Transform Anchor(string name, Transform parent, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = position;
            return t;
        }

        private static void Block(string name, Transform parent, Material material, Vector3 position, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static T CreateScreen<T>(string name, Transform parent) where T : Component
        {
            var rect = UiRect(name, parent, Vector2.zero, Vector2.one);
            return rect.gameObject.AddComponent<T>();
        }

        private static RectTransform UiRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image Panel(string name, Transform parent, Color color, Sprite sprite, Vector2 anchorMin, Vector2 anchorMax)
        {
            var image = UiRect(name, parent, anchorMin, anchorMax).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
            }
            return image;
        }

        private static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        private static Image Badge(string name, Transform parent, Sprite rounded, Vector2 anchorMin, Vector2 anchorMax)
        {
            var shadow = Panel(name + "Shadow", parent, new Color(0f, 0f, 0f, 0.22f), rounded, anchorMin, anchorMax);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            return Panel(name, parent, Color.white, rounded, anchorMin, anchorMax);
        }

        private static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions alignment, Vector2 anchorMin, Vector2 anchorMax)
        {
            var label = UiRect(name, parent, anchorMin, anchorMax).gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.fontStyle = FontStyles.Bold;
            label.color = color;
            label.alignment = alignment;
            label.enableWordWrapping = true;
            label.raycastTarget = false;
            return label;
        }

        private static Bounds WorldBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogError($"[BusJam] Field '{field}' not found on {target.GetType().Name}.");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}