using System.IO;
using UnityEditor;
using UnityEngine;

namespace ARParty.EditorTools
{
    /// <summary>
    /// Generates crisp, high-resolution sprites matching the approved slanted mobile arcade HUD:
    /// royal-blue/purple timer ribbon, gold-bordered navy pills, outlined center crosshair,
    /// glossy 3D orange-gold FIRE button, blue pause button, and crisp star/flame icons.
    /// </summary>
    public static class ArcadeHudSprites
    {
        public const string Folder = "Assets/_Game/Core/UI/Sprites";
        public const string TimerRibbonPath = Folder + "/ArcadeTimerRibbon.png";
        public const string GoldPillPath = Folder + "/ArcadeGoldPill.png";
        public const string SubStripPath = Folder + "/ArcadeSubStrip.png";
        public const string FireButtonPath = Folder + "/ArcadeFireButton.png";
        public const string BlueButtonPath = Folder + "/ArcadeBlueButton.png";
        public const string CrosshairPath = Folder + "/ArcadeCrosshair.png";
        public const string StarIconPath = Folder + "/ArcadeStar.png";
        public const string FlameIconPath = Folder + "/ArcadeFlame.png";
        public const string PowerUpBadgePath = Folder + "/ArcadePowerBadge.png";
        public const string BackdropPath = Folder + "/ArcadeBackdrop.png";
        public const string CardNavyGoldPath = Folder + "/ArcadeCardNavyGold.png";
        public const string CardSelectedPath = Folder + "/ArcadeCardSelected.png";
        public const string CardDimmedPath = Folder + "/ArcadeCardDimmed.png";
        public const string BtnCyanPath = Folder + "/ArcadeBtnCyan.png";
        public const string BtnGoldPath = Folder + "/ArcadeBtnGold.png";
        public const string BtnGreenPath = Folder + "/ArcadeBtnGreen.png";
        public const string BtnSlatePath = Folder + "/ArcadeBtnSlate.png";
        public const string InputFieldPath = Folder + "/ArcadeInputField.png";

