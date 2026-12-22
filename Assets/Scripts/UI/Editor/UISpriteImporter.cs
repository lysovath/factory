#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Factory.UI.Editor
{
    /// <summary>
    /// Ensures all custom pixel-art UI textures under Assets/Resources/UI/Sprites/
    /// import with Point filtering, no compression, Sprite mode, 100 PPU, and exact 9-slice borders.
    /// Also auto-fixes sprites once after first script compile via [InitializeOnLoad].
    /// </summary>
    [InitializeOnLoad]
    public class UISpriteImporter : AssetPostprocessor
    {
        private const string TargetFolder = "Assets/Resources/UI/Sprites/";

        static UISpriteImporter()
        {
            EditorApplication.delayCall += EnsureAllSpritesConfigured;
        }

        [MenuItem("Tools/UI/Reimport Pixel UI Sprites")]
        public static void EnsureAllSpritesConfigured()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources/UI/Sprites"))
                return;

            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/UI/Sprites" });
            bool anyReimported = false;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                if (!path.EndsWith(".png")) continue;

                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                string fileName = Path.GetFileNameWithoutExtension(path);
                Vector4 expectedBorder = GetNineSliceBorder(fileName);
                float expectedPpu = fileName == "meadow_ground" ? 16f : 100f;

                bool needsFix =
                    importer.textureType != TextureImporterType.Sprite ||
                    importer.spriteImportMode != SpriteImportMode.Single ||
                    importer.filterMode != FilterMode.Point ||
                    importer.textureCompression != TextureImporterCompression.Uncompressed ||
                    importer.mipmapEnabled ||
                    Mathf.Abs(importer.spritePixelsPerUnit - expectedPpu) > 0.01f ||
                    importer.spriteBorder != expectedBorder;

                if (needsFix)
                {
                    ApplySettings(importer, expectedBorder, expectedPpu);
                    importer.SaveAndReimport();
                    anyReimported = true;
                }
            }

            if (anyReimported)
            {
                AssetDatabase.Refresh();
            }
        }

        private void OnPreprocessTexture()
        {
            string normalized = assetPath.Replace('\\', '/');
            if (!normalized.StartsWith(TargetFolder) || !normalized.EndsWith(".png"))
                return;

            var importer = (TextureImporter)assetImporter;
            string fileName = Path.GetFileNameWithoutExtension(normalized);
            float ppu = fileName == "meadow_ground" ? 16f : 100f;
            ApplySettings(importer, GetNineSliceBorder(fileName), ppu);
        }

        private static void ApplySettings(TextureImporter importer, Vector4 border, float ppu)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spriteBorder = border;
        }

        // Vector4 order in Unity SpriteImporter: (left, bottom, right, top)
        private static Vector4 GetNineSliceBorder(string name)
        {
            if (name == "panel_wood") return new Vector4(7, 7, 7, 7);
            if (name == "panel_hud" || name == "panel_banner") return new Vector4(5, 5, 5, 5);
            if (name == "panel_inset") return new Vector4(4, 4, 4, 4);
            if (name.StartsWith("slot_")) return new Vector4(4, 4, 4, 4);
            if (name.StartsWith("btn_")) return new Vector4(4, 5, 4, 4);
            if (name == "keycap") return new Vector4(3, 4, 3, 3);
            if (name == "slider_track") return new Vector4(3, 2, 3, 2);
            if (name == "slider_knob") return new Vector4(3, 3, 3, 3);
            return Vector4.zero;
        }
    }
}
#endif
