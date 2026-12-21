using FishNet.Managing;
using FishNet.Managing.Predicting;
using HeadBall.App;
using HeadBall.Audio;
using HeadBall.Input;
using HeadBall.Networking;
using HeadBall.Networking.Client;
using HeadBall.Networking.Server;
using HeadBall.Presentation;
using HeadBall.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HeadBall.Editor
{
    /// <summary>
    /// Assembles the two scenes. The server scene contains no camera, art, audio or UI at all.
    /// Prefabs are loaded after the new scene was opened, because opening one unloads unreferenced assets.
    /// </summary>
    internal static class SceneBuilder
    {
        public static void BuildServer()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var settings = ContentPaths.Load<GameplaySettings>(ContentPaths.GameplaySettings);
            var manager = Place<NetworkManager>("NetworkManager");
            // On the server the same setting is the number of inputs buffered per player. Frame timing of both sides plus
            // network jitter easily add up to two ticks, and running dry costs the player a visible correction.
            manager.GetComponent<PredictionManager>().Set("_stateInterpolation", 3);

            var match = new GameObject("Match");
            var runner = match.AddComponent<ServerMatchRunner>().Set("_networkManager", manager).Set("_settings", settings);
            match.AddComponent<ServerLobby>().Set("_networkManager", manager).Set("_runner", runner).Set("_playerPrefab", ContentPaths.Prefab<NetworkPlayer>("NetworkPlayer"));
            match.AddComponent<ServerBootstrap>().Set("_networkManager", manager).Set("_runner", runner);

            EditorSceneManager.SaveScene(scene, ContentPaths.ServerScene);
        }

        public static void BuildClient()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var settings = ContentPaths.Load<GameplaySettings>(ContentPaths.GameplaySettings);
            var manager = Place<NetworkManager>("NetworkManager");

            var match = new GameObject("Match");
            var runner = match.AddComponent<ClientMatchRunner>()
                .Set("_networkManager", manager).Set("_predictionManager", manager.GetComponent<PredictionManager>()).Set("_settings", settings);
            var session = match.AddComponent<ClientSession>().Set("_networkManager", manager).Set("_runner", runner);
            var tracker = match.AddComponent<MatchEventTracker>().Set("_runner", runner);
            var input = match.AddComponent<PlayerInputCollector>();
            match.AddComponent<ClientBootstrap>().Set("_session", session).Set("_runner", runner).Set("_input", input);

            var pitch = new GameObject("Pitch");
            SpriteRenderer background = PrefabBuilder.AddSprite(pitch.transform, "Background", ContentPaths.Sprite("Background.jpeg"), Vector2.zero, 1f, -100);
            var leftGoal = Place<Transform>("Goal", pitch.transform);
            leftGoal.name = "Blue Goal";
            var rightGoal = Place<Transform>("Goal", pitch.transform);
            rightGoal.name = "Red Goal";
            rightGoal.localScale = new Vector3(-1f, 1f, 1f);

            var blue = Place<CharacterView>("BlueCharacter");
            var red = Place<CharacterView>("RedCharacter");
            var ball = Place<BallView>("Ball");

            CameraRig cameraRig = BuildCamera(background.transform);
            AudioDirector audio = BuildAudio();
            EffectPlayer effects = BuildEffects();

            var presentation = new GameObject("Presentation");
            var presenter = presentation.AddComponent<WorldPresenter>().Set("_runner", runner).Set("_blue", blue).Set("_red", red).Set("_ball", ball);
            presentation.AddComponent<GameplayFeedback>()
                .Set("_runner", runner).Set("_match", tracker).Set("_presenter", presenter).Set("_effects", effects).Set("_camera", cameraRig).Set("_audio", audio);

            var marker = new GameObject("Local Player Marker").AddComponent<LocalPlayerMarker>();
            SpriteRenderer outline = PrefabBuilder.AddSprite(marker.transform, "Outline", ContentPaths.Sprite(ArtPreparation.Arrow), Vector2.zero, 0.82f, 45);
            SpriteRenderer arrow = PrefabBuilder.AddSprite(marker.transform, "Arrow", ContentPaths.Sprite(ArtPreparation.Arrow), new Vector2(0f, 0.01f), 0.6f, 46);
            marker.Set("_runner", runner).Set("_presenter", presenter).Set("_arrow", arrow).Set("_outline", outline);

            new UiBuilder(audio, input).Build(session, runner, tracker);
            EditorSceneManager.SaveScene(scene, ContentPaths.ClientScene);
        }

        private static T Place<T>(string prefab, Transform parent = null) where T : Component
            => (T)PrefabUtility.InstantiatePrefab(ContentPaths.Prefab<T>(prefab), parent);

        private static CameraRig BuildCamera(Transform background)
        {
            var node = new GameObject("Main Camera") { tag = "MainCamera" };
            node.transform.position = new Vector3(0f, 3.45f, -10f);
            var camera = node.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5.4f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.27f, 0.62f, 0.9f);
            node.AddComponent<AudioListener>();
            return node.AddComponent<CameraRig>().Set("_background", background);
        }

        private static AudioDirector BuildAudio()
        {
            var director = new GameObject("Audio").AddComponent<AudioDirector>();
            using (var serialized = new SerializedObject(director))
            {
                SerializedProperty sounds = serialized.FindProperty("_sounds");
                sounds.arraySize = 0;
                void Add(SoundId id, string file, float volume, float interval)
                {
                    sounds.arraySize++;
                    SerializedProperty entry = sounds.GetArrayElementAtIndex(sounds.arraySize - 1);
                    SerializedFields.Assign(entry.FindPropertyRelative("Id"), id);
                    SerializedFields.Assign(entry.FindPropertyRelative("Clip"), ContentPaths.Load<AudioClip>($"{ContentPaths.Audio}/{file}.wav"));
                    SerializedFields.Assign(entry.FindPropertyRelative("Volume"), volume);
                    SerializedFields.Assign(entry.FindPropertyRelative("MinimumInterval"), interval);
                }

                Add(SoundId.BallBounce, "BallBounce", 0.75f, 0.05f);
                Add(SoundId.ButtonClick, "ButtonClick", 0.7f, 0.03f);
                Add(SoundId.Countdown, "Countdown", 0.8f, 0.2f);
                Add(SoundId.Goal, "Goal", 1f, 1f);
                Add(SoundId.Jump, "Jump", 0.55f, 0.04f);
                Add(SoundId.Kick, "Kick", 1f, 0.05f);
                Add(SoundId.Land, "Landing", 0.6f, 0.05f);
                Add(SoundId.Victory, "Victory", 1f, 1f);
                Add(SoundId.Whistle, "Whistle", 0.7f, 0.3f);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return director;
        }

        private static EffectPlayer BuildEffects()
        {
            var player = new GameObject("Effects").AddComponent<EffectPlayer>();
            player.Set("_material", ContentPaths.SpriteMaterial).Set("_confetti", BuildConfetti(player.transform));
            using (var serialized = new SerializedObject(player))
            {
                SerializedProperty definitions = serialized.FindProperty("_definitions");
                definitions.arraySize = 0;
                void Add(EffectType type, string sprite, float duration, float startScale, float endScale, float fadeStart, float rise, int order, float alpha)
                {
                    definitions.arraySize++;
                    SerializedProperty entry = definitions.GetArrayElementAtIndex(definitions.arraySize - 1);
                    SerializedFields.Assign(entry.FindPropertyRelative("Type"), type);
                    SerializedFields.Assign(entry.FindPropertyRelative("Sprite"), ContentPaths.Sprite("Effect.png", sprite));
                    SerializedFields.Assign(entry.FindPropertyRelative("Color"), new Color(1f, 1f, 1f, alpha));
                    SerializedFields.Assign(entry.FindPropertyRelative("Duration"), duration);
                    SerializedFields.Assign(entry.FindPropertyRelative("StartScale"), startScale);
                    SerializedFields.Assign(entry.FindPropertyRelative("EndScale"), endScale);
                    SerializedFields.Assign(entry.FindPropertyRelative("FadeStart"), fadeStart);
                    SerializedFields.Assign(entry.FindPropertyRelative("Rise"), rise);
                    SerializedFields.Assign(entry.FindPropertyRelative("SortingOrder"), order);
                }

                Add(EffectType.KickImpact, "Effect_Impact_Starburst", 0.2f, 0.1f, 0.26f, 0.35f, 0f, 41, 0.95f);
                Add(EffectType.PowerImpact, "Effect_Impact_Starburst", 0.28f, 0.16f, 0.42f, 0.35f, 0f, 41, 1f);
                Add(EffectType.HeaderRing, "Effect_Impact_Ring", 0.24f, 0.08f, 0.24f, 0.3f, 0f, 40, 0.85f);
                Add(EffectType.KickSwoosh, "Effect_Kick_Swoosh", 0.18f, 0.16f, 0.23f, 0.2f, 0f, 26, 0.75f);
                Add(EffectType.JumpDust, "Effect_Landing_Dust", 0.28f, 0.07f, 0.17f, 0.25f, 0.05f, 24, 0.8f);
                Add(EffectType.LandDust, "Effect_Landing_Dust", 0.34f, 0.1f, 0.24f, 0.25f, 0.05f, 24, 0.9f);
                Add(EffectType.RunSmoke, "Effect_Speed_Smoke", 0.34f, 0.07f, 0.16f, 0.2f, 0.12f, 24, 0.75f);
                Add(EffectType.BallDust, "Effect_Landing_Dust", 0.24f, 0.05f, 0.14f, 0.2f, 0.03f, 25, 0.7f);
                Add(EffectType.WallRing, "Effect_Impact_Ring", 0.22f, 0.08f, 0.22f, 0.3f, 0f, 40, 0.75f);
                Add(EffectType.GoalStars, "Effect_Star_Shower", 1.1f, 0.2f, 0.62f, 0.55f, 0.6f, 42, 1f);
                Add(EffectType.GoalConfetti, "Effect_Confetti", 1.3f, 0.2f, 0.72f, 0.5f, 0.3f, 43, 1f);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return player;
        }

        private static ParticleSystem BuildConfetti(Transform parent)
        {
            var node = new GameObject("Confetti");
            node.transform.SetParent(parent, false);
            var particles = node.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7.5f);
            main.gravityModifier = 0.45f;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(1f, 1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var colors = new Gradient { mode = GradientMode.Fixed };
            colors.SetKeys(new[]
            {
                new GradientColorKey(new Color(1f, 0.3f, 0.25f), 0.2f),
                new GradientColorKey(new Color(1f, 0.8f, 0.2f), 0.4f),
                new GradientColorKey(new Color(0.25f, 0.75f, 0.35f), 0.6f),
                new GradientColorKey(new Color(0.2f, 0.6f, 1f), 0.8f),
                new GradientColorKey(new Color(0.75f, 0.4f, 0.95f), 1f)
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(colors) { mode = ParticleSystemGradientMode.RandomColor };

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.6f;
            ParticleSystem.RotationOverLifetimeModule rotation = particles.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            ParticleSystem.LimitVelocityOverLifetimeModule drag = particles.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.6f;
            drag.limit = 100f;
            ParticleSystem.ColorOverLifetimeModule fade = particles.colorOverLifetime;
            fade.enabled = true;
            var fadeGradient = new Gradient();
            fadeGradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            fade.color = fadeGradient;

            var particleRenderer = node.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = ContentPaths.SpriteMaterial;
            particleRenderer.sortingOrder = 44;
            return particles;
        }
    }
}
