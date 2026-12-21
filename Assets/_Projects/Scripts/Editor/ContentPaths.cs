using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HeadBall.Editor
{
    internal static class ContentPaths
    {
        public const string Root = "Assets/_Projects";
        public const string Art = Root + "/Art";
        public const string Generated = Art + "/Generated";
        public const string Fonts = Art + "/Fonts";
        public const string Audio = Root + "/Audio/SFX";
        public const string Settings = Root + "/Settings";
        public const string GameplaySettings = Settings + "/GameplaySettings.asset";
        public const string Prefabs = Root + "/Prefabs";
        public const string Scenes = Root + "/Scenes";
        public const string ClientScene = Scenes + "/Client.unity";
        public const string ServerScene = Scenes + "/Server.unity";

        public static void EnsureFolders()
        {
            foreach (string folder in new[] { Generated, Settings, Prefabs, Scenes }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
        }

        public static T Load<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new FileNotFoundException($"Required asset is missing: {path}");
            return asset;
        }

        public static T Prefab<T>(string name) where T : Component => Load<GameObject>($"{Prefabs}/{name}.prefab").GetComponent<T>();

        /// <summary>Loads one slice of a sprite sheet, or the only sprite of a single texture when no name is given.</summary>
        public static Sprite Sprite(string file, string name = null)
        {
            string path = $"{Art}/{file}";
            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(candidate => name == null || candidate.name == name);
            if (sprite == null) throw new FileNotFoundException($"Sprite '{name}' not found in {path}");
            return sprite;
        }

        public static Material SpriteMaterial =>
            Load<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");

        /// <summary>Creates the asset or overwrites it in place, keeping its GUID and references.</summary>
        public static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
