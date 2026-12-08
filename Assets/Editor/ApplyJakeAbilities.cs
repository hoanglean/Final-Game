using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using OooAdventure;

public static class ApplyJakeAbilities
{
    const string ArtDir = "Assets/Art/Shared/Jake";
    const string ShieldSheetPath = ArtDir + "/JakeShield_Sheet.png";
    const string BridgeTempSheetPath = ArtDir + "/JakeBridge_Temp_Sheet.png";
    const string BridgeCharacterPath = ArtDir + "/Jake-Cartoon-Network.png";
    const string AnchorActiveSheetPath = ArtDir + "/JakeAnchor_Active_Sheet.png";
    const string ShieldIconPath = ArtDir + "/JakeShield_Icon.png";
    const string BridgeIconPath = ArtDir + "/JakeBridge_Icon.png";

    const string ShieldAnimDir = "Assets/Animations/Shared/JakeShield";
    const string BridgeAnimDir = "Assets/Animations/Chapter03/JakeBridge";
    const string AnchorAnimDir = "Assets/Animations/Chapter03/JakeAnchor";

    const string ShieldPrefabPath = "Assets/Prefabs/Shared/Jake/JakeShield.prefab";
    const string VillageBridgePrefabPath = "Assets/Prefabs/Chapter03/Jake/JakeBridge_Village.prefab";
    const string TempBridgePrefabPath = "Assets/Prefabs/Chapter03/Jake/JakeBridge_Temp.prefab";
    const string FinnPrefabPath = "Assets/Prefabs/Shared/Player/Finn.prefab";

    const string ReportPath = "Library/ApplyJakeAbilities.txt";

