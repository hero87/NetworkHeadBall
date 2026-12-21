using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Managing.Predicting;
using FishNet.Managing.Timing;
using FishNet.Object;
using FishNet.Transporting.Tugboat;
using NetworkHeadBall.Config;
using NetworkHeadBall.Gameplay;
using NetworkHeadBall.Input;
using NetworkHeadBall.Networking;
using NetworkHeadBall.Presentation;
using NetworkHeadBall.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NetworkHeadBall.Editor
{
    public static class ProjectSetupBuilder
    {
        private const string ConfigPath = "Assets/_Projects/Config/GameConfig.asset";
        private const string PhysicsFolder = "Assets/_Projects/Physics";
        private const string PrefabNetworkFolder = "Assets/_Projects/Prefabs/Network";
        private const string PrefabTexFolder = "Assets/_Projects/Prefabs/Textures";
        private const string ScenePath = "Assets/_Projects/Scenes/GameScene.unity";

        private const string BluePlayerPrefabPath = PrefabNetworkFolder + "/BluePlayer.prefab";
        private const string RedPlayerPrefabPath = PrefabNetworkFolder + "/RedPlayer.prefab";
        private const string BallPrefabPath = PrefabNetworkFolder + "/Football.prefab";
        private const string ShadowTexPath = PrefabTexFolder + "/SoftShadow.png";

        private const int LayerPlayer = 8;
        private const int LayerBall = 9;
        private const int LayerGround = 10;
        private const int LayerGoalFrame = 11;
        private const int LayerGoalTrigger = 12;

        [MenuItem("NetworkHeadBall/1. Generate Full Project Scene & Prefabs")]
        public static void BuildAll()
        {
            Debug.Log("[ProjectSetupBuilder] Starting full NetworkHeadBall project setup...");

            EnsureFolders();
            ConfigureProjectSettings();
            ConfigureLayersAndPhysicsMatrix();

            GameConfig config = CreateOrLoadGameConfig();
            PhysicsMaterial2D ballMat = CreateOrLoadPhysicsMat("BallPhysicsMat", 0.22f, 0.78f);
            PhysicsMaterial2D playerMat = CreateOrLoadPhysicsMat("PlayerPhysicsMat", 0.0f, 0.0f);
            PhysicsMaterial2D pitchMat = CreateOrLoadPhysicsMat("PitchPhysicsMat", 0.28f, 0.12f);
            PhysicsMaterial2D goalFrameMat = CreateOrLoadPhysicsMat("GoalFramePhysicsMat", 0.08f, 0.68f);

            Sprite shadowSprite = CreateOrLoadSoftShadowSprite();

            NetworkObject bluePrefab = CreatePlayerPrefab(TeamSide.Blue, BluePlayerPrefabPath, config, playerMat, shadowSprite);
            NetworkObject redPrefab = CreatePlayerPrefab(TeamSide.Red, RedPlayerPrefabPath, config, playerMat, shadowSprite);
            NetworkObject ballPrefab = CreateBallPrefab(BallPrefabPath, config, ballMat, shadowSprite);

            DefaultPrefabObjects defaultPrefabs = RegisterNetworkPrefabs(bluePrefab, redPrefab, ballPrefab);

            BuildGameScene(config, defaultPrefabs, bluePrefab, redPrefab, ballPrefab, pitchMat, goalFrameMat);
            ConfigureEditorBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ProjectSetupBuilder] Full project setup completed cleanly!");
        }

        public static void BuildAllFromCommandLine()
        {
            BuildAll();
        }

        [MenuItem("NetworkHeadBall/Update Player Visual Rigs Only")]
        public static void RebuildPlayerVisualsOnly()
        {
            Debug.Log("[ProjectSetupBuilder] Updating BluePlayer and RedPlayer visual rigs in-place (preserving root physics, colliders, and NetworkObject GUIDs/FileIDs)...");
            Sprite shadowSprite = CreateOrLoadSoftShadowSprite();
            UpdatePlayerPrefabVisuals(TeamSide.Blue, BluePlayerPrefabPath, shadowSprite);
            UpdatePlayerPrefabVisuals(TeamSide.Red, RedPlayerPrefabPath, shadowSprite);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ProjectSetupBuilder] Player visual rigs updated cleanly!");
        }

        private static void UpdatePlayerPrefabVisuals(TeamSide team, string prefabPath, Sprite shadowSprite)
        {
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            if (prefabRoot == null)
            {
                Debug.LogError($"[ProjectSetupBuilder] Failed to load player prefab at {prefabPath}");
                return;
            }

            try
            {
                var controller = prefabRoot.GetComponent<PlayerController>();
                Transform visualRoot = prefabRoot.transform.Find("VisualRoot");
                if (visualRoot == null)
                {
                    GameObject visualGo = new GameObject("VisualRoot");
                    visualGo.transform.SetParent(prefabRoot.transform, false);
                    visualRoot = visualGo.transform;
                }

                // Clear old visual rig children while preserving VisualRoot Transform & its FileID
                for (int i = visualRoot.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(visualRoot.GetChild(i).gameObject);

                BuildPlayerVisualRig(team, controller, visualRoot, shadowSprite);

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
                Debug.Log($"[ProjectSetupBuilder] Saved updated visual rig for {prefabPath}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void EnsureFolders()
        {
            string[] folders =
            {
                "Assets/_Projects/Config",
                "Assets/_Projects/Physics",
                "Assets/_Projects/Prefabs",
                PrefabNetworkFolder,
                PrefabTexFolder,
                "Assets/_Projects/Scenes"
            };

            foreach (string folder in folders)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    string parent = Path.GetDirectoryName(folder)?.Replace("\\", "/");
                    string name = Path.GetFileName(folder);
                    AssetDatabase.CreateFolder(parent, name);
                }
            }
        }

        private static void ConfigureProjectSettings()
        {
            PlayerSettings.productName = "NetworkHeadBall";
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
        }

        private static void ConfigureLayersAndPhysicsMatrix()
        {
            UnityEngine.Object tagManagerAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset").FirstOrDefault();
            if (tagManagerAsset != null)
            {
                SerializedObject so = new SerializedObject(tagManagerAsset);
                SerializedProperty layersProp = so.FindProperty("layers");
                SetLayerName(layersProp, LayerPlayer, "Player");
                SetLayerName(layersProp, LayerBall, "Ball");
                SetLayerName(layersProp, LayerGround, "Ground");
                SetLayerName(layersProp, LayerGoalFrame, "GoalFrame");
                SetLayerName(layersProp, LayerGoalTrigger, "GoalTrigger");
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // Configure 2D collision matrix: GoalTrigger ONLY collides with Ball
            for (int i = 0; i < 32; i++)
                Physics2D.IgnoreLayerCollision(LayerGoalTrigger, i, i != LayerBall);

            // Ensure core layers collide cleanly
            Physics2D.IgnoreLayerCollision(LayerPlayer, LayerGround, false);
            Physics2D.IgnoreLayerCollision(LayerPlayer, LayerGoalFrame, false);
            Physics2D.IgnoreLayerCollision(LayerPlayer, LayerPlayer, false);
            Physics2D.IgnoreLayerCollision(LayerPlayer, LayerBall, false);
            Physics2D.IgnoreLayerCollision(LayerBall, LayerGround, false);
            Physics2D.IgnoreLayerCollision(LayerBall, LayerGoalFrame, false);
            Physics2D.IgnoreLayerCollision(LayerBall, LayerGoalTrigger, false);
        }

        private static void SetLayerName(SerializedProperty layersProp, int index, string name)
        {
            if (layersProp != null && index < layersProp.arraySize)
                layersProp.GetArrayElementAtIndex(index).stringValue = name;
        }

        private static GameConfig CreateOrLoadGameConfig()
        {
            GameConfig existing = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (existing != null)
                return existing;

            GameConfig config = ScriptableObject.CreateInstance<GameConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            EditorUtility.SetDirty(config);
            return config;
        }

        private static PhysicsMaterial2D CreateOrLoadPhysicsMat(string name, float friction, float bounciness)
        {
            string path = $"{PhysicsFolder}/{name}.physicsMaterial2D";
            PhysicsMaterial2D mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
            if (mat == null)
            {
                mat = new PhysicsMaterial2D(name);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.friction = friction;
            mat.bounciness = bounciness;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Sprite CreateOrLoadSoftShadowSprite()
        {
            if (!File.Exists(ShadowTexPath))
            {
                const int size = 64;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
                float radius = size * 0.5f;

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dist = Vector2.Distance(new Vector2(x, y), center) / radius;
                        float alpha = Mathf.Clamp01(1f - dist * dist);
                        alpha *= alpha;
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                }
                tex.Apply();
                File.WriteAllBytes(ShadowTexPath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(ShadowTexPath, ImportAssetOptions.ForceUpdate);

                TextureImporter importer = AssetImporter.GetAtPath(ShadowTexPath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spritePixelsPerUnit = 64;
                    importer.alphaIsTransparency = true;
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(ShadowTexPath);
        }

        private static Dictionary<string, Sprite> LoadSpriteMap(string assetPath)
        {
            var dict = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            foreach (UnityEngine.Object obj in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (obj is Sprite sprite)
                    dict[sprite.name] = sprite;
            }
            return dict;
        }

        private static Sprite GetSprite(Dictionary<string, Sprite> map, string name)
        {
            if (map.TryGetValue(name, out Sprite sp))
                return sp;
            Debug.LogWarning($"[ProjectSetupBuilder] Missing sprite '{name}' in sprite sheet.");
            return null;
        }

        private static NetworkObject CreatePlayerPrefab(
            TeamSide team,
            string prefabPath,
            GameConfig config,
            PhysicsMaterial2D playerMat,
            Sprite shadowSprite)
        {
            string prefix = team == TeamSide.Blue ? "BluePlayer" : "RedPlayer";

            GameObject root = new GameObject(prefix);
            root.layer = LayerPlayer;

            var rb = root.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.mass = 2.0f;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.gravityScale = 1f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.None;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

            var col = root.AddComponent<CapsuleCollider2D>();
            col.direction = CapsuleDirection2D.Vertical;
            col.size = new Vector2(1.05f, ArenaBounds.PlayerHalfHeight * 2f);
            col.offset = Vector2.zero;
            col.sharedMaterial = playerMat;

            var nob = root.AddComponent<NetworkObject>();
            var controller = root.AddComponent<PlayerController>();
            controller.SetConfig(config);
            controller.SetGroundMask((1 << LayerGround) | (1 << LayerGoalFrame));

            // VisualRoot (smoothed by FishNet ChildTransformTickSmoother)
            GameObject visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(root.transform, false);
            controller.SetVisualRoot(visualRoot.transform);

            BuildPlayerVisualRig(team, controller, visualRoot.transform, shadowSprite);

            ConfigureNetworkObjectPrediction(nob, visualRoot.transform, ownerInterp: 1, spectatorInterp: 2, teleportThreshold: 3.5f);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved.GetComponent<NetworkObject>();
        }

        private static void BuildPlayerVisualRig(
            TeamSide team,
            PlayerController controller,
            Transform visualRoot,
            Sprite shadowSprite)
        {
            string prefix = team == TeamSide.Blue ? "BluePlayer" : "RedPlayer";
            string sheetPath = team == TeamSide.Blue
                ? "Assets/_Projects/Art/BluePlayer.png"
                : "Assets/_Projects/Art/RedPlayer.png";
            var sprites = LoadSpriteMap(sheetPath);
            int facingSign = team == TeamSide.Red ? -1 : 1;

            // Ground shadow directly beneath cleats (dynamically anchored to pitch floor during jumps)
            GameObject shadowGo = new GameObject("GroundShadow");
            shadowGo.transform.SetParent(visualRoot, false);
            shadowGo.transform.localPosition = new Vector3(0f, -ArenaBounds.PlayerHalfHeight + 0.03f, 0f);
            shadowGo.transform.localScale = new Vector3(1.42f, 0.28f, 1f);
            var shadowSr = shadowGo.AddComponent<SpriteRenderer>();
            shadowSr.sprite = shadowSprite;
            shadowSr.color = new Color(0f, 0f, 0f, 0.36f);
            shadowSr.sortingOrder = 2;

            // RigRoot anchored at exact ground contact line (-PlayerHalfHeight) so scaling & squash keep feet planted!
            // Visual height ~3.145 world units (+23% over previous 2.555u), preserving iconic oversized-head proportions.
            const float rigScale = 0.202f;
            GameObject rigRoot = new GameObject("RigRoot");
            rigRoot.transform.SetParent(visualRoot, false);
            rigRoot.transform.localPosition = new Vector3(0f, -ArenaBounds.PlayerHalfHeight, 0f);
            rigRoot.transform.localScale = new Vector3(facingSign * rigScale, rigScale, 1f);

            // SortingGroup keeps internal limb layers grouped cleanly with zero interleaving between opponents
            var sortingGroup = rigRoot.AddComponent<SortingGroup>();
            sortingGroup.sortingOrder = team == TeamSide.Blue ? 10 : 11;

            // BodyRoot at waist/pelvis height (4.90 rig units above ground contact y=0)
            GameObject bodyRoot = new GameObject("BodyRoot");
            bodyRoot.transform.SetParent(rigRoot.transform, false);
            bodyRoot.transform.localPosition = new Vector3(0f, 4.90f, 0f);

            // Strict back-to-front local sorting order inside SortingGroup:
            // 0: ArmBack -> 1: LegBack (lead/kicking) -> 2: LegFront (near/plant) -> 3: Torso -> 4: ArmFront -> 5: Head

            // Far/lead kicking leg (Leg_SideView) attached at right shorts hip socket; cleat studs touch y = 0.00
            Transform legBack = CreateRigLimb(bodyRoot.transform, "LegBackPivot",
                pivotLocalPos: new Vector3(0.76f, -0.68f, 0f),
                spriteOffset: new Vector3(0.97f, -1.80f, 0f),
                spriteScale: 0.82f,
                spriteRestRotZ: 0f,
                sprite: GetSprite(sprites, $"{prefix}_Leg_SideView"),
                sortingOrder: 1);

            // Near/plant leg (Leg_FrontView) attached at left shorts hip socket; cleat studs touch y = 0.00
            Transform legFront = CreateRigLimb(bodyRoot.transform, "LegFrontPivot",
                pivotLocalPos: new Vector3(-0.80f, -0.68f, 0f),
                spriteOffset: new Vector3(-0.28f, -1.81f, 0f),
                spriteScale: 0.74f,
                spriteRestRotZ: 0f,
                sprite: GetSprite(sprites, $"{prefix}_Leg_FrontView"),
                sortingOrder: 2);

            // Torso pivoted at waist/pelvis so forward/back leans carry shoulders & neck naturally with zero detachment
            Transform torso = CreateRigLimb(bodyRoot.transform, "TorsoPivot",
                pivotLocalPos: Vector3.zero,
                spriteOffset: new Vector3(0f, 1.08f, 0f),
                spriteScale: 0.80f,
                spriteRestRotZ: 0f,
                sprite: GetSprite(sprites, $"{prefix}_Torso"),
                sortingOrder: 3);

            // Far arm (Arm_Reaching) parented to TorsoPivot at far shoulder behind jersey
            Transform armBack = CreateRigLimb(torso, "ArmBackPivot",
                pivotLocalPos: new Vector3(0.95f, 2.26f, 0f),
                spriteOffset: new Vector3(0.55f, -1.16f, 0f),
                spriteScale: 0.58f,
                spriteRestRotZ: -6f,
                sprite: GetSprite(sprites, $"{prefix}_Arm_Reaching"),
                sortingOrder: 0);

            // Near arm (Arm_Bent) parented to TorsoPivot at open near shoulder socket in front of jersey
            Transform armFront = CreateRigLimb(torso, "ArmFrontPivot",
                pivotLocalPos: new Vector3(-1.22f, 2.30f, 0f),
                spriteOffset: new Vector3(-0.39f, -1.20f, 0f),
                spriteScale: 0.60f,
                spriteRestRotZ: 6f,
                sprite: GetSprite(sprites, $"{prefix}_Arm_Bent"),
                sortingOrder: 4);

            // Oversized Head parented to TorsoPivot at neck collar base, rendered cleanly above shoulders & torso
            Transform head = CreateRigLimb(torso, "HeadPivot",
                pivotLocalPos: new Vector3(0.04f, 2.98f, 0f),
                spriteOffset: new Vector3(0.22f, 3.40f, 0f),
                spriteScale: 1.02f,
                spriteRestRotZ: 0f,
                sprite: GetSprite(sprites, $"{prefix}_Head"),
                sortingOrder: 5);

            var animator = visualRoot.GetComponent<CharacterAnimator2D>();
            if (animator == null)
                animator = visualRoot.gameObject.AddComponent<CharacterAnimator2D>();

            animator.SetRigReferences(
                controller,
                rigRoot.transform,
                bodyRoot.transform,
                torso,
                head,
                armBack,
                armFront,
                legBack,
                legFront,
                shadowGo.transform,
                shadowSr,
                rigScale,
                facingSign);
        }

        private static Transform CreateRigLimb(
            Transform parent,
            string pivotName,
            Vector3 pivotLocalPos,
            Vector3 spriteOffset,
            float spriteScale,
            float spriteRestRotZ,
            Sprite sprite,
            int sortingOrder)
        {
            GameObject pivot = new GameObject(pivotName);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = pivotLocalPos;

            GameObject spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(pivot.transform, false);
            spriteGo.transform.localPosition = spriteOffset;
            spriteGo.transform.localRotation = Quaternion.Euler(0f, 0f, spriteRestRotZ);
            spriteGo.transform.localScale = new Vector3(spriteScale, spriteScale, 1f);

            var sr = spriteGo.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            return pivot.transform;
        }

        private static NetworkObject CreateBallPrefab(
            string prefabPath,
            GameConfig config,
            PhysicsMaterial2D ballMat,
            Sprite shadowSprite)
        {
            Sprite ballSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Projects/Art/Ball.png");
            var effectSprites = LoadSpriteMap("Assets/_Projects/Art/Effect.png");
            Sprite flameBlue = GetSprite(effectSprites, "Effect_Flame_Blue");

            GameObject root = new GameObject("Football");
            root.layer = LayerBall;

            var rb = root.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.mass = 0.65f;
            rb.linearDamping = config.BallLinearDamping;
            rb.angularDamping = config.BallAngularDamping;
            rb.gravityScale = config.BallGravityScale;
            rb.interpolation = RigidbodyInterpolation2D.None;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

            var col = root.AddComponent<CircleCollider2D>();
            col.radius = ArenaBounds.BallRadius;
            col.sharedMaterial = ballMat;

            var nob = root.AddComponent<NetworkObject>();
            var controller = root.AddComponent<BallController>();
            controller.SetConfig(config);

            // VisualRoot (smoothed by FishNet ChildTransformTickSmoother)
            GameObject visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(root.transform, false);
            controller.SetVisualRoot(visualRoot.transform);

            const float ballScale = 0.088f;
            GameObject spriteGo = new GameObject("BallSprite");
            spriteGo.transform.SetParent(visualRoot.transform, false);
            spriteGo.transform.localScale = Vector3.one * ballScale;
            var ballSr = spriteGo.AddComponent<SpriteRenderer>();
            ballSr.sprite = ballSprite;
            ballSr.sortingOrder = 18;

            GameObject flameGo = new GameObject("FlameTrail");
            flameGo.transform.SetParent(visualRoot.transform, false);
            var flameSr = flameGo.AddComponent<SpriteRenderer>();
            flameSr.sprite = flameBlue;
            flameSr.color = new Color(1f, 1f, 1f, 0f);
            flameSr.sortingOrder = 17;

            GameObject shadowGo = new GameObject("GroundShadow");
            shadowGo.transform.SetParent(visualRoot.transform, false);
            var shadowSr = shadowGo.AddComponent<SpriteRenderer>();
            shadowSr.sprite = shadowSprite;
            shadowSr.color = new Color(0f, 0f, 0f, 0.34f);
            shadowSr.sortingOrder = 2;

            var ballVisual = visualRoot.AddComponent<BallVisualController>();
            ballVisual.SetReferences(controller, spriteGo.transform, flameSr, flameGo.transform, shadowGo.transform, shadowSr, ballScale);

            ConfigureNetworkObjectPrediction(nob, visualRoot.transform, ownerInterp: 1, spectatorInterp: 1, teleportThreshold: 3.5f);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved.GetComponent<NetworkObject>();
        }

        private static void ConfigureNetworkObjectPrediction(
            NetworkObject nob,
            Transform graphicalObject,
            int ownerInterp,
            int spectatorInterp,
            float teleportThreshold)
        {
            SerializedObject so = new SerializedObject(nob);
            SetBool(so, "_enablePrediction", true);
            SetEnum(so, "_predictionType", 2); // PredictionType.Rigidbody2D
            SetObject(so, "_graphicalObject", graphicalObject);
            SetBool(so, "_detachGraphicalObject", false);
            SetBool(so, "_enableStateForwarding", true);
            SetInt(so, "_ownerInterpolation", ownerInterp);
            SetInt(so, "_spectatorInterpolation", spectatorInterp);
            SetEnum(so, "_adaptiveInterpolation", 1); // AdaptiveInterpolationType.Low
            SetBool(so, "_enableTeleport", true);
            SetFloat(so, "_teleportThreshold", teleportThreshold);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static DefaultPrefabObjects RegisterNetworkPrefabs(params NetworkObject[] prefabs)
        {
            DefaultPrefabObjects dpo = AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>("Assets/DefaultPrefabObjects.asset");
            if (dpo == null)
            {
                dpo = ScriptableObject.CreateInstance<DefaultPrefabObjects>();
                AssetDatabase.CreateAsset(dpo, "Assets/DefaultPrefabObjects.asset");
            }

            foreach (NetworkObject nob in prefabs)
            {
                if (nob != null)
                    dpo.AddObject(nob, checkForDuplicates: true);
            }

            EditorUtility.SetDirty(dpo);
            return dpo;
        }

        private static void BuildGameScene(
            GameConfig config,
            DefaultPrefabObjects defaultPrefabs,
            NetworkObject bluePrefab,
            NetworkObject redPrefab,
            NetworkObject ballPrefab,
            PhysicsMaterial2D pitchMat,
            PhysicsMaterial2D goalFrameMat)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Main Camera
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.backgroundColor = new Color(0.11f, 0.24f, 0.42f, 1f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            var camFeedback = camGo.AddComponent<CameraFeedbackController>();
            camFeedback.SetConfig(config);

            // 2. FishNet NetworkManager + Tugboat + TimeManager + PredictionManager + SessionController
            GameObject nmGo = new GameObject("NetworkManager");
            var networkManager = nmGo.AddComponent<NetworkManager>();
            var tugboat = nmGo.AddComponent<Tugboat>();
            var timeManager = nmGo.AddComponent<TimeManager>();
            var predictionManager = nmGo.AddComponent<PredictionManager>();
            var sessionController = nmGo.AddComponent<NetworkSessionController>();
            nmGo.AddComponent<AutoTestDriver>();

            SerializedObject nmSo = new SerializedObject(networkManager);
            SetObject(nmSo, "_spawnablePrefabs", defaultPrefabs);
            SetBool(nmSo, "_runInBackground", true);
            SetBool(nmSo, "_dontDestroyOnLoad", false);
            nmSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject tmSo = new SerializedObject(timeManager);
            SetInt(tmSo, "_tickRate", 60);
            SetEnum(tmSo, "_physicsMode", (int)PhysicsMode.TimeManager);
            tmSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject pmSo = new SerializedObject(predictionManager);
            SetInt(pmSo, "_stateInterpolation", 1);
            SetBool(pmSo, "_createLocalStates", true);
            pmSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject tugSo = new SerializedObject(tugboat);
            SetInt(tugSo, "_port", 7770);
            SetInt(tugSo, "_maximumClients", 4);
            SetString(tugSo, "_clientAddress", "127.0.0.1");
            tugSo.ApplyModifiedPropertiesWithoutUndo();

            sessionController.SetReferences(networkManager, tugboat);

            // 3. Authoritative MatchNetworkManager (Scene NetworkObject)
            GameObject matchGo = new GameObject("MatchNetworkManager");
            matchGo.AddComponent<NetworkObject>();
            var matchManager = matchGo.AddComponent<MatchNetworkManager>();
            matchManager.SetReferences(config, bluePrefab, redPrefab, ballPrefab);

            // 4. Local Systems (Input, Audio, VFX)
            GameObject systemsGo = new GameObject("LocalSystems");
            systemsGo.AddComponent<InputCollector>();

            AudioManager audioMgr = systemsGo.AddComponent<AudioManager>();
            audioMgr.SetClips(
                LoadClip("Kick"),
                LoadClip("BallBounce"),
                LoadClip("Jump"),
                LoadClip("Landing"),
                LoadClip("Goal"),
                LoadClip("Countdown"),
                LoadClip("Whistle"),
                LoadClip("Victory"),
                LoadClip("ButtonClick"));

            var effectSprites = LoadSpriteMap("Assets/_Projects/Art/Effect.png");
            VfxManager vfxMgr = systemsGo.AddComponent<VfxManager>();
            vfxMgr.SetSprites(
                GetSprite(effectSprites, "Effect_Impact_Starburst"),
                GetSprite(effectSprites, "Effect_Impact_Ring"),
                GetSprite(effectSprites, "Effect_Speed_Smoke"),
                GetSprite(effectSprites, "Effect_Landing_Dust"),
                GetSprite(effectSprites, "Effect_Flame_Blue"),
                GetSprite(effectSprites, "Effect_Flame_Orange"),
                GetSprite(effectSprites, "Effect_Confetti"),
                GetSprite(effectSprites, "Effect_Star_Shower"),
                GetSprite(effectSprites, "Effect_Kick_Swoosh"));

            // 5. Stadium & Arena Colliders
            BuildStadium(pitchMat, goalFrameMat);

            // 6. EventSystem (New Input System)
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // 7. Mobile-Grade UI Canvas
            BuildUI();

            EditorSceneManager.SaveScene(scene, ScenePath);

            // Ensure FishNet generates a valid non-zero SceneId for scene NetworkObjects (MatchNetworkManager)
            var createSceneIdMethod = typeof(NetworkObject).GetMethod(
                "CreateSceneId",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic,
                null,
                new[] { typeof(Scene), typeof(bool), typeof(int).MakeByRefType(), typeof(int).MakeByRefType() },
                null);
            if (createSceneIdMethod != null)
            {
                object[] invokeArgs = { scene, true, 0, 0 };
                createSceneIdMethod.Invoke(null, invokeArgs);
                Debug.Log($"[ProjectSetupBuilder] FishNet SceneIds rebuilt: found={invokeArgs[3]}, changed={invokeArgs[2]}");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[ProjectSetupBuilder] Saved scene: {ScenePath}");
        }

        private static AudioClip LoadClip(string name)
        {
            string path = $"Assets/_Projects/Audio/SFX/{name}.wav";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null)
                Debug.LogWarning($"[ProjectSetupBuilder] Missing audio clip at {path}");
            return clip;
        }

        private static void BuildStadium(PhysicsMaterial2D pitchMat, PhysicsMaterial2D goalFrameMat)
        {
            GameObject stadiumRoot = new GameObject("Stadium");

            // Background stadium image (2720x1530 at 100 PPU -> 27.2 x 15.3; scale 0.75 covers 19.2 x 10.8 with shake bleed)
            Sprite bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Projects/Art/Background.jpeg");
            GameObject bgGo = new GameObject("Background");
            bgGo.transform.SetParent(stadiumRoot.transform, false);
            bgGo.transform.position = new Vector3(0f, 0f, 5f);
            bgGo.transform.localScale = Vector3.one * 0.76f;
            var bgSr = bgGo.AddComponent<SpriteRenderer>();
            bgSr.sprite = bgSprite;
            bgSr.sortingOrder = -20;

            // Pitch Floor Collider (top edge exactly at ArenaBounds.PitchFloorY = -3.85)
            CreateBoxBoundary(stadiumRoot.transform, "PitchFloor",
                new Vector2(0f, ArenaBounds.PitchFloorY - 0.5f), new Vector2(22f, 1.0f),
                LayerGround, pitchMat);

            // Ceiling Collider
            CreateBoxBoundary(stadiumRoot.transform, "Ceiling",
                new Vector2(0f, ArenaBounds.CeilingY + 0.5f), new Vector2(22f, 1.0f),
                LayerGoalFrame, goalFrameMat);

            // Left & Right Arena Outer Walls
            CreateBoxBoundary(stadiumRoot.transform, "LeftOuterWall",
                new Vector2(ArenaBounds.LeftWallX - 0.5f, 0.5f), new Vector2(1.0f, 12f),
                LayerGoalFrame, goalFrameMat);

            CreateBoxBoundary(stadiumRoot.transform, "RightOuterWall",
                new Vector2(ArenaBounds.RightWallX + 0.5f, 0.5f), new Vector2(1.0f, 12f),
                LayerGoalFrame, goalFrameMat);

            // Goals
            Sprite goalSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Projects/Art/goal.png");
            BuildGoal(stadiumRoot.transform, "LeftGoal_Blue", TeamSide.Blue, goalSprite, goalFrameMat);
            BuildGoal(stadiumRoot.transform, "RightGoal_Red", TeamSide.Red, goalSprite, goalFrameMat);
        }

        private static void BuildGoal(
            Transform parent,
            string name,
            TeamSide defendingTeam,
            Sprite goalSprite,
            PhysicsMaterial2D goalFrameMat)
        {
            bool isLeft = defendingTeam == TeamSide.Blue;
            float sign = isLeft ? -1f : 1f;

            GameObject goalRoot = new GameObject(name);
            goalRoot.transform.SetParent(parent, false);

            // Visual Goal Sprite (goal.png is 2048x2048 = 20.48 units; opening height ~16.5 units -> scale 0.215 => ~3.55 units tall)
            GameObject visualGo = new GameObject("GoalSprite");
            visualGo.transform.SetParent(goalRoot.transform, false);
            float goalCenterX = sign * 8.42f;
            float goalCenterY = -2.12f;
            visualGo.transform.position = new Vector3(goalCenterX, goalCenterY, 0f);
            visualGo.transform.localScale = new Vector3(isLeft ? 0.205f : -0.205f, 0.215f, 1f);
            var sr = visualGo.AddComponent<SpriteRenderer>();
            sr.sprite = goalSprite;
            sr.sortingOrder = 20; // Renders in front of ball when ball enters net!

            // Crossbar solid collider (bouncy!)
            CreateBoxBoundary(goalRoot.transform, "Crossbar",
                new Vector2(sign * 7.62f, ArenaBounds.GoalCrossbarY + 0.14f), new Vector2(0.32f, 0.28f),
                LayerGoalFrame, goalFrameMat);

            // Angled Goal Roof so ball smoothly rolls back onto the field instead of resting on top of the goal
            GameObject roofGo = CreateBoxBoundary(goalRoot.transform, "GoalTopRoof",
                new Vector2(sign * 8.40f, ArenaBounds.GoalCrossbarY + 0.36f), new Vector2(1.75f, 0.22f),
                LayerGoalFrame, goalFrameMat);
            roofGo.transform.rotation = Quaternion.Euler(0f, 0f, isLeft ? -14f : 14f);

            // Back Net inner wall
            CreateBoxBoundary(goalRoot.transform, "BackNet",
                new Vector2(sign * 9.05f, -2.20f), new Vector2(0.25f, 3.30f),
                LayerGoalFrame, goalFrameMat);

            // Authoritative Goal Trigger Zone inside the net
            GameObject triggerGo = new GameObject("GoalTrigger");
            triggerGo.layer = LayerGoalTrigger;
            triggerGo.transform.SetParent(goalRoot.transform, false);
            triggerGo.transform.position = new Vector3(sign * 8.45f, -2.28f, 0f);
            var trigCol = triggerGo.AddComponent<BoxCollider2D>();
            trigCol.isTrigger = true;
            trigCol.size = new Vector2(1.05f, 3.00f);
            var goalTrigger = triggerGo.AddComponent<GoalTrigger>();
            goalTrigger.SetDefendingTeam(defendingTeam);
        }

        private static GameObject CreateBoxBoundary(
            Transform parent,
            string name,
            Vector2 position,
            Vector2 size,
            int layer,
            PhysicsMaterial2D mat)
        {
            GameObject go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(position.x, position.y, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = size;
            col.sharedMaterial = mat;
            return go;
        }

        private static void BuildUI()
        {
            var uiSprites = LoadSpriteMap("Assets/_Projects/Art/UI.png");
            var blueSprites = LoadSpriteMap("Assets/_Projects/Art/BluePlayer.png");
            var redSprites = LoadSpriteMap("Assets/_Projects/Art/RedPlayer.png");
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject canvasGo = new GameObject("GameCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            var uiManager = canvasGo.AddComponent<UIManager>();

            // Build all 4 UI modules
            MainMenuUI mainMenu = BuildMainMenuUI(canvasGo.transform, uiSprites, font);
            GameplayHudUI hud = BuildGameplayHudUI(canvasGo.transform, uiSprites, blueSprites, redSprites, font);
            MobileControlsUI mobileControls = BuildMobileControlsUI(canvasGo.transform, uiSprites);
            MatchResultsUI results = BuildMatchResultsUI(canvasGo.transform, uiSprites, font);

            uiManager.SetReferences(mainMenu, hud, results, mobileControls);
        }

        private static MainMenuUI BuildMainMenuUI(Transform canvasRoot, Dictionary<string, Sprite> ui, Font font)
        {
            GameObject panel = CreateFullScreenPanel(canvasRoot, "MainMenuPanel", new Color(0.03f, 0.08f, 0.16f, 0.72f));
            var comp = panel.AddComponent<MainMenuUI>();

            // Gold Title Banner
            GameObject banner = CreateImage(panel.transform, "TitleBanner", GetSprite(ui, "UI_Banner_Gold"),
                new Vector2(0.5f, 0.84f), new Vector2(0.5f, 0.84f), Vector2.zero, new Vector2(920f, 220f));
            CreateStyledText(banner.transform, "TitleText", "HEAD BALL ARENA", font, 58, Color.white,
                Vector2.zero, new Vector2(820f, 110f), new Vector2(0f, 18f));

            // Center Card
            GameObject card = CreateImage(panel.transform, "ConnectCard", GetSprite(ui, "UI_Panel_Header"),
                new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.44f), Vector2.zero, new Vector2(680f, 590f));
            CreateStyledText(card.transform, "CardHeader", "MULTIPLAYER MATCH", font, 30, new Color(0.92f, 0.96f, 1f, 1f),
                new Vector2(0f, 245f), new Vector2(540f, 60f));

            // Server IP Label & Input
            CreateStyledText(card.transform, "IpLabel", "SERVER IP ADDRESS", font, 22, new Color(0.76f, 0.88f, 1f, 1f),
                new Vector2(0f, 160f), new Vector2(520f, 36f));
            InputField ipInput = CreateInputField(card.transform, "IpInputField", "127.0.0.1", "Enter IP...", font,
                new Vector2(0f, 112f), new Vector2(490f, 62f), InputField.ContentType.Standard);

            // Port Label & Input
            CreateStyledText(card.transform, "PortLabel", "SERVER PORT", font, 22, new Color(0.76f, 0.88f, 1f, 1f),
                new Vector2(0f, 44f), new Vector2(520f, 36f));
            InputField portInput = CreateInputField(card.transform, "PortInputField", "7770", "7770", font,
                new Vector2(0f, -4f), new Vector2(490f, 62f), InputField.ContentType.IntegerNumber);

            // Connect Button (Green)
            Button connectBtn = CreateSpriteButton(card.transform, "ConnectButton", GetSprite(ui, "UI_Button_Green"),
                "CONNECT", font, 34, new Vector2(0f, -104f), new Vector2(420f, 96f), out _);

            // Host Quick-Test Button (Blue)
            Button hostBtn = CreateSpriteButton(card.transform, "HostButton", GetSprite(ui, "UI_Button_Blue"),
                "HOST LOCAL", font, 26, new Vector2(0f, -200f), new Vector2(310f, 74f), out _);

            // Status Text
            Text statusText = CreateStyledText(card.transform, "StatusText", "Ready to connect", font, 22,
                new Color(1f, 0.90f, 0.42f, 1f), new Vector2(0f, -262f), new Vector2(580f, 42f));

            // Controls hint bar at bottom
            CreateStyledText(panel.transform, "ControlsHint",
                "KEYBOARD: A/D or Arrows = Move   |   W / Up = Jump   |   Space / J / K = Kick   |   Touch buttons supported",
                font, 22, new Color(0.88f, 0.93f, 1f, 0.92f),
                new Vector2(0f, -485f), new Vector2(1500f, 44f));

            comp.SetReferences(panel, ipInput, portInput, connectBtn, hostBtn, statusText);
            return comp;
        }

        private static GameplayHudUI BuildGameplayHudUI(
            Transform canvasRoot,
            Dictionary<string, Sprite> ui,
            Dictionary<string, Sprite> blueSprites,
            Dictionary<string, Sprite> redSprites,
            Font font)
        {
            GameObject panel = CreateFullScreenPanel(canvasRoot, "GameplayHudPanel", Color.clear);
            panel.GetComponent<Image>().raycastTarget = false;
            var comp = panel.AddComponent<GameplayHudUI>();

            // Top Center Scoreboard Timer
            GameObject timerBar = CreateImage(panel.transform, "TimerBar", GetSprite(ui, "UI_Scoreboard_Timer"),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(360f, 145f));
            Text timerText = CreateStyledText(timerBar.transform, "TimerText", "01:30", font, 44, Color.white,
                new Vector2(0f, -10f), new Vector2(260f, 70f));

            // Top Left Blue Player Bar
            GameObject blueBar = CreateImage(panel.transform, "BluePlayerBar", GetSprite(ui, "UI_PlayerBar_Blue"),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-430f, -88f), new Vector2(420f, 145f));
            GameObject bluePortrait = CreateImage(blueBar.transform, "BluePortrait", GetSprite(blueSprites, "BluePlayer_Head"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-132f, 4f), new Vector2(102f, 118f));
            bluePortrait.GetComponent<Image>().preserveAspect = true;
            CreateStyledText(blueBar.transform, "BlueLabel", "BLUE", font, 24, new Color(0.75f, 0.92f, 1f, 1f),
                new Vector2(16f, 24f), new Vector2(180f, 36f));
            Text blueScoreText = CreateStyledText(blueBar.transform, "BlueScoreText", "0", font, 54, Color.white,
                new Vector2(16f, -18f), new Vector2(160f, 68f));

            // Top Right Red Player Bar
            GameObject redBar = CreateImage(panel.transform, "RedPlayerBar", GetSprite(ui, "UI_PlayerBar_Red"),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(430f, -88f), new Vector2(420f, 145f));
            GameObject redPortrait = CreateImage(redBar.transform, "RedPortrait", GetSprite(redSprites, "RedPlayer_Head"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(132f, 4f), new Vector2(102f, 118f));
            redPortrait.GetComponent<Image>().preserveAspect = true;
            redPortrait.transform.localScale = new Vector3(-1f, 1f, 1f); // Face center
            CreateStyledText(redBar.transform, "RedLabel", "RED", font, 24, new Color(1f, 0.80f, 0.78f, 1f),
                new Vector2(-16f, 24f), new Vector2(180f, 36f));
            Text redScoreText = CreateStyledText(redBar.transform, "RedScoreText", "0", font, 54, Color.white,
                new Vector2(-16f, -18f), new Vector2(160f, 68f));

            // Top-Right Disconnect / Menu Button
            Button menuBtn = CreateSpriteButton(panel.transform, "DisconnectButton", GetSprite(ui, "UI_Pause"),
                "", font, 24, Vector2.zero, new Vector2(96f, 96f), out _);
            RectTransform menuRt = menuBtn.GetComponent<RectTransform>();
            menuRt.anchorMin = new Vector2(1f, 1f);
            menuRt.anchorMax = new Vector2(1f, 1f);
            menuRt.anchoredPosition = new Vector2(-72f, -72f);

            // Top-Left Team Badge & Ping Display
            Text teamBadge = CreateStyledText(panel.transform, "TeamBadgeText", "YOU: BLUE", font, 24,
                new Color(0.45f, 0.82f, 1f, 1f), Vector2.zero, new Vector2(240f, 36f));
            RectTransform tbRt = teamBadge.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0f, 1f);
            tbRt.anchorMax = new Vector2(0f, 1f);
            tbRt.anchoredPosition = new Vector2(145f, -46f);
            teamBadge.alignment = TextAnchor.MiddleLeft;

            Text pingText = CreateStyledText(panel.transform, "PingText", "PING: 0 ms", font, 22,
                new Color(0.90f, 0.95f, 1f, 0.90f), Vector2.zero, new Vector2(240f, 32f));
            RectTransform pingRt = pingText.GetComponent<RectTransform>();
            pingRt.anchorMin = new Vector2(0f, 1f);
            pingRt.anchorMax = new Vector2(0f, 1f);
            pingRt.anchoredPosition = new Vector2(145f, -80f);
            pingText.alignment = TextAnchor.MiddleLeft;

            // Status Banner (e.g., WAITING FOR OPPONENT 1/2)
            Text statusBanner = CreateStyledText(panel.transform, "StatusBannerText", "WAITING FOR OPPONENT (1/2)", font, 32,
                new Color(1f, 0.92f, 0.35f, 1f), Vector2.zero, new Vector2(900f, 56f));
            RectTransform sbRt = statusBanner.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(0.5f, 1f);
            sbRt.anchorMax = new Vector2(0.5f, 1f);
            sbRt.anchoredPosition = new Vector2(0f, -195f);

            // Center Countdown Text (3, 2, 1, GO!)
            Text countdownText = CreateStyledText(panel.transform, "CountdownText", "3", font, 148,
                new Color(1f, 0.88f, 0.25f, 1f), new Vector2(0f, 40f), new Vector2(480f, 220f));
            countdownText.gameObject.SetActive(false);

            // Center Goal Celebration Banner
            GameObject goalBannerRoot = CreateImage(panel.transform, "GoalBanner", GetSprite(ui, "UI_Banner_Gold"),
                new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(880f, 220f));
            Text goalBannerText = CreateStyledText(goalBannerRoot.transform, "GoalBannerText", "GOAL!", font, 56,
                Color.white, new Vector2(0f, 18f), new Vector2(780f, 110f));
            goalBannerRoot.SetActive(false);

            comp.SetReferences(panel, blueScoreText, redScoreText, timerText, countdownText,
                goalBannerRoot, goalBannerText, statusBanner, pingText, teamBadge, menuBtn);

            panel.SetActive(false);
            return comp;
        }

        private static MobileControlsUI BuildMobileControlsUI(Transform canvasRoot, Dictionary<string, Sprite> ui)
        {
            GameObject panel = CreateFullScreenPanel(canvasRoot, "MobileControlsPanel", Color.clear);
            panel.GetComponent<Image>().raycastTarget = false;
            var comp = panel.AddComponent<MobileControlsUI>();

            MobileHoldButton leftBtn = CreateMobileControl(panel.transform, "MoveLeftButton", GetSprite(ui, "UI_MoveLeft"),
                new Vector2(0f, 0f), new Vector2(130f, 118f), new Vector2(165f, 145f));

            MobileHoldButton rightBtn = CreateMobileControl(panel.transform, "MoveRightButton", GetSprite(ui, "UI_MoveRight"),
                new Vector2(0f, 0f), new Vector2(325f, 118f), new Vector2(165f, 145f));

            MobileHoldButton jumpBtn = CreateMobileControl(panel.transform, "JumpButton", GetSprite(ui, "UI_Jump"),
                new Vector2(1f, 0f), new Vector2(-325f, 118f), new Vector2(160f, 160f));

            MobileHoldButton kickBtn = CreateMobileControl(panel.transform, "KickButton", GetSprite(ui, "UI_Kick"),
                new Vector2(1f, 0f), new Vector2(-130f, 128f), new Vector2(180f, 180f));

            comp.SetReferences(panel, leftBtn, rightBtn, jumpBtn, kickBtn);
            panel.SetActive(false);
            return comp;
        }

        private static MatchResultsUI BuildMatchResultsUI(Transform canvasRoot, Dictionary<string, Sprite> ui, Font font)
        {
            GameObject panel = CreateFullScreenPanel(canvasRoot, "MatchResultsPanel", new Color(0.02f, 0.05f, 0.12f, 0.78f));
            var comp = panel.AddComponent<MatchResultsUI>();

            GameObject modal = CreateImage(panel.transform, "ResultsCard", GetSprite(ui, "UI_Panel_Header"),
                new Vector2(0.5f, 0.48f), new Vector2(0.5f, 0.48f), Vector2.zero, new Vector2(720f, 580f));

            GameObject banner = CreateImage(panel.transform, "ResultBanner", GetSprite(ui, "UI_Banner_Gold"),
                new Vector2(0.5f, 0.79f), new Vector2(0.5f, 0.79f), Vector2.zero, new Vector2(820f, 200f));
            Text resultTitle = CreateStyledText(banner.transform, "ResultTitleText", "VICTORY!", font, 62,
                Color.white, new Vector2(0f, 16f), new Vector2(700f, 100f));

            Text winnerSubtitle = CreateStyledText(modal.transform, "WinnerSubtitleText", "BLUE PLAYER WINS!", font, 30,
                new Color(0.88f, 0.94f, 1f, 1f), new Vector2(0f, 110f), new Vector2(620f, 54f));

            Text finalScore = CreateStyledText(modal.transform, "FinalScoreText", "BLUE  0  -  0  RED", font, 52,
                new Color(1f, 0.92f, 0.38f, 1f), new Vector2(0f, 24f), new Vector2(640f, 84f));

            Button rematchBtn = CreateSpriteButton(modal.transform, "RematchButton", GetSprite(ui, "UI_Button_Green"),
                "REMATCH", font, 32, new Vector2(0f, -92f), new Vector2(420f, 98f), out Text rematchBtnText);

            Button menuBtn = CreateSpriteButton(modal.transform, "ReturnMenuButton", GetSprite(ui, "UI_Button_Red"),
                "MAIN MENU", font, 28, new Vector2(0f, -206f), new Vector2(360f, 86f), out _);

            comp.SetReferences(panel, resultTitle, winnerSubtitle, finalScore, rematchBtn, rematchBtnText, menuBtn);
            panel.SetActive(false);
            return comp;
        }

        private static MobileHoldButton CreateMobileControl(
            Transform parent,
            string name,
            Sprite sprite,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size)
        {
            GameObject go = CreateImage(parent, name, sprite, anchor, anchor, anchoredPos, size);
            Image img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.color = new Color(1f, 1f, 1f, 0.88f);
            return go.AddComponent<MobileHoldButton>();
        }

        private static GameObject CreateFullScreenPanel(Transform parent, string name, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = color;
            return go;
        }

        private static GameObject CreateImage(
            Transform parent,
            string name,
            Sprite sprite,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPos,
            Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = false;
            return go;
        }

        private static Text CreateStyledText(
            Transform parent,
            string name,
            string content,
            Font font,
            int fontSize,
            Color color,
            Vector2 anchoredPos,
            Vector2 size,
            Vector2? extraOffset = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos + (extraOffset ?? Vector2.zero);
            rt.sizeDelta = size;

            Text text = go.GetComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
            shadow.effectDistance = new Vector2(0f, -4f);

            return text;
        }

        private static InputField CreateInputField(
            Transform parent,
            string name,
            string defaultText,
            string placeholder,
            Font font,
            Vector2 anchoredPos,
            Vector2 size,
            InputField.ContentType contentType)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image bg = go.GetComponent<Image>();
            bg.color = new Color(0.06f, 0.12f, 0.22f, 0.96f);

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.35f, 0.65f, 0.95f, 0.75f);
            outline.effectDistance = new Vector2(2f, -2f);

            GameObject textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(go.transform, false);
            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(18f, 6f);
            textRt.offsetMax = new Vector2(-18f, -6f);
            Text textComp = textGo.GetComponent<Text>();
            textComp.font = font;
            textComp.fontSize = 30;
            textComp.fontStyle = FontStyle.Bold;
            textComp.alignment = TextAnchor.MiddleCenter;
            textComp.color = Color.white;
            textComp.supportRichText = false;

            GameObject phGo = new GameObject("Placeholder", typeof(RectTransform), typeof(Text));
            phGo.transform.SetParent(go.transform, false);
            RectTransform phRt = phGo.GetComponent<RectTransform>();
            phRt.anchorMin = Vector2.zero;
            phRt.anchorMax = Vector2.one;
            phRt.offsetMin = new Vector2(18f, 6f);
            phRt.offsetMax = new Vector2(-18f, -6f);
            Text phComp = phGo.GetComponent<Text>();
            phComp.font = font;
            phComp.fontSize = 26;
            phComp.fontStyle = FontStyle.Italic;
            phComp.alignment = TextAnchor.MiddleCenter;
            phComp.color = new Color(0.55f, 0.65f, 0.78f, 0.7f);
            phComp.text = placeholder;

            InputField input = go.GetComponent<InputField>();
            input.textComponent = textComp;
            input.placeholder = phComp;
            input.contentType = contentType;
            input.text = defaultText;
            return input;
        }

        private static Button CreateSpriteButton(
            Transform parent,
            string name,
            Sprite sprite,
            string label,
            Font font,
            int fontSize,
            Vector2 anchoredPos,
            Vector2 size,
            out Text labelText)
        {
            GameObject go = CreateImage(parent, name, sprite, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPos, size);
            Image img = go.GetComponent<Image>();
            img.preserveAspect = true;
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            ColorBlock colors = btn.colors;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.75f);
            btn.colors = colors;

            labelText = null;
            if (!string.IsNullOrEmpty(label))
            {
                labelText = CreateStyledText(go.transform, "Label", label, font, fontSize, Color.white,
                    Vector2.zero, size);
            }
            return btn;
        }

        private static void ConfigureEditorBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
        }

        private static void SetBool(SerializedObject so, string prop, bool value)
        {
            SerializedProperty p = so.FindProperty(prop);
            if (p != null) p.boolValue = value;
        }

        private static void SetInt(SerializedObject so, string prop, int value)
        {
            SerializedProperty p = so.FindProperty(prop);
            if (p != null) p.intValue = value;
        }

        private static void SetFloat(SerializedObject so, string prop, float value)
        {
            SerializedProperty p = so.FindProperty(prop);
            if (p != null) p.floatValue = value;
        }

        private static void SetString(SerializedObject so, string prop, string value)
        {
            SerializedProperty p = so.FindProperty(prop);
            if (p != null) p.stringValue = value;
        }

        private static void SetEnum(SerializedObject so, string prop, int value)
        {
            SerializedProperty p = so.FindProperty(prop);
            if (p != null) p.enumValueIndex = value;
        }

        private static void SetObject(SerializedObject so, string prop, UnityEngine.Object value)
        {
            SerializedProperty p = so.FindProperty(prop);
            if (p != null) p.objectReferenceValue = value;
        }
    }
}
