using System.IO;
using UnityEditor;
using UnityEngine;

namespace ARParty.EditorTools
{
    /// <summary>
    /// Generates just 3 clean, anti-aliased flat-tintable UI sprites for the 4-color simple UI:
    /// a 9-sliced rounded rect, a crisp circle, and a minimal crosshair reticle.
    /// </summary>
    public static class SimpleUiSprites
    {
        public const string Folder = "Assets/_Game/Core/UI/SimpleSprites";
        public const string RoundedRectPath = Folder + "/RoundedRect.png";
        public const string CirclePath = Folder + "/Circle.png";
        public const string CrosshairPath = Folder + "/Crosshair.png";

        public static void EnsureAll()
        {
            if (!Directory.Exists(Folder))
            {
                Directory.CreateDirectory(Folder);
            }

            WriteRoundedRect(RoundedRectPath, 96, 96, 22f);
            WriteCircle(CirclePath, 128);
            WriteCrosshair(CrosshairPath, 128);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureSprite(RoundedRectPath, new Vector4(26, 26, 26, 26));
            ConfigureSprite(CirclePath, Vector4.zero);
            ConfigureSprite(CrosshairPath, Vector4.zero);
        }

        private static void ConfigureSprite(string path, Vector4 border)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }

        private static void WriteRoundedRect(string path, int w, int h, float r)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Vector2 half = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 inner = half - new Vector2(r + 2f, r + 2f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - half.x, y + 0.5f - half.y);
                    Vector2 d = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - inner;
                    float dist = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - r;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void WriteCircle(string path, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            float r = c - 2f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void WriteCrosshair(string path, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float adx = Mathf.Abs(dx);
                    float ady = Mathf.Abs(dy);

                    bool inGap = (adx < 10f && ady > 16f) || (ady < 10f && adx > 16f);
                    float ring = inGap ? 0f : Mathf.Clamp01(1f - Mathf.Abs(r - 32f) / 3.0f);
                    float dot = Mathf.Clamp01(4.5f - r);
                    float alpha = Mathf.Clamp01(Mathf.Max(ring, dot));

                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }
}