        public static void EnsureAll()
        {
            if (!Directory.Exists(Folder))
            {
                Directory.CreateDirectory(Folder);
            }

            WriteTimerRibbon(TimerRibbonPath, 384, 144);
            WriteSkewedPill(GoldPillPath, 256, 96, skew: 0.16f,
                topFill: new Color32(23, 44, 92, 240),
                botFill: new Color32(11, 22, 52, 245),
                borderCol: new Color32(255, 208, 40, 255),
                outlineCol: new Color32(10, 14, 28, 255));
            WriteSkewedPill(SubStripPath, 320, 64, skew: 0.14f,
                topFill: new Color32(255, 214, 62, 255),
                botFill: new Color32(234, 148, 12, 255),
                borderCol: new Color32(255, 245, 180, 255),
                outlineCol: new Color32(24, 18, 12, 255));
            WriteArcadeFireButton(FireButtonPath, 256);
            WriteBevelSquareButton(BlueButtonPath, 128,
                topCol: new Color32(56, 152, 255, 255),
                botCol: new Color32(21, 90, 204, 255),
                lipCol: new Color32(12, 46, 120, 255));
            WriteOutlinedCrosshair(CrosshairPath, 192);
            WriteStarIcon(StarIconPath, 96);
            WriteFlameIcon(FlameIconPath, 96);
            WriteBevelSquareButton(PowerUpBadgePath, 128,
                topCol: new Color32(192, 132, 252, 255),
                botCol: new Color32(126, 34, 206, 255),
                lipCol: new Color32(72, 16, 120, 255));

            WriteArcadeBackdrop(BackdropPath, 256, 512);
            WriteArcadeCard(CardNavyGoldPath, 256, 256,
                topFill: new Color32(25, 48, 98, 245),
                botFill: new Color32(14, 28, 64, 250),
                borderCol: new Color32(255, 208, 44, 255));
            WriteArcadeCard(CardSelectedPath, 256, 256,
                topFill: new Color32(30, 96, 178, 250),
                botFill: new Color32(18, 56, 122, 250),
                borderCol: new Color32(84, 232, 255, 255));
            WriteArcadeCard(CardDimmedPath, 256, 256,
                topFill: new Color32(24, 40, 74, 235),
                botFill: new Color32(15, 26, 52, 240),
                borderCol: new Color32(74, 102, 154, 255));

            WriteBevelRectButton(BtnCyanPath, 256, 96,
                topCol: new Color32(58, 204, 255, 255),
                botCol: new Color32(16, 126, 224, 255),
                lipCol: new Color32(10, 72, 148, 255),
                borderCol: new Color32(165, 242, 255, 255));
            WriteBevelRectButton(BtnGoldPath, 256, 96,
                topCol: new Color32(255, 214, 54, 255),
                botCol: new Color32(236, 134, 14, 255),
                lipCol: new Color32(162, 74, 6, 255),
                borderCol: new Color32(255, 244, 170, 255));
            WriteBevelRectButton(BtnGreenPath, 256, 96,
                topCol: new Color32(52, 224, 124, 255),
                botCol: new Color32(18, 162, 74, 255),
                lipCol: new Color32(10, 96, 42, 255),
                borderCol: new Color32(164, 255, 198, 255));
            WriteBevelRectButton(BtnSlatePath, 256, 96,
                topCol: new Color32(52, 78, 128, 255),
                botCol: new Color32(30, 48, 86, 255),
                lipCol: new Color32(16, 28, 56, 255),
                borderCol: new Color32(114, 152, 214, 255));
            WriteArcadeCard(InputFieldPath, 256, 96,
                topFill: new Color32(10, 20, 44, 250),
                botFill: new Color32(16, 30, 62, 250),
                borderCol: new Color32(62, 108, 182, 255));

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureSprite(TimerRibbonPath, Vector4.zero);
            ConfigureSprite(GoldPillPath, new Vector4(40, 20, 40, 20));
            ConfigureSprite(SubStripPath, new Vector4(36, 12, 36, 12));
            ConfigureSprite(FireButtonPath, Vector4.zero);
            ConfigureSprite(BlueButtonPath, new Vector4(24, 24, 24, 24));
            ConfigureSprite(CrosshairPath, Vector4.zero);
            ConfigureSprite(StarIconPath, Vector4.zero);
            ConfigureSprite(FlameIconPath, Vector4.zero);
            ConfigureSprite(PowerUpBadgePath, new Vector4(24, 24, 24, 24));
            ConfigureSprite(BackdropPath, Vector4.zero);
            ConfigureSprite(CardNavyGoldPath, new Vector4(38, 38, 38, 38));
            ConfigureSprite(CardSelectedPath, new Vector4(38, 38, 38, 38));
            ConfigureSprite(CardDimmedPath, new Vector4(38, 38, 38, 38));
            ConfigureSprite(BtnCyanPath, new Vector4(32, 32, 32, 32));
            ConfigureSprite(BtnGoldPath, new Vector4(32, 32, 32, 32));
            ConfigureSprite(BtnGreenPath, new Vector4(32, 32, 32, 32));
            ConfigureSprite(BtnSlatePath, new Vector4(32, 32, 32, 32));
            ConfigureSprite(InputFieldPath, new Vector4(28, 28, 28, 28));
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

        private static float SdfRoundedBox(Vector2 p, Vector2 halfSize, float r)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - halfSize + new Vector2(r, r);
            return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - r;
        }

        private static void WriteSkewedPill(string path, int w, int h, float skew, Color topFill, Color botFill, Color borderCol, Color outlineCol)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 halfSize = new Vector2(w * 0.42f, h * 0.39f);
            float radius = h * 0.22f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float py = y + 0.5f - center.y;
                    float px = (x + 0.5f - center.x) - py * skew;
                    float d = SdfRoundedBox(new Vector2(px, py), halfSize, radius);

