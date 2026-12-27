using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ARParty.EditorTools
{
    /// <summary>
    /// Slices the Nano Banana 3x2 glossy arcade icon sheet into individual transparent PNG sprites
    /// using edge flood-fill background removal (preserves interior white highlights on soap bubbles!).
    /// </summary>
    public static class ArcadeAssetImporter
    {
        private const string SourceSheetPath = @"C:\Users\srinu\.gemini\antigravity\brain\12cf9ec6-1a91-4bce-b5f4-030e97a4f5e8\arcade_ui_sprite_sheet_1798297845292.jpg";
        public const string OutputFolder = "Assets/_Game/Core/UI/Sprites";

        public const string IconBubbleRain = OutputFolder + "/Icon_BubbleRain.png";
        public const string IconTreasureHunt = OutputFolder + "/Icon_TreasureHunt.png";
        public const string IconHotBomb = OutputFolder + "/Icon_HotBomb.png";
        public const string IconZoneControl = OutputFolder + "/Icon_ZoneControl.png";
        public const string IconStar = OutputFolder + "/Icon_Star.png";
        public const string IconFlame = OutputFolder + "/Icon_Flame.png";

        public static void EnsureIcons()
        {
            if (!Directory.Exists(OutputFolder))
            {
                Directory.CreateDirectory(OutputFolder);
            }

            if (!File.Exists(SourceSheetPath))
            {
                Debug.LogWarning("[ArcadeAssetImporter] Source sheet not found: " + SourceSheetPath);
                return;
            }

            byte[] raw = File.ReadAllBytes(SourceSheetPath);
            var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!sheet.LoadImage(raw))
            {
                Object.DestroyImmediate(sheet);
                return;
            }

            // 3 columns x 2 rows (Unity texture Y=0 is bottom, so row 1 = top row, row 0 = bottom row)
            string[,] targets =
            {
                { IconZoneControl, IconStar, IconFlame },          // bottom row (y = 0..h/2)
                { IconBubbleRain, IconTreasureHunt, IconHotBomb }  // top row (y = h/2..h)
            };

            int cellW = sheet.width / 3;
            int cellH = sheet.height / 2;

            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    ExtractCell(sheet, c * cellW, r * cellH, cellW, cellH, targets[r, c]);
                }
            }

            Object.DestroyImmediate(sheet);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            foreach (string path in targets)
            {
                ConfigureSprite(path);
            }
        }

        private static void ExtractCell(Texture2D sheet, int x0, int y0, int w, int h, string outPath)
        {
            Color32[] pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    pixels[y * w + x] = sheet.GetPixel(x0 + x, y0 + y);
                }
            }

            // Flood-fill near-white background starting from all 4 borders of the cell
            bool[] isBg = new bool[w * h];
            var queue = new Queue<int>(w * 4);

            for (int x = 0; x < w; x++)
            {
                TryEnqueueBg(pixels, isBg, queue, x, 0, w, h);
                TryEnqueueBg(pixels, isBg, queue, x, h - 1, w, h);
            }
            for (int y = 0; y < h; y++)
            {
                TryEnqueueBg(pixels, isBg, queue, 0, y, w, h);
                TryEnqueueBg(pixels, isBg, queue, w - 1, y, w, h);
            }

            while (queue.Count > 0)
            {
                int idx = queue.Dequeue();
                int x = idx % w;
                int y = idx / w;
                if (x > 0) TryEnqueueBg(pixels, isBg, queue, x - 1, y, w, h);
                if (x < w - 1) TryEnqueueBg(pixels, isBg, queue, x + 1, y, w, h);
                if (y > 0) TryEnqueueBg(pixels, isBg, queue, x, y - 1, w, h);
                if (y < h - 1) TryEnqueueBg(pixels, isBg, queue, x, y + 1, w, h);
            }

            // Anti-alias 1px fringe next to background and find tight bounding box
            int minX = w, maxX = -1, minY = h, maxY = -1;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    if (isBg[idx])
                    {
                        pixels[idx] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    bool touchesBg =
                        (x > 0 && isBg[idx - 1]) ||
                        (x < w - 1 && isBg[idx + 1]) ||
                        (y > 0 && isBg[idx - w]) ||
                        (y < h - 1 && isBg[idx + w]);

                    if (touchesBg)
                    {
                        Color32 p = pixels[idx];
                        int minCh = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
                        if (minCh > 210)
                        {
                            byte a = (byte)Mathf.Clamp((255 - minCh) * 5, 0, 255);
                            pixels[idx] = new Color32(p.r, p.g, p.b, a);
                        }
                    }

                    if (pixels[idx].a > 12)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX <= minX || maxY <= minY)
            {
                return;
            }

            int pad = 6;
            minX = Mathf.Max(0, minX - pad);
            minY = Mathf.Max(0, minY - pad);
            maxX = Mathf.Min(w - 1, maxX + pad);
            maxY = Mathf.Min(h - 1, maxY + pad);

            int cropW = maxX - minX + 1;
            int cropH = maxY - minY + 1;
            var outTex = new Texture2D(cropW, cropH, TextureFormat.RGBA32, false);
            for (int y = 0; y < cropH; y++)
            {
                for (int x = 0; x < cropW; x++)
                {
                    outTex.SetPixel(x, y, pixels[(minY + y) * w + (minX + x)]);
                }
            }
            outTex.Apply();
            File.WriteAllBytes(outPath, outTex.EncodeToPNG());
            Object.DestroyImmediate(outTex);
        }

        private static void TryEnqueueBg(Color32[] pixels, bool[] isBg, Queue<int> queue, int x, int y, int w, int h)
        {
            int idx = y * w + x;
            if (isBg[idx]) return;
            Color32 p = pixels[idx];
            // Pure/near-white flat background threshold
            if (p.r >= 232 && p.g >= 232 && p.b >= 232)
            {
                isBg[idx] = true;
                queue.Enqueue(idx);
            }
        }

        private static void ConfigureSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
    }
}
