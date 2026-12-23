using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Striker.Editor
{
    public static partial class WindowsBuild
    {
        [MenuItem("Striker/Build both Windows players")]
        public static void All()
        {
            SimulationChecks.Run();
            Server();
            Client();
        }

        [MenuItem("Striker/Build Windows client")]
        public static void Client()
        {
            if (!System.IO.File.Exists(GameScene)) CreateStadium();
            Build(GameScene,"Client/Striker.exe",false);
        }

        [MenuItem("Striker/Regenerate stadium and art prefabs")]
        public static void CreateStadium()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var session = CreateSession(false);
            var kit = Asset<StadiumKit>("StadiumKit");
            kit.sprites = AssetDatabase.FindAssets("t:Texture2D",new[] {"Assets/_Projects/Art"})
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path)
                .SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<Sprite>().ToArray();
            kit.sounds = Enum.GetNames(typeof(Cue)).Select(name =>
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Projects/Audio/SFX/"+name+".wav")).ToArray();
            kit.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EditorUtility.SetDirty(kit);

            var view = new GameObject("Pitch").AddComponent<StadiumView>();
            view.kit = kit;
            view.speaker = view.gameObject.AddComponent<AudioSource>();
            view.speaker.playOnAwake = false;
            view.lens = new GameObject("Main Camera",typeof(AudioListener)).AddComponent<Camera>();
            view.lens.tag = "MainCamera";
            view.lens.orthographic = true;
            view.lens.orthographicSize = 5.3f;
            view.lens.transform.position = new Vector3(0,3.3f,-10);
            view.lens.clearFlags = CameraClearFlags.SolidColor;
            view.lens.backgroundColor = new Color32(36,90,143,255);
            view.sky = SpritePart(view.transform,kit.Find("Background"),-20,0,3.3f,19,10.7f);
            view.goalLeft = SpritePart(view.transform,kit.Find("goal"),-3,-8.49f,1.47f,2.99f,3.87f);
            view.goalRight = SpritePart(view.transform,kit.Find("goal"),-3,8.49f,1.47f,-2.99f,3.87f);
            view.blue = Character(kit,"BluePlayer",1);
            view.red = Character(kit,"RedPlayer",-1);
            view.ball = SpritePart(view.transform,kit.Find("Ball"),12,0,4.2f,.83f,.83f);
            view.ballShade = Shadow(view.transform,kit,.81f);
            var client = new GameObject("Client").AddComponent<MatchClient>();
            client.session = session;
            client.view = view;
            EditorSceneManager.SaveScene(scene,GameScene);
            EditorBuildSettings.scenes = new[] {new EditorBuildSettingsScene(GameScene,true)};
            AssetDatabase.SaveAssets();
        }

        static SpriteRenderer SpritePart(Transform parent,Sprite sprite,int order,float x,float y,float w,float h)
        {
            var part = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
            part.transform.SetParent(parent,false);
            part.transform.localPosition = new Vector3(x,y,0);
            part.sprite = sprite;
            part.sortingOrder = order;
            StadiumView.Size(part,w,h);
            return part;
        }

        static SpriteRenderer Shadow(Transform parent,StadiumKit kit,float width)
        {
            var shade = SpritePart(parent,kit.Find("Ball"),-1,0,0,width,.155f);
            shade.color = new Color(.02f,.06f,.1f,.4f);
            shade.name = "Contact shadow";
            return shade;
        }

        [MenuItem("Striker/Rebuild player prefabs")]
        public static void RebuildPlayers()
        {
            var kit = Asset<StadiumKit>("StadiumKit");
            PlayerPrefab(kit,"BluePlayer",1);
            PlayerPrefab(kit,"RedPlayer",-1);
        }

        static GameObject PlayerPrefab(StadiumKit kit,string team,int dir)
        {
            var rig = new GameObject(team).AddComponent<Athlete>();
            rig.direction = dir;
            rig.shadow = Shadow(rig.transform,kit,1.16f);
            var body = new GameObject("Body").AddComponent<UnityEngine.Rendering.SortingGroup>();
            body.transform.SetParent(rig.transform,false);
            body.sortingOrder = dir > 0 ? 2 : 3;

            // Attachment coordinates in the original slices, measured from the top left.
            // Keep the imported pivots intact for other consumers of the player sheets.
            Transform Joint(string key,int order,float x,float y,float px,float py,float height)
            {
                Sprite sprite = kit.Find(team+"_"+key);
                Transform pivot = new GameObject(key+" pivot").transform;
                pivot.SetParent(rig.torso ? rig.torso : body.transform,false);
                pivot.localPosition = new Vector3(x,y,0);
                float scale = height/sprite.rect.height;
                float dx = (sprite.pivot.x-px)*scale;
                float dy = (sprite.pivot.y+py-sprite.rect.height)*scale;
                SpritePart(pivot,sprite,order,dx,dy,sprite.rect.width*scale,height);
                return pivot;
            }
            rig.torso = Joint("Torso",3,0,.60f,215,580,.83f);
            rig.backArm = Joint("Arm_Reaching",0,.162f,.513f,82,90,.668f);
            rig.backFoot = Joint("Leg_FrontView",1,-.136f,0,188,95,.708f);
            rig.boot = Joint("Leg_SideView",2,.139f,0,105,91,.716f);
            rig.frontArm = Joint("Arm_Bent",4,-.196f,.518f,210,94,.682f);
            rig.head = Joint("Head",5,0,.604f,329,766,1.274f);
            var prefab = PrefabUtility.SaveAsPrefabAsset(rig.gameObject,Root+team+".prefab");
            UnityEngine.Object.DestroyImmediate(rig.gameObject);
            return prefab;
        }

        static Athlete Character(StadiumKit kit,string team,int dir)
        {
            var prefab = PlayerPrefab(kit,team,dir);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = new Vector3(-dir*4.33f,0,0);
            instance.transform.localScale = new Vector3(dir,1,1);
            return instance.GetComponent<Athlete>();
        }
    }
}