    [MenuItem("Tools/Ooo Adventure/Apply Slide-Style Jake Abilities")]
    public static void ApplyAll()
    {
        try
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before running ApplyJakeAbilities.");

            foreach (var dir in new[]
            {
                ArtDir,
                ShieldAnimDir + "/Clips",
                BridgeAnimDir + "/Clips",
                AnchorAnimDir + "/Clips",
                "Assets/Prefabs/Shared/Jake",
                "Assets/Prefabs/Chapter03/Jake"
            })
                Directory.CreateDirectory(dir);

            ConfigureTagsAndLayers();
            GeneratePixelArtSprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var shieldFrames = LoadSprites(ShieldSheetPath);
            var tempBridgeFrames = LoadSprites(BridgeTempSheetPath);
            var anchorActiveFrames = LoadSprites(AnchorActiveSheetPath);
            var shieldIcon = AssetDatabase.LoadAssetAtPath<Sprite>(ShieldIconPath);
            var bridgeIcon = AssetDatabase.LoadAssetAtPath<Sprite>(BridgeIconPath);

            var shieldController = BuildShieldAnimator(shieldFrames);
            var bridgeController = BuildBridgeAnimator(tempBridgeFrames, BridgeAnimDir + "/JakeBridge_Temp.controller", "JakeBridge_Temp");
            var anchorController = BuildAnchorAnimator();

            var spriteMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/OooSpriteUnlit.mat");

            var shieldPrefab = BuildShieldPrefab(shieldFrames[0], shieldController, spriteMaterial);
            Sprite bridgeSprite = tempBridgeFrames[0];
            var villageBridgePrefab = BuildBridgePrefab(VillageBridgePrefabPath, "JakeBridge_Village", bridgeSprite, bridgeController, spriteMaterial, 6f);
            var tempBridgePrefab = BuildBridgePrefab(TempBridgePrefabPath, "JakeBridge_Temp", bridgeSprite, bridgeController, spriteMaterial, 3.2f);

            UpdateFinnPrefab(shieldPrefab, tempBridgePrefab);
            AssetDatabase.SaveAssets();

            int updatedScenes = UpdateAllGameplayScenes(shieldPrefab, villageBridgePrefab, tempBridgePrefab, anchorActiveFrames[0], anchorController, shieldIcon, bridgeIcon);
            UpdateHomeGuideScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string summary = $"PASS: Applied slide-style Jake abilities across Finn.prefab, Home.unity, and {updatedScenes} gameplay scenes. " +
                             $"Prefabs: JakeShield, JakeBridge_Village, JakeBridge_Temp. " +
                             $"Animators: JakeShield.controller, JakeBridge_Temp.controller, JakeAnchor.controller.";
            File.WriteAllText(ReportPath, summary);
            Debug.Log(summary);
        }
        catch (Exception ex)
        {
            File.WriteAllText(ReportPath, "ERROR: " + ex);
            Debug.LogException(ex);
            throw;
        }
    }

    static void ConfigureTagsAndLayers()
    {
        var tagAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0];
        var settings = new SerializedObject(tagAsset);
        var tags = settings.FindProperty("tags");
        foreach (string tag in new[] { "PlayerSword", "Enemy", "JakeShield", "JakeBridge" })
        {
            if (Enumerable.Range(0, tags.arraySize).Any(i => tags.GetArrayElementAtIndex(i).stringValue == tag)) continue;
            int index = tags.arraySize;
            tags.InsertArrayElementAtIndex(index);
            tags.GetArrayElementAtIndex(index).stringValue = tag;
        }

        var layers = settings.FindProperty("layers");
        if (LayerMask.NameToLayer("JakeShield") < 0)
        {
            int index = Enumerable.Range(8, 24).First(i => string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue));
            layers.GetArrayElementAtIndex(index).stringValue = "JakeShield";
        }
        settings.ApplyModifiedPropertiesWithoutUndo();

        int shieldLayer = LayerMask.NameToLayer("JakeShield");
        if (shieldLayer >= 0)
        {
            foreach (string ignored in new[] { "Default", "TransparentFX", "Ignore Raycast", "Water", "UI", "Ground", "Player", "Pickup", "Background", "Decor", "Foreground", "PlayerSword", "JakeShield" })
            {
                int other = LayerMask.NameToLayer(ignored);
                if (other >= 0) Physics2D.IgnoreLayerCollision(shieldLayer, other, true);
            }
            Physics2D.IgnoreLayerCollision(shieldLayer, LayerMask.NameToLayer("Enemy"), false);
            Physics2D.IgnoreLayerCollision(shieldLayer, LayerMask.NameToLayer("Projectile"), false);
        }
    }

    static void GeneratePixelArtSprites()
    {
        WriteShieldSheet(ShieldSheetPath);
        if (!File.Exists(BridgeTempSheetPath)) WriteTempBridgeSheet(BridgeTempSheetPath);
        WriteAnchorActiveSheet(AnchorActiveSheetPath);
        WriteShieldIcon(ShieldIconPath);
        WriteBridgeIcon(BridgeIconPath);

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        ImportSpriteSheet(ShieldSheetPath, 64, 64, 6, 32f, new Vector2(0.5f, 0.5f), TextureWrapMode.Clamp, "JakeShield_Sheet");
        ImportSpriteSheet(BridgeTempSheetPath, 64, 32, 4, 32f, new Vector2(0.5f, 0.5f), TextureWrapMode.Repeat, "JakeBridge_Temp_Sheet");
        ImportSpriteSheet(AnchorActiveSheetPath, 64, 64, 4, 64f, new Vector2(0.5f, 0.5f), TextureWrapMode.Clamp, "JakeAnchor_Active_Sheet");
        if (File.Exists(BridgeCharacterPath)) ImportSingleSprite(BridgeCharacterPath, 640f);
        ImportSingleSprite(ShieldIconPath, 32f);
        ImportSingleSprite(BridgeIconPath, 32f);
    }

    static void WriteShieldSheet(string path)
    {
        const int size = 64;
        const int frames = 6;
        var tex = new Texture2D(size * frames, size, TextureFormat.RGBA32, false);
        Clear(tex);

        Color goldOutline = new Color(0.86f, 0.45f, 0.05f, 0.96f);
        Color goldBright = new Color(1.00f, 0.84f, 0.22f, 0.95f);
        Color goldFill = new Color(1.00f, 0.76f, 0.18f, 0.22f);
        Color whiteFlash = new Color(1.00f, 0.98f, 0.84f, 0.98f);
        Color pawColor = new Color(1.00f, 0.82f, 0.22f, 0.72f);

        for (int f = 0; f < frames; f++)
        {
            int ox = f * size;
            float cx = 31.5f, cy = 31.5f;
            float radius = f == 0 ? 17f : (f == 1 ? 23f : (f == 5 ? 29f : 27f));
            bool blockFlash = f == 5;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle = Mathf.Atan2(dy, dx);

                    if (dist <= radius + 1.4f && dist >= radius - 1.4f)
                    {
                        bool rimHighlight = blockFlash || Mathf.Sin(angle * 2f + f * 1.3f) > 0.35f;
                        tex.SetPixel(ox + x, y, blockFlash ? whiteFlash : (rimHighlight ? goldBright : goldOutline));
                    }
                    else if (dist < radius - 1.4f && dist >= radius - 3.6f)
                    {
                        float shimmer = 0.55f + 0.35f * Mathf.Sin(angle * 3f - f * 1.4f);
                        var c = blockFlash ? new Color(1f, 0.95f, 0.65f, 0.75f) : new Color(1f, 0.84f, 0.28f, shimmer * 0.6f);
                        tex.SetPixel(ox + x, y, c);
                    }
                    else if (dist < radius - 3.6f)
                    {
                        float innerAlpha = blockFlash ? 0.42f : goldFill.a * (0.55f + 0.45f * (dist / radius));
                        tex.SetPixel(ox + x, y, new Color(goldFill.r, goldFill.g, goldFill.b, innerAlpha));
                    }
                }
            }

            // Draw Jake paw crest inside top/center of the shield bubble
            int pawScale = f == 0 ? 0 : 1;
            if (pawScale > 0)
            {
                Color pCol = blockFlash ? whiteFlash : pawColor;
                DrawDisc(tex, ox + 32, 29, 5.2f, pCol);
                DrawDisc(tex, ox + 25, 37, 2.3f, pCol);
                DrawDisc(tex, ox + 30, 40, 2.3f, pCol);
                DrawDisc(tex, ox + 35, 40, 2.3f, pCol);
                DrawDisc(tex, ox + 40, 37, 2.3f, pCol);
            }

            // Sparkle accents around the rim
            for (int s = 0; s < 4; s++)
            {
                float a = (f * 0.55f) + s * Mathf.PI * 0.5f;
                int sx = ox + Mathf.RoundToInt(cx + Mathf.Cos(a) * (radius - 1f));
                int sy = Mathf.RoundToInt(cy + Mathf.Sin(a) * (radius - 1f));
                DrawDisc(tex, sx, sy, blockFlash ? 2.6f : 1.5f, whiteFlash);
            }
        }

        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    static void WriteTempBridgeSheet(string path)
    {
        const int w = 64, h = 32, frames = 4;
        var tex = new Texture2D(w * frames, h, TextureFormat.RGBA32, false);
        Clear(tex);

        Color outline = new Color(0.42f, 0.19f, 0.04f, 1f);
        Color jakeDark = new Color(0.84f, 0.50f, 0.08f, 1f);
        Color jakeMid = new Color(0.98f, 0.72f, 0.16f, 1f);
        Color jakeLight = new Color(1.00f, 0.88f, 0.42f, 1f);
        Color sparkle = new Color(1.00f, 0.97f, 0.76f, 1f);
        Color aura = new Color(1.00f, 0.76f, 0.22f, 0.45f);

        for (int f = 0; f < frames; f++)
        {
            int ox = f * w;
            // Top surface around y = 26..30 (bottom-to-top coordinates), body y = 10..28, arch trim y = 5..10
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (y == 29 || y == 11)
                    {
                        tex.SetPixel(ox + x, y, outline);
                    }
                    else if (y > 11 && y < 29)
                    {
                        bool seam = (x % 16 == 0);
                        if (seam && y > 13 && y < 27)
                            tex.SetPixel(ox + x, y, outline);
                        else if (y >= 26)
                            tex.SetPixel(ox + x, y, ((x + f * 4) % 16 < 4) ? sparkle : jakeLight);
                        else if (y <= 14)
                            tex.SetPixel(ox + x, y, jakeDark);
                        else
                            tex.SetPixel(ox + x, y, jakeMid);
                    }
                    else if (y >= 6 && y < 11)
                    {
                        // Subtle golden arch supports beneath the bridge
                        int distEdge = Mathf.Min(x, w - 1 - x);
                        if (distEdge < 10 - (10 - y))
                            tex.SetPixel(ox + x, y, distEdge == 0 ? outline : jakeDark);
                        else if (y == 10)
                            tex.SetPixel(ox + x, y, aura);
                    }
                }
            }

            // Moving golden paw/energy pulse across planks
            int pulseX = (f * 16 + 8) % w;
            DrawDisc(tex, ox + pulseX, 20, 3.0f, jakeLight);
            DrawDisc(tex, ox + 32, 20, 3.2f, outline);
            DrawDisc(tex, ox + 32, 20, 2.2f, sparkle);
        }

        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    static void WriteAnchorActiveSheet(string path)
    {
        const int size = 64, frames = 4;
        var tex = new Texture2D(size * frames, size, TextureFormat.RGBA32, false);
        Clear(tex);

        Color stoneDark = new Color(0.24f, 0.25f, 0.30f, 1f);
        Color stoneMid = new Color(0.42f, 0.44f, 0.50f, 1f);
        Color stoneLight = new Color(0.62f, 0.64f, 0.70f, 1f);
        Color goldDark = new Color(0.86f, 0.50f, 0.08f, 1f);
        Color goldBright = new Color(1.00f, 0.85f, 0.25f, 1f);
        Color glow = new Color(1.00f, 0.94f, 0.58f, 0.95f);

        for (int f = 0; f < frames; f++)
        {
            int ox = f * size;
            // Stone pedestal base with gold trim
            for (int y = 4; y < 56; y++)
            {
                for (int x = 10; x < 54; x++)
                {
                    bool border = x == 10 || x == 53 || y == 4 || y == 55;
                    bool goldCap = y >= 48 && y <= 54;
                    bool baseFoot = y <= 12;
                    if (border) tex.SetPixel(ox + x, y, stoneDark);
                    else if (goldCap) tex.SetPixel(ox + x, y, (y == 53 || y == 52) ? goldBright : goldDark);
                    else if (baseFoot) tex.SetPixel(ox + x, y, stoneDark);
                    else tex.SetPixel(ox + x, y, (x < 16 || y > 44) ? stoneLight : stoneMid);
                }
            }

            // Glowing Jake paw print in the center (brighter on alternate frames)
            Color paw = (f % 2 == 0) ? goldBright : glow;
            DrawDisc(tex, ox + 32, 26, 7.5f, paw);
            DrawDisc(tex, ox + 22, 37, 3.2f, paw);
            DrawDisc(tex, ox + 29, 41, 3.2f, paw);
            DrawDisc(tex, ox + 36, 41, 3.2f, paw);
            DrawDisc(tex, ox + 43, 37, 3.2f, paw);

            // Animated rising golden sparkles above the pedestal
            int sy = 56 + ((f * 2) % 6);
            DrawDisc(tex, ox + 20 + f * 6, Mathf.Min(61, sy), 1.8f, glow);
            DrawDisc(tex, ox + 44 - f * 5, Mathf.Min(61, 55 + ((f + 2) % 6)), 1.6f, goldBright);
        }

        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    static void WriteShieldIcon(string path)
    {
        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Clear(tex);

        Color outline = new Color(0.36f, 0.16f, 0.03f, 1f);
        Color goldDark = new Color(0.86f, 0.50f, 0.08f, 1f);
        Color goldMid = new Color(1.00f, 0.76f, 0.18f, 1f);
        Color goldLight = new Color(1.00f, 0.93f, 0.55f, 1f);

        for (int y = 3; y <= 28; y++)
        {
            float halfW = y >= 16 ? 11f : Mathf.Lerp(1.5f, 11f, (y - 3f) / 13f);
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Abs(x - 15.5f);
                if (d > halfW + 1f) continue;
                bool border = d >= halfW - 0.5f || y == 28 || y == 3;
                if (border) tex.SetPixel(x, y, outline);
                else if (d >= halfW - 2.2f || y >= 26) tex.SetPixel(x, y, goldLight);
                else tex.SetPixel(x, y, x < 16 ? goldMid : goldDark);
            }
        }
        // Mini paw emblem inside shield
        DrawDisc(tex, 16, 14, 3.2f, outline);
        DrawDisc(tex, 12, 19, 1.4f, outline);
        DrawDisc(tex, 15, 21, 1.4f, outline);
        DrawDisc(tex, 18, 21, 1.4f, outline);
        DrawDisc(tex, 21, 19, 1.4f, outline);

        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    static void WriteBridgeIcon(string path)
    {
        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Clear(tex);

        Color outline = new Color(0.36f, 0.16f, 0.03f, 1f);
        Color goldDark = new Color(0.82f, 0.46f, 0.08f, 1f);
        Color goldMid = new Color(0.98f, 0.74f, 0.18f, 1f);
        Color goldLight = new Color(1.00f, 0.92f, 0.52f, 1f);

        // Bridge deck + posts + arch
        for (int y = 6; y <= 24; y++)
        {
            for (int x = 2; x <= 29; x++)
            {
                bool post = (x >= 3 && x <= 6 || x >= 25 && x <= 28) && y >= 6 && y <= 24;
                bool deck = y >= 13 && y <= 19;
                bool rope = y == Mathf.RoundToInt(21 - 3f * Mathf.Sin((x - 4f) / 23f * Mathf.PI)) && x >= 6 && x <= 25;
                if (post)
                {
                    bool b = x == 3 || x == 6 || x == 25 || x == 28 || y == 6 || y == 24;
                    tex.SetPixel(x, y, b ? outline : goldDark);
                }
                else if (deck)
                {
                    bool b = y == 13 || y == 19 || x == 2 || x == 29 || x % 6 == 0;
                    tex.SetPixel(x, y, b ? outline : (y >= 17 ? goldLight : goldMid));
                }
                else if (rope)
                {
                    tex.SetPixel(x, y, goldLight);
                }
            }
        }

        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    static void Clear(Texture2D tex)
    {
        var clear = new Color32[tex.width * tex.height];
        tex.SetPixels32(clear);
    }

    static void DrawDisc(Texture2D tex, int cx, int cy, float radius, Color color)
    {
        int r = Mathf.CeilToInt(radius);
        for (int y = cy - r; y <= cy + r; y++)
        {
            if (y < 0 || y >= tex.height) continue;
            for (int x = cx - r; x <= cx + r; x++)
            {
                if (x < 0 || x >= tex.width) continue;
                float dx = x - cx, dy = y - cy;
                if (dx * dx + dy * dy <= radius * radius)
                    tex.SetPixel(x, y, color);
            }
        }
    }

    static void ImportSpriteSheet(string path, int frameW, int frameH, int count, float ppu, Vector2 pivot, TextureWrapMode wrapMode, string prefix)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = ppu;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = wrapMode;
        var tis = new TextureImporterSettings();
        importer.ReadTextureSettings(tis);
        tis.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(tis);

        var factories = new SpriteDataProviderFactories();
        factories.Init();
        var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();

        var rects = new SpriteRect[count];
        for (int i = 0; i < count; i++)
        {
            rects[i] = new SpriteRect
            {
                name = $"{prefix}_{i}",
                spriteID = GUID.Generate(),
                rect = new Rect(i * frameW, 0, frameW, frameH),
                alignment = SpriteAlignment.Custom,
                pivot = pivot
            };
        }
        provider.SetSpriteRects(rects);
        provider.Apply();
        importer.SaveAndReimport();
    }

    static void ImportSingleSprite(string path, float ppu)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = ppu;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.npotScale = TextureImporterNPOTScale.None;
        var tis = new TextureImporterSettings();
        importer.ReadTextureSettings(tis);
        tis.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(tis);
        importer.SaveAndReimport();
    }

    static Sprite[] LoadSprites(string path)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<Sprite>()
            .OrderBy(s =>
            {
                int idx = s.name.LastIndexOf('_');
                return idx >= 0 && int.TryParse(s.name.Substring(idx + 1), out int n) ? n : 0;
            })
            .ToArray();
    }

    static AnimatorController BuildShieldAnimator(Sprite[] frames)
    {
        var spawnClip = CreateClip(ShieldAnimDir + "/Clips/JakeShield_Spawn.anim", false, 12);
        SetSpriteKeys(spawnClip, "Visual", new[] { (0f, frames[0]), (0.08f, frames[1]), (0.16f, frames[2]) });
        SetScaleCurve(spawnClip, "Visual", new Keyframe(0f, 0.35f), new Keyframe(0.14f, 1.08f), new Keyframe(0.24f, 1.0f));
        AnimationUtility.SetEditorCurve(spawnClip, EditorCurveBinding.FloatCurve("", typeof(CircleCollider2D), "m_Enabled"), AnimationCurve.Constant(0f, 0.24f, 1f));
        AnimationUtility.SetAnimationEvents(spawnClip, new[] { new AnimationEvent { time = 0.02f, functionName = "OnShieldSummonEvent" } });
        EditorUtility.SetDirty(spawnClip);

        var loopClip = CreateClip(ShieldAnimDir + "/Clips/JakeShield_Loop.anim", true, 12);
        SetSpriteKeys(loopClip, "Visual", new[] { (0f, frames[2]), (0.15f, frames[3]), (0.30f, frames[4]), (0.45f, frames[3]), (0.60f, frames[2]) });
        SetScaleCurve(loopClip, "Visual", new Keyframe(0f, 0.98f), new Keyframe(0.30f, 1.03f), new Keyframe(0.60f, 0.98f));
        AnimationUtility.SetEditorCurve(loopClip, EditorCurveBinding.FloatCurve("", typeof(CircleCollider2D), "m_Enabled"), AnimationCurve.Constant(0f, 0.60f, 1f));
        EditorUtility.SetDirty(loopClip);

        var blockClip = CreateClip(ShieldAnimDir + "/Clips/JakeShield_Block.anim", false, 12);
        SetSpriteKeys(blockClip, "Visual", new[] { (0f, frames[5]), (0.08f, frames[4]), (0.18f, frames[2]) });
        SetScaleCurve(blockClip, "Visual", new Keyframe(0f, 1.18f), new Keyframe(0.10f, 1.06f), new Keyframe(0.20f, 1.0f));
        AnimationUtility.SetEditorCurve(blockClip, EditorCurveBinding.FloatCurve("", typeof(CircleCollider2D), "m_Enabled"), AnimationCurve.Constant(0f, 0.20f, 1f));
        AnimationUtility.SetAnimationEvents(blockClip, new[] { new AnimationEvent { time = 0f, functionName = "OnShieldBlockEvent" } });
        EditorUtility.SetDirty(blockClip);

        var expireClip = CreateClip(ShieldAnimDir + "/Clips/JakeShield_Expire.anim", true, 12);
        SetSpriteKeys(expireClip, "Visual", new[] { (0f, frames[2]), (0.12f, frames[4]), (0.24f, frames[2]) });
        AnimationUtility.SetEditorCurve(expireClip, EditorCurveBinding.FloatCurve("Visual", typeof(SpriteRenderer), "m_Color.a"),
            new AnimationCurve(new Keyframe(0f, 0.95f), new Keyframe(0.12f, 0.30f), new Keyframe(0.24f, 0.95f)));
        AnimationUtility.SetEditorCurve(expireClip, EditorCurveBinding.FloatCurve("", typeof(CircleCollider2D), "m_Enabled"), AnimationCurve.Constant(0f, 0.24f, 1f));
        EditorUtility.SetDirty(expireClip);

        string controllerPath = ShieldAnimDir + "/JakeShield.controller";
        if (File.Exists(controllerPath)) AssetDatabase.DeleteAsset(controllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("Block", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Expiring", AnimatorControllerParameterType.Bool);

        var sm = controller.layers[0].stateMachine;
        var spawnState = sm.AddState("Spawn"); spawnState.motion = spawnClip;
        var loopState = sm.AddState("Loop"); loopState.motion = loopClip;
        var blockState = sm.AddState("Block"); blockState.motion = blockClip;
        var expireState = sm.AddState("Expire"); expireState.motion = expireClip;
        sm.defaultState = spawnState;

        var tSpawnLoop = spawnState.AddTransition(loopState);
        tSpawnLoop.hasExitTime = true; tSpawnLoop.exitTime = 0.95f; tSpawnLoop.duration = 0f;

        var tAnyBlock = sm.AddAnyStateTransition(blockState);
        tAnyBlock.AddCondition(AnimatorConditionMode.If, 0, "Block");
        tAnyBlock.hasExitTime = false; tAnyBlock.duration = 0f;

        var tBlockLoop = blockState.AddTransition(loopState);
        tBlockLoop.hasExitTime = true; tBlockLoop.exitTime = 0.95f; tBlockLoop.duration = 0f;

        var tLoopExpire = loopState.AddTransition(expireState);
        tLoopExpire.AddCondition(AnimatorConditionMode.If, 0, "Expiring");
        tLoopExpire.hasExitTime = false; tLoopExpire.duration = 0f;

        var tExpireLoop = expireState.AddTransition(loopState);
        tExpireLoop.AddCondition(AnimatorConditionMode.IfNot, 0, "Expiring");
        tExpireLoop.hasExitTime = false; tExpireLoop.duration = 0f;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    static AnimatorController BuildBridgeAnimator(Sprite[] tempFrames, string controllerPath, string clipPrefix)
    {
        var buildClip = CreateClip($"{BridgeAnimDir}/Clips/{clipPrefix}_Build.anim", false, 24);
        AnimationUtility.SetEditorCurve(buildClip, EditorCurveBinding.FloatCurve("Visual", typeof(Transform), "m_LocalScale.x"),
            new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.22f, 1.04f), new Keyframe(0.32f, 1.0f)));
        AnimationUtility.SetEditorCurve(buildClip, EditorCurveBinding.FloatCurve("Visual", typeof(Transform), "m_LocalScale.y"),
            new AnimationCurve(new Keyframe(0f, 0.72f), new Keyframe(0.20f, 1.08f), new Keyframe(0.32f, 1.0f)));
        AnimationUtility.SetEditorCurve(buildClip, EditorCurveBinding.FloatCurve("Visual", typeof(Transform), "m_LocalScale.z"),
            AnimationCurve.Constant(0f, 0.32f, 1f));
        // Keyframe collider activation matching Slide 5.1 technique
        var colCurve = new AnimationCurve(
            new Keyframe(0f, 0f, float.PositiveInfinity, float.PositiveInfinity),
            new Keyframe(0.14f, 1f, float.PositiveInfinity, float.PositiveInfinity),
            new Keyframe(0.32f, 1f, float.PositiveInfinity, float.PositiveInfinity));
        AnimationUtility.SetEditorCurve(buildClip, EditorCurveBinding.FloatCurve("", typeof(BoxCollider2D), "m_Enabled"), colCurve);
        if (tempFrames != null && tempFrames.Length >= 4)
            SetSpriteKeys(buildClip, "Visual/Sprite", new[] { (0f, tempFrames[0]), (0.10f, tempFrames[1]), (0.20f, tempFrames[2]), (0.30f, tempFrames[3]) });
        AnimationUtility.SetAnimationEvents(buildClip, new[] { new AnimationEvent { time = 0.02f, functionName = "OnBridgeBuildEvent" } });
        EditorUtility.SetDirty(buildClip);

        var idleClip = CreateClip($"{BridgeAnimDir}/Clips/{clipPrefix}_Idle.anim", true, 12);
        SetScaleCurve(idleClip, "Visual", new Keyframe(0f, 1f), new Keyframe(0.6f, 1f));
        AnimationUtility.SetEditorCurve(idleClip, EditorCurveBinding.FloatCurve("", typeof(BoxCollider2D), "m_Enabled"), AnimationCurve.Constant(0f, 0.6f, 1f));
        if (tempFrames != null && tempFrames.Length >= 4)
            SetSpriteKeys(idleClip, "Visual/Sprite", new[] { (0f, tempFrames[0]), (0.15f, tempFrames[1]), (0.30f, tempFrames[2]), (0.45f, tempFrames[3]), (0.60f, tempFrames[0]) });
        EditorUtility.SetDirty(idleClip);

        var despawnClip = CreateClip($"{BridgeAnimDir}/Clips/{clipPrefix}_Despawn.anim", false, 12);
        AnimationUtility.SetEditorCurve(despawnClip, EditorCurveBinding.FloatCurve("Visual/Sprite", typeof(SpriteRenderer), "m_Color.a"),
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.16f, 0.3f), new Keyframe(0.32f, 1f), new Keyframe(0.48f, 0.25f), new Keyframe(0.64f, 0.9f), new Keyframe(0.85f, 0f)));
        AnimationUtility.SetEditorCurve(despawnClip, EditorCurveBinding.FloatCurve("Visual", typeof(Transform), "m_LocalScale.y"),
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.65f, 1f), new Keyframe(0.85f, 0.1f)));
        AnimationUtility.SetEditorCurve(despawnClip, EditorCurveBinding.FloatCurve("", typeof(BoxCollider2D), "m_Enabled"),
            new AnimationCurve(new Keyframe(0f, 1f, float.PositiveInfinity, float.PositiveInfinity), new Keyframe(0.75f, 0f, float.PositiveInfinity, float.PositiveInfinity)));
        if (tempFrames != null && tempFrames.Length >= 4)
            ConfigureTemporaryBridgeMotion(buildClip, idleClip, despawnClip, tempFrames);
        EditorUtility.SetDirty(despawnClip);

        if (File.Exists(controllerPath)) AssetDatabase.DeleteAsset(controllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("Despawn", AnimatorControllerParameterType.Trigger);

        var sm = controller.layers[0].stateMachine;
        var buildState = sm.AddState("Build"); buildState.motion = buildClip;
        var idleState = sm.AddState("Idle"); idleState.motion = idleClip;
        var despawnState = sm.AddState("Despawn"); despawnState.motion = despawnClip;
        sm.defaultState = buildState;

        var tBuildIdle = buildState.AddTransition(idleState);
        tBuildIdle.hasExitTime = true; tBuildIdle.exitTime = 0.95f; tBuildIdle.duration = 0f;

        var tIdleDespawn = idleState.AddTransition(despawnState);
        tIdleDespawn.AddCondition(AnimatorConditionMode.If, 0, "Despawn");
        tIdleDespawn.hasExitTime = false; tIdleDespawn.duration = 0f;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    static void ConfigureTemporaryBridgeMotion(AnimationClip build, AnimationClip idle, AnimationClip retract, Sprite[] frames)
    {
        const float built = .42f;
        const float startRetraction = .62f;
        const float endRetraction = .85f;

        SetBridgeStretch(build,
            new AnimationCurve(new Keyframe(0f,.105f), new Keyframe(.1f,.1f),
                new Keyframe(.22f,.55f), new Keyframe(.34f,.92f), new Keyframe(built,1f)),
            new AnimationCurve(new Keyframe(0f,.95f),new Keyframe(.1f,.72f),
                new Keyframe(.24f,1.05f),new Keyframe(built,1f)), built);
        SetSpriteKeys(build,"Visual/Sprite",new[]{(0f,frames[0]),(.16f,frames[1]),(.31f,frames[2]),(built,frames[2])});
        SetBridgeCollider(build,false,.40f,true,built);

        SetBridgeStretch(idle,AnimationCurve.Constant(0,.60f,1f),AnimationCurve.Constant(0,.60f,1f),.60f);
        SetSpriteKeys(idle,"Visual/Sprite",new[]{(0f,frames[2]),(.30f,frames[3]),(.60f,frames[2])});

        SetBridgeStretch(retract,
            new AnimationCurve(new Keyframe(0f,1f),new Keyframe(startRetraction,1f),
                new Keyframe(.77f,.46f),new Keyframe(endRetraction,.09f)),
            new AnimationCurve(new Keyframe(0f,1f),new Keyframe(startRetraction,1f),
                new Keyframe(.80f,.68f),new Keyframe(endRetraction,.55f)),endRetraction);
        SetBridgeCollider(retract,true,startRetraction,false,endRetraction);
        SetSpriteKeys(retract,"Visual/Sprite",new[]{(0f,frames[2]),(.70f,frames[1]),(.81f,frames[0])});

        var opaqueBuild = AnimationCurve.Constant(0,built,1f);
        var opaqueIdle = AnimationCurve.Constant(0,.60f,1f);
        var fade = new AnimationCurve(new Keyframe(0,1f),new Keyframe(.18f,.57f),
            new Keyframe(.36f,1f),new Keyframe(.55f,.58f),new Keyframe(.71f,.9f),new Keyframe(endRetraction,0f));
        foreach (var path in new[]{"Visual/Sprite", "Visual/Jake"})
        {
            var opacity = EditorCurveBinding.FloatCurve(path,typeof(SpriteRenderer),"m_Color.a");
            AnimationUtility.SetEditorCurve(build,opacity,opaqueBuild);
            AnimationUtility.SetEditorCurve(idle,opacity,opaqueIdle);
            AnimationUtility.SetEditorCurve(retract,opacity,fade);
        }
        EditorUtility.SetDirty(build);
        EditorUtility.SetDirty(idle);
        EditorUtility.SetDirty(retract);
    }

    static void SetBridgeStretch(AnimationClip clip, AnimationCurve length, AnimationCurve thickness, float duration)
    {
        AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Visual",typeof(Transform),"m_LocalScale.x"),length);
        AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Visual",typeof(Transform),"m_LocalScale.y"),thickness);
        // Jake follows the leading end of Visual, but his face keeps its own proportions.
        int samples = Mathf.CeilToInt(duration * 48f);
        var faceWidth = new AnimationCurve();
        for (int i=0;i<=samples;i++)
        {
            float time = duration * i / samples;
            faceWidth.AddKey(time,1f / Mathf.Max(.08f,length.Evaluate(time)));
        }
        AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Visual/Jake",typeof(Transform),"m_LocalScale.x"),faceWidth);
    }

    static void SetBridgeCollider(AnimationClip clip,bool startsEnabled,float changeAt,bool endsEnabled,float duration)
    {
        var enabled = new AnimationCurve(
            new Keyframe(0,startsEnabled ? 1 : 0,float.PositiveInfinity,float.PositiveInfinity),
            new Keyframe(changeAt,endsEnabled ? 1 : 0,float.PositiveInfinity,float.PositiveInfinity),
            new Keyframe(duration,endsEnabled ? 1 : 0,float.PositiveInfinity,float.PositiveInfinity));
        AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("",typeof(BoxCollider2D),"m_Enabled"),enabled);
    }

    static AnimatorController BuildAnchorAnimator()
    {
        var idleClip = CreateClip(AnchorAnimDir + "/Clips/JakeAnchor_Idle.anim", true, 12);
        AnimationUtility.SetEditorCurve(idleClip, EditorCurveBinding.FloatCurve("", typeof(SpriteRenderer), "m_Color.r"),
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.5f, 1f), new Keyframe(1f, 1f)));
        AnimationUtility.SetEditorCurve(idleClip, EditorCurveBinding.FloatCurve("", typeof(SpriteRenderer), "m_Color.g"),
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.5f, 0.95f), new Keyframe(1f, 1f)));
        AnimationUtility.SetEditorCurve(idleClip, EditorCurveBinding.FloatCurve("", typeof(SpriteRenderer), "m_Color.b"),
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.5f, 0.80f), new Keyframe(1f, 1f)));
        EditorUtility.SetDirty(idleClip);

        var activeClip = CreateClip(AnchorAnimDir + "/Clips/JakeAnchor_Activated.anim", true, 12);
        AnimationUtility.SetEditorCurve(activeClip, EditorCurveBinding.FloatCurve("", typeof(SpriteRenderer), "m_Color.r"), AnimationCurve.Constant(0f, 0.8f, 1f));
        AnimationUtility.SetEditorCurve(activeClip, EditorCurveBinding.FloatCurve("", typeof(SpriteRenderer), "m_Color.g"),
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.4f, 0.92f), new Keyframe(0.8f, 1f)));
        AnimationUtility.SetEditorCurve(activeClip, EditorCurveBinding.FloatCurve("", typeof(SpriteRenderer), "m_Color.b"),
            new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.4f, 0.45f), new Keyframe(0.8f, 0.65f)));
        AnimationUtility.SetAnimationEvents(activeClip, new[] { new AnimationEvent { time = 0.02f, functionName = "OnDeviceActivateEvent" } });
        EditorUtility.SetDirty(activeClip);

        var pulseClip = CreateClip(AnchorAnimDir + "/Clips/JakeAnchor_Pulse.anim", false, 12);
        AnimationUtility.SetEditorCurve(pulseClip, EditorCurveBinding.FloatCurve("", typeof(SpriteRenderer), "m_Color.r"), AnimationCurve.Constant(0f, 0.35f, 1f));
        AnimationUtility.SetEditorCurve(pulseClip, EditorCurveBinding.FloatCurve("", typeof(SpriteRenderer), "m_Color.g"),
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.15f, 0.9f), new Keyframe(0.35f, 1f)));
        AnimationUtility.SetEditorCurve(pulseClip, EditorCurveBinding.FloatCurve("", typeof(SpriteRenderer), "m_Color.b"),
            new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.15f, 0.25f), new Keyframe(0.35f, 1f)));
        AnimationUtility.SetAnimationEvents(pulseClip, new[] { new AnimationEvent { time = 0.02f, functionName = "OnDeviceActivateEvent" } });
        EditorUtility.SetDirty(pulseClip);

        string controllerPath = AnchorAnimDir + "/JakeAnchor.controller";
        if (File.Exists(controllerPath)) AssetDatabase.DeleteAsset(controllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("Activated", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Pulse", AnimatorControllerParameterType.Trigger);

        var sm = controller.layers[0].stateMachine;
        var idleState = sm.AddState("Idle"); idleState.motion = idleClip;
        var activeState = sm.AddState("Activated"); activeState.motion = activeClip;
        var pulseState = sm.AddState("Pulse"); pulseState.motion = pulseClip;
        sm.defaultState = idleState;

        var tIdleAct = idleState.AddTransition(activeState);
        tIdleAct.AddCondition(AnimatorConditionMode.If, 0, "Activated");
        tIdleAct.hasExitTime = false; tIdleAct.duration = 0f;

        var tIdlePulse = idleState.AddTransition(pulseState);
        tIdlePulse.AddCondition(AnimatorConditionMode.If, 0, "Pulse");
        tIdlePulse.hasExitTime = false; tIdlePulse.duration = 0f;

        var tPulseIdle = pulseState.AddTransition(idleState);
        tPulseIdle.hasExitTime = true; tPulseIdle.exitTime = 0.95f; tPulseIdle.duration = 0f;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    static AnimationClip CreateClip(string path, bool loop, float frameRate)
    {
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        var clip = new AnimationClip { frameRate = frameRate };
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    static void SetSpriteKeys(AnimationClip clip, string path, (float time, Sprite sprite)[] keys)
    {
        var binding = EditorCurveBinding.PPtrCurve(path, typeof(SpriteRenderer), "m_Sprite");
        var keyframes = keys.Select(k => new ObjectReferenceKeyframe { time = k.time, value = k.sprite }).ToArray();
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);
    }

    static void SetScaleCurve(AnimationClip clip, string path, params Keyframe[] keys)
    {
        var curve = new AnimationCurve(keys);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalScale.x"), curve);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalScale.y"), curve);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalScale.z"), AnimationCurve.Constant(0f, keys.Last().time, 1f));
    }

    static JakeShieldBehaviour BuildShieldPrefab(Sprite initialSprite, AnimatorController controller, Material spriteMaterial)
    {
        var root = new GameObject("JakeShield");
        root.tag = "JakeShield";
        root.layer = LayerMask.NameToLayer("JakeShield");

        var rb = root.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeAll;

        var col = root.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 1.05f;
        col.offset = Vector2.zero;

        var anim = root.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;

        var audio = root.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;

        var visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        visual.layer = root.layer;
        var sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = initialSprite;
        sr.sortingLayerName = "Entities";
        sr.sortingOrder = 12;
        if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;

        var behaviour = root.AddComponent<JakeShieldBehaviour>();
        behaviour.defaultDuration = 3f;
        behaviour.animator = anim;
        behaviour.visualRenderer = sr;
        behaviour.audioSource = audio;

        var saved = PrefabUtility.SaveAsPrefabAsset(root, ShieldPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return saved.GetComponent<JakeShieldBehaviour>();
    }

    static JakeBridgeBehaviour BuildBridgePrefab(string prefabPath, string name, Sprite sprite, AnimatorController controller, Material spriteMaterial, float defaultWidth)
    {
        var root = new GameObject(name);
        root.tag = "JakeBridge";
        root.layer = LayerMask.NameToLayer("Ground");

        var rb = root.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeAll;

        var col = root.AddComponent<BoxCollider2D>();
        col.isTrigger = false;
        col.size = new Vector2(defaultWidth, 0.36f);
        col.offset = new Vector2(defaultWidth * 0.5f, -0.18f);
        col.enabled = false; // Enabled via JakeBridge_Build.anim keyframe (Slide 5.1)

        var anim = root.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;

        var audio = root.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 1f; // Slide 7 Audio 3D
        audio.rolloffMode = AudioRolloffMode.Linear;
        audio.minDistance = 2f;
        audio.maxDistance = 16f;

        var visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        visual.layer = root.layer;

        var spriteObj = new GameObject("Sprite");
        spriteObj.transform.SetParent(visual.transform, false);
        float deckOffset = prefabPath == TempBridgePrefabPath ? -0.35f : -0.45f;
        spriteObj.transform.localPosition = new Vector3(defaultWidth * 0.5f, deckOffset, 0f);
        spriteObj.layer = root.layer;

        var sr = spriteObj.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = new Vector2(defaultWidth, 0.9f);
        sr.sortingLayerName = "Ground";
        sr.sortingOrder = 3;
        if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;

        var behaviour = root.AddComponent<JakeBridgeBehaviour>();
        behaviour.surfaceCollider = col;
        behaviour.visualRoot = visual.transform;
        behaviour.bridgeRenderer = sr;
        behaviour.animator = anim;
        behaviour.audioSource = audio;
        behaviour.spanWidth = defaultWidth;
        behaviour.direction = 1;
        AddBridgeCharacter(behaviour, spriteMaterial);

        var saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return saved.GetComponent<JakeBridgeBehaviour>();
    }

    static void AddBridgeCharacter(JakeBridgeBehaviour bridge, Material material)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(BridgeCharacterPath);
        if (sprite == null) return;

        var character = new GameObject("Jake", typeof(SpriteRenderer));
        character.layer = bridge.gameObject.layer;
        character.transform.SetParent(bridge.visualRoot, false);
        character.transform.localPosition = new Vector3(bridge.spanWidth - .25f, .18f, 0f);
        var renderer = character.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = material;
        renderer.sortingLayerID = bridge.bridgeRenderer.sortingLayerID;
        renderer.sortingOrder = bridge.bridgeRenderer.sortingOrder + 1;
        bridge.endCharacter = renderer;
    }

    static void UpdateFinnPrefab(JakeShieldBehaviour shieldPrefab, JakeBridgeBehaviour tempBridgePrefab)
    {
        var root = PrefabUtility.LoadPrefabContents(FinnPrefabPath);
        try
        {
            root.tag = "Player";
            var finn = root.GetComponent<FinnController>();

            var shieldAnchor = root.transform.Find("ShieldAnchor");
            if (shieldAnchor == null)
            {
                shieldAnchor = new GameObject("ShieldAnchor").transform;
                shieldAnchor.SetParent(root.transform, false);
            }
            shieldAnchor.localPosition = new Vector3(0f, 0.65f, 0f);

            var bridgeAnchor = root.transform.Find("BridgeSpawnAnchor");
            if (bridgeAnchor == null)
            {
                bridgeAnchor = new GameObject("BridgeSpawnAnchor").transform;
                bridgeAnchor.SetParent(root.transform, false);
            }
            bridgeAnchor.localPosition = new Vector3(0.55f, 0f, 0f);

            finn.shieldAnchor = shieldAnchor;
            finn.shieldPrefab = shieldPrefab;
            finn.shieldDuration = 3f;
            finn.shieldCooldown = 6f;
            finn.bridgeSpawnAnchor = bridgeAnchor;
            finn.tempBridgePrefab = tempBridgePrefab;
            finn.tempBridgeWidth = 3.2f;
            finn.tempBridgeDuration = 6f;
            finn.tempBridgeCooldown = 4f;

            EditorUtility.SetDirty(finn);
            PrefabUtility.SaveAsPrefabAsset(root, FinnPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static int UpdateAllGameplayScenes(
        JakeShieldBehaviour shieldPrefab,
        JakeBridgeBehaviour villageBridgePrefab,
        JakeBridgeBehaviour tempBridgePrefab,
        Sprite anchorActiveSprite,
        AnimatorController anchorController,
        Sprite shieldIcon,
        Sprite bridgeIcon)
    {
        var frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(
            "Assets/Art/Shared/Source/kenney_ui-pack-pixel-adventure/Tiles/Small tiles/Thick outline/tile_0012.png");
        var fillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(
            "Assets/Art/Shared/Source/kenney_ui-pack-pixel-adventure/Tiles/Small tiles/Thick outline/tile_0093.png");
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

        var scenePaths = Directory.GetFiles("Assets/Scenes", "*.unity", SearchOption.AllDirectories)
            .Select(p => p.Replace('\\', '/'))
            .Where(p => !p.EndsWith("/Home.unity", StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p)
            .ToArray();

        foreach (string scenePath in scenePaths)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            string sceneName = scene.name;

            var finn = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FinnController>(true)).FirstOrDefault();
            if (finn != null)
            {
                finn.gameObject.tag = "Player";
                if (finn.shieldPrefab == null) finn.shieldPrefab = shieldPrefab;
                if (finn.tempBridgePrefab == null) finn.tempBridgePrefab = tempBridgePrefab;
                if (finn.shieldAnchor == null) finn.shieldAnchor = finn.transform.Find("ShieldAnchor");
                if (finn.bridgeSpawnAnchor == null) finn.bridgeSpawnAnchor = finn.transform.Find("BridgeSpawnAnchor");
                EditorUtility.SetDirty(finn);
            }

            var canvas = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Canvas>(true)).FirstOrDefault();
            if (canvas != null && finn != null)
            {
                BuildOrReplaceJakeHud(canvas.transform, finn, frameSprite, fillSprite, font, shieldIcon, bridgeIcon);
            }

            foreach (var device in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LevelDevice>(true)).ToArray())
            {
                UpgradeLevelDevice(device, villageBridgePrefab, anchorActiveSprite, anchorController);
            }

            if (sceneName.StartsWith("C3_"))
                UpdateChapter3SignMessages(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        return scenePaths.Length;
    }

    static void UpgradeLevelDevice(LevelDevice device, JakeBridgeBehaviour bridgePrefab, Sprite anchorActiveSprite, AnimatorController anchorController)
    {
        // Trigger 2D + Kinematic Rigidbody2D (Slide 5.1 & 6.2)
        var rb = device.GetComponent<Rigidbody2D>();
        if (rb == null) rb = device.gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeAll;

        var box = device.GetComponent<BoxCollider2D>();
        if (box == null) box = device.gameObject.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        float sx = Mathf.Max(0.2f, Mathf.Abs(device.transform.lossyScale.x));
        float sy = Mathf.Max(0.2f, Mathf.Abs(device.transform.lossyScale.y));
        box.size = new Vector2(3.6f / sx, 2.8f / sy);
        box.offset = Vector2.zero;

        // 3D AudioSource ready for Slide 7
        var audio = device.GetComponent<AudioSource>();
        if (audio == null) audio = device.gameObject.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 1f;
        audio.rolloffMode = AudioRolloffMode.Linear;
        audio.minDistance = 2f;
        audio.maxDistance = 16f;
        device.audioSource = audio;

        if (device.kind == LevelDevice.Kind.Bridge || device.kind == LevelDevice.Kind.Shield)
        {
            var anim = device.GetComponent<Animator>();
            if (anim == null) anim = device.gameObject.AddComponent<Animator>();
            anim.runtimeAnimatorController = anchorController;
            device.animator = anim;
        }

        if (device.kind == LevelDevice.Kind.Bridge)
        {
            device.activeSprite = anchorActiveSprite;
            device.bridgePrefab = bridgePrefab;
            device.bridgeDirection = 1;

            var spawnPoint = device.transform.Find("BridgeSpawnPoint");
            if (device.target != null)
            {
                var oldBridge = device.target;
                var oldCol = oldBridge.GetComponent<BoxCollider2D>();
                Vector3 spawnWorldPos;
                float width = 6f;
                if (oldCol != null)
                {
                    // Temporarily inspect world collider position cleanly
                    Vector3 worldCenter = oldBridge.transform.TransformPoint(oldCol.offset);
                    width = Mathf.Max(2f, oldCol.size.x * Mathf.Abs(oldBridge.transform.lossyScale.x));
                    float height = oldCol.size.y * Mathf.Abs(oldBridge.transform.lossyScale.y);
                    spawnWorldPos = new Vector3(worldCenter.x - width * 0.5f, worldCenter.y + height * 0.5f, 0f);
                }
                else
                {
                    spawnWorldPos = oldBridge.transform.position;
                }

                if (spawnPoint == null)
                {
                    spawnPoint = new GameObject("BridgeSpawnPoint").transform;
                    spawnPoint.SetParent(device.transform, false);
                }
                spawnPoint.position = spawnWorldPos;
                device.spawnPoint = spawnPoint;
                device.bridgeWidth = width;
                device.target = null;
                UnityEngine.Object.DestroyImmediate(oldBridge);
            }
            else if (spawnPoint != null)
            {
                device.spawnPoint = spawnPoint;
            }
        }
        else if (device.kind == LevelDevice.Kind.Shield)
        {
            device.shieldBoostDuration = 4f;
        }

        EditorUtility.SetDirty(device);
    }

    static void UpdateChapter3SignMessages(Scene scene)
    {
        foreach (var pickup in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<WorldPickup>(true)))
        {
            if (pickup.kind != WorldPickup.Kind.Sign || string.IsNullOrEmpty(pickup.message)) continue;
            string updated = pickup.message;
            if (updated.Contains("trụ dấu chân") || updated.Contains("khe thành"))
            {
                updated = updated.Replace("nhấn E", "nhấn K").Replace("Nhấn E", "Nhấn K");
                if (!updated.Contains("Q"))
                    updated += "\n(Nhấn K mọi lúc để duỗi cầu tạm • Nhấn Q để dựng khiên Jake!)";
            }
            else if (updated.Contains("trụ khiên"))
            {
                updated = "Jake: Nhấn Q bất kỳ lúc nào để dựng khiên bảo vệ! Hoặc nhấn E ở trụ khiên để nạp đầy tức thì (4 giây).";
            }

            if (updated != pickup.message)
            {
                pickup.message = updated;
                EditorUtility.SetDirty(pickup);
            }
        }
    }

    static void BuildOrReplaceJakeHud(Transform canvas, FinnController finn, Sprite frameSprite, Sprite fillSprite, TMP_FontAsset font, Sprite shieldIcon, Sprite bridgeIcon)
    {
        var existing = canvas.Find("Jake Skill HUD");
        if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);

        int uiLayer = LayerMask.NameToLayer("UI");
        var root = new GameObject("Jake Skill HUD", typeof(RectTransform), typeof(JakeSkillHud));
        root.layer = uiLayer;
        var rootRect = (RectTransform)root.transform;
        rootRect.SetParent(canvas, false);
        rootRect.anchorMin = rootRect.anchorMax = new Vector2(0f, 1f);
        rootRect.pivot = new Vector2(0f, 1f);
        rootRect.anchoredPosition = new Vector2(28f, -126f);
        rootRect.sizeDelta = new Vector2(326f, 118f);

        var hud = root.GetComponent<JakeSkillHud>();
        hud.player = finn;

        // Place right behind Menu Overlay so Pause/Result panels cover the HUD cleanly
        var overlay = canvas.Find("Menu Overlay");
        if (overlay != null) rootRect.SetSiblingIndex(overlay.GetSiblingIndex());

        hud.shieldSlot = CreateSkillSlot(rootRect, "Shield Slot", 0f, "[Q] KHIÊN JAKE", shieldIcon, frameSprite, fillSprite, font, uiLayer, out hud.shieldFill, out hud.shieldStatusText);
        hud.bridgeSlot = CreateSkillSlot(rootRect, "Bridge Slot", -60f, "[K] CẦU JAKE", bridgeIcon, frameSprite, fillSprite, font, uiLayer, out hud.bridgeFill, out hud.bridgeStatusText);

        bool isCh3 = finn.CanUseJakeBridge;
        hud.bridgeSlot.SetActive(isCh3);
        EditorUtility.SetDirty(hud);
    }

    static GameObject CreateSkillSlot(
        RectTransform parent,
        string name,
        float yOffset,
        string title,
        Sprite iconSprite,
        Sprite frameSprite,
        Sprite fillSprite,
        TMP_FontAsset font,
        int uiLayer,
        out Image fillImage,
        out TMP_Text statusText)
    {
        var slot = CreatePanel(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, yOffset), new Vector2(326f, 54f),
            new Color(0.045f, 0.09f, 0.16f, 0.92f), frameSprite, uiLayer);

        var iconFrame = CreatePanel(slot.rectTransform, "Icon", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(36f, 36f),
            Color.white, iconSprite, uiLayer);
        iconFrame.preserveAspect = true;

        CreateLabel(slot.rectTransform, "Title", title, 13, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(56f, -6f), new Vector2(150f, 20f),
            new Color(1f, 0.85f, 0.42f), font, TextAlignmentOptions.MidlineLeft, uiLayer);

        statusText = CreateLabel(slot.rectTransform, "Status", "Sẵn sàng", 12, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -6f), new Vector2(104f, 20f),
            Color.white, font, TextAlignmentOptions.MidlineRight, uiLayer);

        CreatePanel(slot.rectTransform, "Track", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(56f, 10f), new Vector2(256f, 14f),
            new Color(0.10f, 0.15f, 0.22f, 1f), null, uiLayer);

        fillImage = CreatePanel(slot.rectTransform, "Fill", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(58f, 12f), new Vector2(252f, 10f),
            new Color(1f, 0.78f, 0.28f, 1f), fillSprite, uiLayer);
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = 0;
        fillImage.fillAmount = 1f;

        return slot.gameObject;
    }

    static Image CreatePanel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color, Sprite sprite, int uiLayer)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = uiLayer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.sprite = sprite;
        img.raycastTarget = false;
        if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
        return img;
    }

    static TMP_Text CreateLabel(Transform parent, string name, string value, int size, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 bounds, Color color, TMP_FontAsset font, TextAlignmentOptions align, int uiLayer)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.layer = uiLayer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = pos;
        rect.sizeDelta = bounds;
        var label = go.GetComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = size;
        label.fontStyle = FontStyles.Bold;
        label.text = value;
        label.color = color;
        label.alignment = align;
        label.raycastTarget = false;
        return label;
    }

    static void UpdateHomeGuideScene()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Home.unity", OpenSceneMode.Single);
        var menu = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<HomeMenu>(true)).FirstOrDefault();
        if (menu == null) return;

        var so = new SerializedObject(menu);
        var guidePanelObj = so.FindProperty("guidePanel").objectReferenceValue as GameObject;
        if (guidePanelObj == null) return;

        var allTexts = guidePanelObj.GetComponentsInChildren<TMP_Text>(true);
        var eKeyText = allTexts.FirstOrDefault(t => t.text.Trim() == "E");
        if (eKeyText == null) return;

        Transform rowTemplate = eKeyText.transform.parent;
        Transform listParent = rowTemplate.parent;

        var existingQ = listParent.Find("Guide Row Q");
        if (existingQ != null) UnityEngine.Object.DestroyImmediate(existingQ.gameObject);
        var existingK = listParent.Find("Guide Row K");
        if (existingK != null) UnityEngine.Object.DestroyImmediate(existingK.gameObject);

        // Identify existing control rows (children containing >= 2 TMP_Text labels: key + description)
        var existingRows = new List<RectTransform>();
        for (int i = 0; i < listParent.childCount; i++)
        {
            var child = listParent.GetChild(i) as RectTransform;
            if (child != null && child.GetComponentsInChildren<TMP_Text>(true).Length >= 2)
                existingRows.Add(child);
        }

        int insertIndex = rowTemplate.GetSiblingIndex() + 1;
        var rowQ = CreateGuideRow(rowTemplate, listParent, insertIndex, "Guide Row Q", "Q", "Khiên Jake (mọi màn)");
        var rowK = CreateGuideRow(rowTemplate, listParent, insertIndex + 1, "Guide Row K", "K", "Cầu Jake (Chương 3)");

        var vlg = listParent.GetComponent<VerticalLayoutGroup>();
        if (vlg != null)
        {
            vlg.spacing = Mathf.Min(vlg.spacing, 8f);
            EditorUtility.SetDirty(vlg);
        }
        else if (existingRows.Count >= 2)
        {
            // Evenly redistribute all 7 rows between the original top and bottom Y positions
            var allRows = new List<RectTransform>();
            for (int i = 0; i < listParent.childCount; i++)
            {
                var child = listParent.GetChild(i) as RectTransform;
                if (child != null && child.GetComponentsInChildren<TMP_Text>(true).Length >= 2)
                    allRows.Add(child);
            }
            float topY = existingRows.Max(r => r.anchoredPosition.y) + 18f;
            float botY = existingRows.Min(r => r.anchoredPosition.y) - 18f;
            float rowHeight = Mathf.Min(existingRows[0].sizeDelta.y, Mathf.Max(34f, Mathf.Abs(topY - botY) / Mathf.Max(1, allRows.Count - 1) - 6f));
            for (int i = 0; i < allRows.Count; i++)
            {
                float t = allRows.Count > 1 ? (float)i / (allRows.Count - 1) : 0f;
                var rt = allRows[i];
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, Mathf.Lerp(topY, botY, t));
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, rowHeight);
                EditorUtility.SetDirty(rt);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static RectTransform CreateGuideRow(Transform template, Transform parent, int siblingIndex, string name, string keyLabel, string descLabel)
    {
        var clone = UnityEngine.Object.Instantiate(template.gameObject, parent);
        clone.name = name;
        clone.transform.SetSiblingIndex(siblingIndex);
        var texts = clone.GetComponentsInChildren<TMP_Text>(true);
        if (texts.Length >= 2)
        {
            texts[0].text = keyLabel;
            texts[1].text = descLabel;
            EditorUtility.SetDirty(texts[0]);
            EditorUtility.SetDirty(texts[1]);
        }
        return (RectTransform)clone.transform;
    }
}
