using FishNet.Managing;
using FishNet.Managing.Client;
using FishNet.Managing.Object;
using FishNet.Managing.Predicting;
using FishNet.Managing.Server;
using FishNet.Managing.Timing;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting.Tugboat;
using HeadBall.Networking;
using HeadBall.Presentation;
using HeadBall.Simulation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeadBall.Editor
{
    /// <summary>Builds the network, character, ball and goal prefabs.</summary>
    internal static class PrefabBuilder
    {
        // Sheet pixels -> world units for body and (deliberately oversized) head.
        private const float BodyPixel = 0.0011f;
        private const float HeadPixel = 0.0015f;
        private const float GoalScale = 0.19f;

        public static NetworkPlayer BuildNetworkPlayer()
        {
            var root = new GameObject("NetworkPlayer");
            var networkObject = root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkPlayer>();
            networkObject.Set("_enablePrediction", true);
            // The opponent is part of the world snapshot, so forwarding inputs to other clients is not needed.
            networkObject.Set("_enableStateForwarding", false);
            return Save(root, "NetworkPlayer").GetComponent<NetworkPlayer>();
        }

        public static void BuildNetworkManager(NetworkPlayer playerPrefab)
        {
            var prefabs = ContentPaths.LoadOrCreate<SinglePrefabObjects>(ContentPaths.Settings + "/NetworkPrefabs.asset");
            prefabs.Clear();
            prefabs.AddObject(playerPrefab.GetComponent<NetworkObject>(), true);
            EditorUtility.SetDirty(prefabs);

            var root = new GameObject("NetworkManager");
            // Created inactive components are configured before FishNet ever initializes them.
            root.SetActive(false);
            var tugboat = root.AddComponent<Tugboat>();
            tugboat.Set("_port", (int)LaunchOptions.DefaultPort);
            // More than two, so that an extra client can be told that the match is full.
            tugboat.Set("_maximumClients", 8);
            tugboat.Set("_clientAddress", LaunchOptions.DefaultAddress);

            root.AddComponent<TransportManager>().Transport = tugboat;
            root.AddComponent<TimeManager>()
                .Set("_tickRate", GameplaySettings.TickRate)
                .Set("_physicsMode", PhysicsMode.Disabled);
            root.AddComponent<PredictionManager>()
                // Snapshots a client holds back before applying them. The server scene overrides this, see SceneBuilder.
                .Set("_stateInterpolation", 1)
                .Set("_stateOrder", ReplicateStateOrder.Inserted)
                .Set("_createLocalStates", false)
                .Set("_dropExcessiveReplicates", false);
            root.AddComponent<ServerManager>()
                .Set("_startOnHeadless", false)
                .Set("_changeFrameRate", false);
            root.AddComponent<ClientManager>().Set("_changeFrameRate", false);

            var manager = root.AddComponent<NetworkManager>();
            manager.SpawnablePrefabs = prefabs;
            manager.Set("_refreshDefaultPrefabs", false);
            manager.Set("_runInBackground", true);
            manager.Set("_dontDestroyOnLoad", false);
            root.SetActive(true);
            Save(root, "NetworkManager");
        }

        public static void BuildCharacter(TeamSide side, GameplaySettings settings)
        {
            string team = side == TeamSide.Red ? "Red" : "Blue";
            string sheet = $"{team}Player.png";
            Sprite Part(string part) => ContentPaths.Sprite(sheet, $"{team}Player_{part}");

            var root = new GameObject($"{team}Character");
            var view = root.AddComponent<CharacterView>();

            SpriteRenderer shadow = AddSprite(root.transform, "Shadow", ContentPaths.Sprite(ArtPreparation.SoftShadow), Vector2.zero, 1f, 2);
            shadow.color = new Color(0.03f, 0.12f, 0.02f, 0.5f);
            shadow.transform.localScale = new Vector3(1.25f, 0.3f, 1f);

            Transform flip = AddNode(root.transform, "Flip", Vector2.zero);
            flip.localScale = new Vector3(side.Facing(), 1f, 1f);
            // Keeps all parts of one character together when both overlap.
            flip.gameObject.AddComponent<SortingGroup>().sortingOrder = side == TeamSide.Red ? 12 : 10;

            Transform body = AddNode(flip, "Body", Vector2.zero);
            float hipHeight = 550f * BodyPixel;
            float torsoCentre = 287f * BodyPixel;

            Color farTint = new Color(0.8f, 0.8f, 0.84f, 1f);
            Transform farLeg = AddJoint(body, "FarLeg", new Vector2(113f * BodyPixel, hipHeight), Part("Leg_SideView"), new Vector2(116f, -250f), BodyPixel, 2, farTint);
            Transform nearLeg = AddJoint(body, "NearLeg", new Vector2(-107f * BodyPixel, hipHeight), Part("Leg_SideView"), new Vector2(116f, -250f), BodyPixel, 3, Color.white);

            Transform torso = AddJoint(body, "Torso", new Vector2(0f, hipHeight), Part("Torso"), new Vector2(-3f, 287f), BodyPixel, 5, Color.white);
            Transform farArm = AddJoint(torso, "FarArm", new Vector2(149f * BodyPixel, torsoCentre + 178f * BodyPixel), Part("Arm_Reaching"), new Vector2(103f, -205f), BodyPixel, 1, farTint);
            Transform head = AddJoint(torso, "Head", new Vector2(0f, torsoCentre + 232f * BodyPixel), Part("Head"), new Vector2(5.5f, 405f), HeadPixel, 7, Color.white);
            Transform nearArm = AddJoint(torso, "NearArm", new Vector2(-150f * BodyPixel, torsoCentre + 158f * BodyPixel), Part("Arm_Bent"), new Vector2(-87f, -217f), BodyPixel, 9, Color.white);

            view.Set("_side", side).Set("_settings", settings);
            view.Set("_body", body).Set("_torso", torso).Set("_head", head);
            view.Set("_nearArm", nearArm).Set("_farArm", farArm).Set("_nearLeg", nearLeg).Set("_farLeg", farLeg);
            view.Set("_shadow", shadow.transform);
            Save(root, root.name);
        }

        public static void BuildBall(GameplaySettings settings)
        {
            var root = new GameObject("Ball");
            var view = root.AddComponent<BallView>();

            SpriteRenderer shadow = AddSprite(root.transform, "Shadow", ContentPaths.Sprite(ArtPreparation.SoftShadow), Vector2.zero, 1f, 2);
            shadow.color = new Color(0.03f, 0.12f, 0.02f, 0.5f);
            shadow.transform.localScale = new Vector3(0.95f, 0.24f, 1f);

            // The bright core of each flame sits right of the sprite centre and has to cover the ball.
            SpriteRenderer blueFlame = AddFlame(root.transform, "BlueFlame", "Effect_Flame_Blue", 208f);
            SpriteRenderer redFlame = AddFlame(root.transform, "RedFlame", "Effect_Flame_Orange", 196f);

            Transform trailNode = AddNode(root.transform, "Trail", Vector2.zero);
            var trail = trailNode.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = ContentPaths.SpriteMaterial;
            trail.time = 0.2f;
            trail.minVertexDistance = 0.08f;
            trail.widthCurve = AnimationCurve.Linear(0f, settings.Ball.Radius * 1.5f, 1f, 0f);
            trail.startColor = new Color(1f, 1f, 1f, 0.5f);
            trail.endColor = new Color(1f, 1f, 1f, 0f);
            trail.sortingOrder = 27;
            trail.shadowCastingMode = ShadowCastingMode.Off;

            Transform stretch = AddNode(root.transform, "Stretch", Vector2.zero);
            Transform spin = AddNode(stretch, "Spin", Vector2.zero);
            // The ball fills 920 of 1024 pixels.
            AddSprite(spin, "Sprite", ContentPaths.Sprite("Ball.png"), Vector2.zero, settings.Ball.Radius * 2f / 9.2f, 30);

            view.Set("_stretch", stretch).Set("_spin", spin).Set("_shadow", shadow.transform).Set("_trail", trail);
            view.Set("_blueFlame", blueFlame).Set("_redFlame", redFlame);
            Save(root, "Ball");
        }

        public static void BuildGoal(GameplaySettings settings)
        {
            // The front post is 610 px right of and 820 px below the image centre.
            var root = new GameObject("Goal");
            float pixel = GoalScale * 0.01f;
            AddSprite(root.transform, "Sprite", ContentPaths.Sprite("goal.png"), new Vector2(-settings.Pitch.GoalLineX - 610f * pixel, 820f * pixel - 0.12f), GoalScale, 35);
            SpriteRenderer shadow = AddSprite(root.transform, "Shadow", ContentPaths.Sprite(ArtPreparation.SoftShadow), new Vector2(-8.3f, -0.08f), 1f, 1);
            shadow.color = new Color(0.03f, 0.12f, 0.02f, 0.4f);
            shadow.transform.localScale = new Vector3(3.2f, 0.45f, 1f);
            Save(root, "Goal");
        }

        private static SpriteRenderer AddFlame(Transform parent, string name, string sprite, float corePixels)
        {
            const float scale = 0.44f;
            Transform pivot = AddNode(parent, name, Vector2.zero);
            SpriteRenderer flame = AddSprite(pivot, "Sprite", ContentPaths.Sprite("Effect.png", sprite), new Vector2(-corePixels * 0.01f * scale, 0f), scale, 28);
            flame.enabled = false;
            return flame;
        }

        /// <summary>Creates a rotating joint with a sprite placed so that the limb's anatomical pivot sits on the joint.</summary>
        private static Transform AddJoint(Transform parent, string name, Vector2 position, Sprite sprite, Vector2 spriteOffsetPixels, float pixel, int order, Color tint)
        {
            Transform joint = AddNode(parent, name, position);
            AddSprite(joint, "Sprite", sprite, spriteOffsetPixels * pixel, pixel * 100f, order).color = tint;
            return joint;
        }

        private static Transform AddNode(Transform parent, string name, Vector2 position)
        {
            Transform node = new GameObject(name).transform;
            node.SetParent(parent, false);
            node.localPosition = position;
            return node;
        }

        public static SpriteRenderer AddSprite(Transform parent, string name, Sprite sprite, Vector2 position, float scale, int order)
        {
            Transform node = AddNode(parent, name, position);
            node.localScale = new Vector3(scale, scale, 1f);
            var spriteRenderer = node.gameObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.sharedMaterial = ContentPaths.SpriteMaterial;
            spriteRenderer.sortingOrder = order;
            return spriteRenderer;
        }

        private static GameObject Save(GameObject instance, string name)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, $"{ContentPaths.Prefabs}/{name}.prefab", out bool success);
            Object.DestroyImmediate(instance);
            if (!success) throw new System.InvalidOperationException($"Could not save prefab {name}.");
            return prefab;
        }
    }
}
