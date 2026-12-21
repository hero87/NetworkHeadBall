using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace HeadBall.Editor
{
    /// <summary>
    /// Import settings and small helper textures. The supplied images are never touched; only mipmaps are switched on,
    /// because they are drawn at a fraction of their resolution and would shimmer otherwise.
    /// </summary>
    internal static class ArtPreparation
    {
        public const string SoftShadow = "Generated/SoftShadow.png";
        public const string RoundedBox = "Generated/RoundedBox.png";
        public const string Dot = "Generated/Dot.png";
        public const string Arrow = "Generated/Arrow.png";
        public const string OutlineMaterial = ContentPaths.Fonts + "/Bangers SDF - Headline.mat";
        public const string FontAsset = ContentPaths.Fonts + "/Bangers SDF.asset";

        public static void Run()
        {
            foreach (string file in new[] { "BluePlayer.png", "RedPlayer.png", "Ball.png", "goal.png", "Effect.png", "UI.png" }) EnableMipmaps($"{ContentPaths.Art}/{file}");

            CreateSprite(SoftShadow, 128, Vector4.zero, (x, y) =>
            {
                float distance = Mathf.Sqrt(x * x + y * y);
                return Mathf.SmoothStep(1f, 0f, distance);
            });
            CreateSprite(RoundedBox, 64, new Vector4(24, 24, 24, 24), (x, y) =>
            {
                const float corner = 0.62f;
                float dx = Mathf.Max(Mathf.Abs(x) - (1f - corner), 0f), dy = Mathf.Max(Mathf.Abs(y) - (1f - corner), 0f);
                return Mathf.Clamp01((corner - Mathf.Sqrt(dx * dx + dy * dy)) * 32f);
            });
            CreateSprite(Dot, 64, Vector4.zero, (x, y) => Mathf.Clamp01((0.96f - Mathf.Sqrt(x * x + y * y)) * 24f));
            // Triangle pointing down with rounded corners: distance to three half planes.
            CreateSprite(Arrow, 64, Vector4.zero, (x, y) =>
            {
                const float rounding = 0.2f;
                float top = y - 0.45f, side = (Mathf.Abs(x) * 0.62f - y - 0.5f) * 0.85f;
                float a = Mathf.Max(top + rounding, 0f), b = Mathf.Max(side + rounding, 0f);
                return Mathf.Clamp01((rounding - Mathf.Sqrt(a * a + b * b)) * 32f);
            });
            CreateHeadlineMaterial();
        }

        private static void EnableMipmaps(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.mipmapEnabled) return;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }

        /// <param name="alpha">Alpha for a position in the range -1..1 on both axes.</param>
        private static void CreateSprite(string file, int size, Vector4 border, Func<float, float, float> alpha)
        {
            string path = $"{ContentPaths.Art}/{file}";
            if (!File.Exists(path))
            {
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float value = alpha((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f));
                }

                texture.SetPixels32(pixels);
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.spriteBorder = border;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        /// <summary>Bakes everything the UI can show into one static atlas, so playing never modifies the asset.</summary>
        private static TMP_FontAsset CreateFont()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAsset);
            if (existing != null) return existing;

            var source = ContentPaths.Load<Font>(ContentPaths.Fonts + "/Bangers.ttf");
            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, 96, 10, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            AssetDatabase.CreateAsset(font, FontAsset);

            string characters = string.Empty;
            for (char character = ' '; character <= '~'; character++) characters += character;
            font.TryAddCharacters(characters, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning($"Font misses: {missing}");
            font.atlasPopulationMode = AtlasPopulationMode.Static;

            font.material.name = "Bangers SDF Material";
            font.atlasTextures[0].name = "Bangers SDF Atlas";
            AssetDatabase.AddObjectToAsset(font.material, font);
            AssetDatabase.AddObjectToAsset(font.atlasTextures[0], font);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            return font;
        }

        private static void CreateHeadlineMaterial()
        {
            TMP_FontAsset font = CreateFont();
            var material = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterial);
            if (material == null)
            {
                material = new Material(font.material);
                AssetDatabase.CreateAsset(material, OutlineMaterial);
            }

            material.SetFloat(ShaderUtilities.ID_FaceDilate, 0.12f);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.2f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.04f, 0.09f, 0.2f, 1f));
            material.EnableKeyword(ShaderUtilities.Keyword_Outline);
            material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.02f, 0.05f, 0.13f, 0.75f));
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.6f);
            material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.3f);
            material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.1f);
            EditorUtility.SetDirty(material);
        }
    }
}