                    float outerA = Mathf.Clamp01(0.5f - (d - 4.5f));
                    if (outerA <= 0.001f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float tY = Mathf.Clamp01(y / (float)h);
                    Color fill = Color.Lerp(botFill, topFill, tY);
                    // Subtle top gloss band
                    float gloss = Mathf.SmoothStep(0.58f, 0.92f, tY) * 0.14f;
                    fill = Color.Lerp(fill, Color.white, gloss);

                    Color col = fill;
                    float borderMask = Mathf.Clamp01(1f - Mathf.Abs(d + 2.0f) / 3.5f);
                    col = Color.Lerp(col, borderCol, borderMask);

                    float outlineMask = Mathf.Clamp01((d + 0.5f) / 1.5f);
                    col = Color.Lerp(col, outlineCol, outlineMask);

                    tex.SetPixel(x, y, new Color(col.r, col.g, col.b, outerA * (outlineMask > 0.3f ? 1f : fill.a)));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void WriteTimerRibbon(string path, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 halfSize = new Vector2(w * 0.43f, h * 0.38f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float py = y + 0.5f - center.y;
                    float px = (x + 0.5f - center.x) - py * 0.12f;
                    float d = SdfRoundedBox(new Vector2(px, py), halfSize, 20f);

                    float outerA = Mathf.Clamp01(0.5f - (d - 5.5f));
                    if (outerA <= 0.001f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float tX = Mathf.Clamp01(x / (float)w);
                    float tY = Mathf.Clamp01(y / (float)h);
                    Color leftPurple = new Color32(142, 48, 240, 255);
                    Color rightBlue = new Color32(36, 118, 246, 255);
                    Color col = Color.Lerp(leftPurple, rightBlue, tX);
                    col = Color.Lerp(col * 0.82f, col, Mathf.Clamp01(tY * 1.15f));

                    // Soft top sheen
                    float sheen = Mathf.Clamp01((tY - 0.56f) * 2.4f) * 0.18f;
                    col = Color.Lerp(col, Color.white, sheen);

                    // Crisp white/gold inner highlight border
                    float innerLine = Mathf.Clamp01(1f - Mathf.Abs(d + 3.0f) / 2.2f);
                    col = Color.Lerp(col, new Color(0.85f, 0.94f, 1f, 1f), innerLine * 0.75f);

                    // Thick dark outer outline
                    float outlineMask = Mathf.Clamp01((d + 0.2f) / 1.5f);
                    col = Color.Lerp(col, new Color32(14, 18, 42, 255), outlineMask);

                    tex.SetPixel(x, y, new Color(col.r, col.g, col.b, outerA));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void WriteArcadeFireButton(string path, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            float outerR = c - 8f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(outerR - r + 0.5f);
                    if (alpha <= 0.001f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    // Shift slightly upward for glossy 3D bottom lip effect
                    float rLip = Mathf.Sqrt(dx * dx + (dy - 9f) * (dy - 9f));
                    float tY = Mathf.Clamp01(y / (float)size);

                    Color outlineCol = new Color32(42, 18, 4, 255);
                    Color lipCol = new Color32(180, 62, 10, 255);
                    Color goldRing = new Color32(255, 224, 96, 255);
                    Color topFace = new Color32(255, 206, 42, 255);
                    Color botFace = new Color32(246, 104, 14, 255);

                    Color col = lipCol;
                    if (rLip < outerR - 12f)
                    {
                        col = Color.Lerp(botFace, topFace, Mathf.Clamp01((dy + 90f) / 180f));
                        // Crisp curved top glossy highlight
                        float specDist = Mathf.Sqrt(dx * dx * 0.55f + (dy - 58f) * (dy - 58f) * 1.9f);
                        float spec = Mathf.Clamp01((44f - specDist) / 18f) * 0.42f;
                        col = Color.Lerp(col, Color.white, spec);
                    }
                    else if (rLip < outerR - 5f)
                    {
                        col = Color.Lerp(new Color32(240, 142, 20, 255), goldRing, tY);
                    }

                    // Crisp bright outer gold ring near edge
                    float ringRim = Mathf.Clamp01(1f - Mathf.Abs(r - (outerR - 7f)) / 4.5f);
                    col = Color.Lerp(col, goldRing, ringRim * 0.65f);

                    // Dark crisp outer outline
                    float outline = Mathf.Clamp01((r - (outerR - 5.0f)) / 1.5f);
                    col = Color.Lerp(col, outlineCol, outline);

                    tex.SetPixel(x, y, new Color(col.r, col.g, col.b, alpha));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void WriteBevelSquareButton(string path, int size, Color topCol, Color botCol, Color lipCol)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
            Vector2 half = new Vector2(size * 0.42f, size * 0.42f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c.x;
                    float dy = y + 0.5f - c.y;
                    float d = SdfRoundedBox(new Vector2(dx, dy), half, 22f);
                    float a = Mathf.Clamp01(0.5f - (d - 4f));
                    if (a <= 0.001f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float dFace = SdfRoundedBox(new Vector2(dx, dy - 4f), half - new Vector2(4f, 6f), 18f);
                    Color col = lipCol;
                    if (dFace < 0f)
                    {
                        float tY = Mathf.Clamp01((dy + half.y) / (half.y * 2f));
                        col = Color.Lerp(botCol, topCol, tY);
                        float sheen = Mathf.SmoothStep(0.56f, 0.92f, tY) * 0.25f;
                        col = Color.Lerp(col, Color.white, sheen);
                    }

                    float outline = Mathf.Clamp01((d + 0.5f) / 1.5f);
                    col = Color.Lerp(col, new Color32(10, 18, 42, 255), outline);

                    tex.SetPixel(x, y, new Color(col.r, col.g, col.b, a));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void WriteOutlinedCrosshair(string path, int size)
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

                    // Four tight clean arc segments + crisp center dot
                    bool inGap = (adx < 14f && ady > 26f) || (ady < 14f && adx > 26f);
                    float arcDist = inGap ? 999f : Mathf.Abs(r - 48f);
                    float dotDist = r - 7.5f;

                    float whiteArc = Mathf.Clamp01((5.5f - arcDist) / 1.5f);
                    float darkArc = Mathf.Clamp01((9.0f - arcDist) / 1.5f);

                    float whiteDot = Mathf.Clamp01((1.5f - dotDist) / 1.5f);
                    float darkDot = Mathf.Clamp01((5.0f - dotDist) / 1.5f);

                    float whiteM = Mathf.Max(whiteArc, whiteDot);
                    float darkM = Mathf.Max(darkArc, darkDot);

                    if (darkM <= 0.001f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    // Dark crisp border for visibility on bright windows + pure white tintable core
                    Color col = Color.Lerp(new Color32(10, 16, 34, 245), Color.white, whiteM);
                    tex.SetPixel(x, y, new Color(col.r, col.g, col.b, darkM));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void WriteStarIcon(string path, int size)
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
                    float ang = Mathf.Atan2(dy, dx) - Mathf.PI * 0.5f;
                    float sector = Mathf.Cos(Mathf.Repeat(ang + Mathf.PI / 5f, Mathf.PI * 2f / 5f) - Mathf.PI / 5f);
                    float starR = Mathf.Lerp(17f, 40f, Mathf.Pow(Mathf.Clamp01((sector - 0.80f) / 0.20f), 0.7f));
                    float d = r - starR;

                    float a = Mathf.Clamp01(0.5f - (d - 4.5f));
                    if (a <= 0.001f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float tY = Mathf.Clamp01(y / (float)size);
                    Color fill = Color.Lerp(new Color32(245, 158, 11, 255), new Color32(255, 232, 82, 255), tY);
                    float outline = Mathf.Clamp01((d + 0.5f) / 1.5f);
                    Color col = Color.Lerp(fill, new Color32(66, 32, 6, 255), outline);
                    tex.SetPixel(x, y, new Color(col.r, col.g, col.b, a));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void WriteFlameIcon(string path, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - c) / (size * 0.34f);
                    float ny = (y + 0.5f - (size * 0.42f)) / (size * 0.42f);
                    // Tapered teardrop flame shape
                    float width = ny > 0f ? Mathf.Clamp01(1f - ny * 0.92f) : Mathf.Sqrt(Mathf.Clamp01(1f - (ny * 1.6f) * (ny * 1.6f)));
                    float d = Mathf.Abs(nx) - width;
                    if (ny > 1.05f || ny < -0.62f) d = 1f;

                    float a = Mathf.Clamp01(0.5f - (d * 18f - 3.5f));
                    if (a <= 0.001f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    Color outer = Color.Lerp(new Color32(239, 68, 68, 255), new Color32(251, 146, 60, 255), Mathf.Clamp01((ny + 0.5f) * 0.7f));
                    float innerDist = Mathf.Sqrt(nx * nx * 2.4f + (ny + 0.1f) * (ny + 0.1f) * 1.4f);
                    Color col = Color.Lerp(new Color32(255, 240, 110, 255), outer, Mathf.Clamp01((innerDist - 0.18f) * 2.5f));
                    float outline = Mathf.Clamp01((d * 18f + 0.5f) / 1.5f);
                    col = Color.Lerp(col, new Color32(60, 14, 12, 255), outline);
                    tex.SetPixel(x, y, new Color(col.r, col.g, col.b, a));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void WriteArcadeBackdrop(string path, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2(w * 0.5f, h * 0.55f);
            float maxDist = new Vector2(w * 0.65f, h * 0.6f).magnitude;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center) / maxDist;
                    float t = Mathf.Clamp01(dist);
                    Color inner = new Color32(28, 86, 198, 255);
                    Color outer = new Color32(13, 24, 68, 255);
                    Color col = Color.Lerp(inner, outer, Mathf.Pow(t, 0.85f));

                    // Subtle diagonal arcade stripes
                    float stripe = Mathf.Sin((x * 0.14f) - (y * 0.08f));
                    if (stripe > 0.5f) col = Color.Lerp(col, Color.white, 0.03f);

                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void WriteArcadeCard(string path, int w, int h, Color topFill, Color botFill, Color borderCol)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Vector2 c = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 half = new Vector2(w * 0.46f, h * 0.44f);
            float radius = Mathf.Min(w, h) * 0.11f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - c.x;
                    float dy = y + 0.5f - c.y;
                    float d = SdfRoundedBox(new Vector2(dx, dy), half, radius);
                    float a = Mathf.Clamp01(0.5f - (d - 4.5f));
                    if (a <= 0.001f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float tY = Mathf.Clamp01(y / (float)h);
                    Color col = Color.Lerp(botFill, topFill, tY);

                    float border = Mathf.Clamp01(1f - Mathf.Abs(d + 2.5f) / 3.8f);
                    col = Color.Lerp(col, borderCol, border);

                    float outline = Mathf.Clamp01((d + 0.5f) / 1.5f);
                    col = Color.Lerp(col, new Color32(8, 12, 28, 255), outline);

                    tex.SetPixel(x, y, new Color(col.r, col.g, col.b, a));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void WriteBevelRectButton(string path, int w, int h, Color topCol, Color botCol, Color lipCol, Color borderCol)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Vector2 c = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 half = new Vector2(w * 0.45f, h * 0.42f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - c.x;
                    float dy = y + 0.5f - c.y;
                    float d = SdfRoundedBox(new Vector2(dx, dy), half, 20f);
                    float a = Mathf.Clamp01(0.5f - (d - 4.5f));
                    if (a <= 0.001f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float dFace = SdfRoundedBox(new Vector2(dx, dy - 5f), half - new Vector2(3f, 7f), 16f);
                    Color col = lipCol;
                    if (dFace < 0f)
                    {
                        float tY = Mathf.Clamp01((dy + half.y) / (half.y * 2f));
                        col = Color.Lerp(botCol, topCol, tY);
                        float sheen = Mathf.SmoothStep(0.55f, 0.92f, tY) * 0.25f;
                        col = Color.Lerp(col, Color.white, sheen);

                        float rim = Mathf.Clamp01(1f - Mathf.Abs(dFace + 1.5f) / 2.2f);
                        col = Color.Lerp(col, borderCol, rim * 0.7f);
                    }

                    float outline = Mathf.Clamp01((d + 0.5f) / 1.5f);
                    col = Color.Lerp(col, new Color32(10, 16, 36, 255), outline);

                    tex.SetPixel(x, y, new Color(col.r, col.g, col.b, a));
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }
}
