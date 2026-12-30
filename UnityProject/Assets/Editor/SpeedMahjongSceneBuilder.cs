using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.U2D;
using UnityEngine.UI;
using TMPro;
using SpeedMahjong.Core;
using SpeedMahjong.Unity;

namespace SpeedMahjong.Frontend.Editor
{
    /// <summary>
    /// Idempotent Editor builder that configures sprites, builds the SpriteAtlas & Noto Sans HK TMP font,
    /// creates swappable TileSet/TableTheme/SoundPack ScriptableObjects, builds TileView.prefab,
    /// and generates the 9:16 portrait MainTable.unity scene.
    /// </summary>
    public static class SpeedMahjongSceneBuilder
    {
        private const string TilesArtDir = "Assets/Art/Tiles/ClassicIvory";
        private const string TableArtDir = "Assets/Art/Table";
        private const string UiArtDir = "Assets/Art/UI";
        private const string FontsDir = "Assets/Fonts";
        private const string ThemesDir = "Assets/Themes";
        private const string PrefabsDir = "Assets/Prefabs";
        private const string ScenesDir = "Assets/Scenes";

        private static readonly string[] EnTileNames =
        {
            "1B","2B","3B","4B","5B","6B","7B","8B","9B",
            "1D","2D","3D","4D","5D","6D","7D","8D","9D",
            "E","S","W","N","RD","GD","WD"
        };

        [MenuItem("Tools/Speed Mahjong/Build MainTable Scene & Assets")]
        public static string BuildAll()
        {
            EnsureDir(ThemesDir);
            EnsureDir(PrefabsDir);
            EnsureDir(ScenesDir);

            // 1. Import TMP Essentials non-interactively if missing
            if (!AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
            {
                TMP_PackageResourceImporter.ImportResources(true, false, false);
            }

            // 2. Configure Sprite Importers
            ConfigureAllSprites();

            // 3. Build SpriteAtlas for tiles
            BuildTileSpriteAtlas();

            // 4. Create Noto Sans CJK HK Dynamic SDF Font Asset
            TMP_FontAsset hkFont = CreateOrLoadHkTmpFont();

            // 5. Create Swappable ScriptableObject Presets
            TileSetSO tileSet = CreateOrUpdateTileSet();
            TableThemeSO tableTheme = CreateOrUpdateTableTheme(hkFont);
            SoundPackSO soundPack = CreateOrLoadSoundPack();

            // 6. Create TileView Prefab
            CreateOrUpdateTileViewPrefab(tileSet, tableTheme);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 7. Build MainTable.unity 9:16 Portrait Scene (loads saved assets fresh after NewScene)
            BuildMainTableScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return "SpeedMahjong MainTable scene & theme assets built successfully.";
        }

        private static void ConfigureAllSprites()
        {
            // Keep atlas-packed tile sprites uncompressed in TextureImporter so SpriteAtlas packs full quality with zero warnings
            ConfigureFolderSprites(TilesArtDir, Vector4.zero, TextureImporterCompression.Uncompressed);
            ConfigureFolderSprites(TableArtDir, Vector4.zero, TextureImporterCompression.CompressedHQ);

            // 9-slice crisp UI sprites (128x128 with 24px corner radius -> 32px border)
            ConfigureSprite($"{UiArtDir}/ui_rounded_rect.png", new Vector4(32, 32, 32, 32), TextureImporterCompression.CompressedHQ);
            ConfigureSprite($"{UiArtDir}/ui_rounded_border.png", new Vector4(32, 32, 32, 32), TextureImporterCompression.CompressedHQ);
            ConfigureSprite($"{UiArtDir}/ui_button.png", new Vector4(32, 32, 32, 32), TextureImporterCompression.CompressedHQ);
            ConfigureSprite($"{UiArtDir}/ui_circle.png", Vector4.zero, TextureImporterCompression.CompressedHQ);
        }

        private static void ConfigureFolderSprites(string folder, Vector4 border, TextureImporterCompression compression)
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                ConfigureSprite(path, border, compression);
            }
        }

        private static void ConfigureSprite(string assetPath, Vector4 border, TextureImporterCompression compression)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }
            if (importer.spriteBorder != border)
            {
                importer.spriteBorder = border;
                dirty = true;
            }
            if (importer.textureCompression != compression)
            {
                importer.textureCompression = compression;
                dirty = true;
            }

            if (dirty) importer.SaveAndReimport();
        }

        private static void BuildTileSpriteAtlas()
        {
            string atlasPath = $"{TilesArtDir}/Atlas_ClassicIvory.spriteatlas";
            SpriteAtlas atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
            if (atlas == null)
            {
                atlas = new SpriteAtlas();
                AssetDatabase.CreateAsset(atlas, atlasPath);
            }

            SpriteAtlasPackingSettings pack = new SpriteAtlasPackingSettings
            {
                blockOffset = 1,
                padding = 4,
                enableRotation = false,
                enableTightPacking = false
            };
            atlas.SetPackingSettings(pack);

            SpriteAtlasTextureSettings tex = new SpriteAtlasTextureSettings
            {
                readable = false,
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Bilinear
            };
            atlas.SetTextureSettings(tex);

            Object folderObj = AssetDatabase.LoadAssetAtPath<Object>(TilesArtDir);
            if (folderObj != null)
            {
                Object[] existing = atlas.GetPackables();
                if (existing != null && existing.Length > 0) atlas.Remove(existing);
                atlas.Add(new[] { folderObj });
            }
            EditorUtility.SetDirty(atlas);
        }

        private static TMP_FontAsset CreateOrLoadHkTmpFont()
        {
            string assetPath = $"{FontsDir}/NotoSansCJKhk-Bold SDF.asset";
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null && existing.material != null && existing.atlasTexture != null)
            {
                return existing;
            }

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>($"{FontsDir}/NotoSansCJKhk-Bold.otf");
            if (sourceFont == null)
            {
                Debug.LogWarning("NotoSansCJKhk-Bold.otf not found; using default TMP font.");
                return TMP_Settings.defaultFontAsset;
            }

            if (existing != null) AssetDatabase.DeleteAsset(assetPath);

            // CJK sampling 44, padding 5 (~11%), 1024x1024 dynamic SDF atlas (per optimize-text-mesh-pro)
            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                44,
                5,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true);

            fontAsset.name = "NotoSansCJKhk-Bold SDF";
            SerializedObject fontSo = new SerializedObject(fontAsset);
            SerializedProperty clearProp = fontSo.FindProperty("m_ClearDynamicDataOnBuild");
            if (clearProp != null) clearProp.boolValue = true;
            fontSo.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.CreateAsset(fontAsset, assetPath);
            if (fontAsset.material != null)
            {
                fontAsset.material.name = fontAsset.name + " Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = fontAsset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        private static TileSetSO CreateOrUpdateTileSet()
        {
            string path = $"{ThemesDir}/TileSet_ClassicIvory.asset";
            TileSetSO so = AssetDatabase.LoadAssetAtPath<TileSetSO>(path);
            if (so == null)
            {
                so = ScriptableObject.CreateInstance<TileSetSO>();
                AssetDatabase.CreateAsset(so, path);
            }

            so.TileBodyNormal = LoadSprite($"{TilesArtDir}/tile_body_ivory.png");
            so.TileBodyBonus = LoadSprite($"{TilesArtDir}/tile_body_bonus.png");
            so.TileBack = LoadSprite($"{TilesArtDir}/tile_back_jade.png");
            so.BonusBadge = LoadSprite($"{TilesArtDir}/badge_bonus.png");

            so.FaceSprites = new Sprite[TileCatalog.DistinctKindCount];
            for (int k = 0; k < TileCatalog.DistinctKindCount; k++)
            {
                string file = $"{TilesArtDir}/face_{k:D2}_{EnTileNames[k]}.png";
                so.FaceSprites[k] = LoadSprite(file);
            }
            so.FallbackFace = so.FaceSprites[24]; // White Dragon frame fallback

            so.SeatWindFaceSprites = new Sprite[4];
            for (int w = 0; w < 4; w++)
            {
                int k = 18 + w;
                so.SeatWindFaceSprites[w] = LoadSprite($"{TilesArtDir}/face_{k:D2}_{EnTileNames[k]}_seat.png");
            }

            EditorUtility.SetDirty(so);
            return so;
        }

        private static TableThemeSO CreateOrUpdateTableTheme(TMP_FontAsset hkFont)
        {
            string path = $"{ThemesDir}/TableTheme_JadeGold.asset";
            TableThemeSO so = AssetDatabase.LoadAssetAtPath<TableThemeSO>(path);
            if (so == null)
            {
                so = ScriptableObject.CreateInstance<TableThemeSO>();
                AssetDatabase.CreateAsset(so, path);
            }

            so.FeltBackground = LoadSprite($"{TableArtDir}/table_felt_jade.png");
            so.RoundedRectSprite = LoadSprite($"{UiArtDir}/ui_rounded_rect.png");
            so.RoundedBorderSprite = LoadSprite($"{UiArtDir}/ui_rounded_border.png");
            so.CircleSprite = LoadSprite($"{UiArtDir}/ui_circle.png");
            so.ButtonSprite = LoadSprite($"{UiArtDir}/ui_button.png");
            so.PrimaryFont = hkFont;
            so.CompassHubBg = new Color(0.035f, 0.155f, 0.118f, 0.96f);
            so.BtnSecondaryBg = new Color(0.12f, 0.24f, 0.20f, 0.85f);
            so.BtnToggleActiveBg = new Color(0.76f, 0.54f, 0.10f, 0.45f);

            EditorUtility.SetDirty(so);
            return so;
        }

        private static SoundPackSO CreateOrLoadSoundPack()
        {
            string path = $"{ThemesDir}/SoundPack_Default.asset";
            SoundPackSO so = AssetDatabase.LoadAssetAtPath<SoundPackSO>(path);
            if (so == null)
            {
                so = ScriptableObject.CreateInstance<SoundPackSO>();
                AssetDatabase.CreateAsset(so, path);
            }
            EditorUtility.SetDirty(so);
            return so;
        }

        private static TileView CreateOrUpdateTileViewPrefab(TileSetSO tileSet, TableThemeSO theme)
        {
            string prefabPath = $"{PrefabsDir}/TileView.prefab";

            GameObject root = new GameObject("TileView", typeof(RectTransform), typeof(LayoutElement), typeof(TileView));
            RectTransform rootRt = (RectTransform)root.transform;
            rootRt.sizeDelta = new Vector2(146f, 195f);

            // VisualRoot (animated child so LayoutGroup never fights the lift tween!)
            GameObject visual = new GameObject("VisualRoot", typeof(RectTransform));
            visual.transform.SetParent(root.transform, false);
            RectTransform visualRt = (RectTransform)visual.transform;
            StretchFull(visualRt);

            // Highlight outline behind/around tile
            GameObject outlineGo = new GameObject("HighlightOutline", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            outlineGo.transform.SetParent(visual.transform, false);
            RectTransform outlineRt = (RectTransform)outlineGo.transform;
            outlineRt.anchorMin = Vector2.zero;
            outlineRt.anchorMax = Vector2.one;
            outlineRt.offsetMin = new Vector2(-6f, -6f);
            outlineRt.offsetMax = new Vector2(6f, 6f);
            UnityEngine.UI.Image outlineImg = outlineGo.GetComponent<UnityEngine.UI.Image>();
            outlineImg.sprite = theme.RoundedBorderSprite;
            outlineImg.type = UnityEngine.UI.Image.Type.Sliced;
            outlineImg.color = tileSet.SelectionOutlineColor;
            outlineImg.raycastTarget = false;
            outlineImg.enabled = false;

            // Body image + Button
            GameObject bodyGo = new GameObject("Body", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            bodyGo.transform.SetParent(visual.transform, false);
            StretchFull((RectTransform)bodyGo.transform);
            UnityEngine.UI.Image bodyImg = bodyGo.GetComponent<UnityEngine.UI.Image>();
            bodyImg.sprite = tileSet.TileBodyNormal;
            bodyImg.preserveAspect = true;
            UnityEngine.UI.Button btn = bodyGo.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bodyImg;
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 0.99f, 0.95f, 1f);
            cb.pressedColor = new Color(0.93f, 0.90f, 0.85f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = Color.white;
            btn.colors = cb;

            // Face image
            GameObject faceGo = new GameObject("Face", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            faceGo.transform.SetParent(visual.transform, false);
            StretchFull((RectTransform)faceGo.transform);
            UnityEngine.UI.Image faceImg = faceGo.GetComponent<UnityEngine.UI.Image>();
            faceImg.sprite = tileSet.FaceSprites[0];
            faceImg.preserveAspect = true;
            faceImg.raycastTarget = false;

            // Bonus badge (top-right corner)
            GameObject badgeGo = new GameObject("BonusBadge", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            badgeGo.transform.SetParent(visual.transform, false);
            RectTransform badgeRt = (RectTransform)badgeGo.transform;
            badgeRt.anchorMin = new Vector2(0.66f, 0.72f);
            badgeRt.anchorMax = new Vector2(0.97f, 0.96f);
            badgeRt.offsetMin = Vector2.zero;
            badgeRt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image badgeImg = badgeGo.GetComponent<UnityEngine.UI.Image>();
            badgeImg.sprite = tileSet.BonusBadge;
            badgeImg.preserveAspect = true;
            badgeImg.raycastTarget = false;
            badgeImg.enabled = false;

            TileView tv = root.GetComponent<TileView>();
            SerializedObject so = new SerializedObject(tv);
            so.FindProperty("visualRoot").objectReferenceValue = visualRt;
            so.FindProperty("bodyImage").objectReferenceValue = bodyImg;
            so.FindProperty("faceImage").objectReferenceValue = faceImg;
            so.FindProperty("bonusBadgeImage").objectReferenceValue = badgeImg;
            so.FindProperty("highlightOutline").objectReferenceValue = outlineImg;
            so.FindProperty("button").objectReferenceValue = btn;
            so.FindProperty("layoutElement").objectReferenceValue = root.GetComponent<LayoutElement>();
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(prefabPath, ImportAssetOptions.ForceSynchronousImport);
            GameObject loadedGo = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            return loadedGo != null ? loadedGo.GetComponent<TileView>() : null;
        }

        private static void BuildMainTableScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Reload persisted assets AFTER NewScene so Unity never invalidates their native handles
            TileSetSO tileSet = AssetDatabase.LoadAssetAtPath<TileSetSO>($"{ThemesDir}/TileSet_ClassicIvory.asset");
            TableThemeSO theme = AssetDatabase.LoadAssetAtPath<TableThemeSO>($"{ThemesDir}/TableTheme_JadeGold.asset");
            SoundPackSO soundPack = AssetDatabase.LoadAssetAtPath<SoundPackSO>($"{ThemesDir}/SoundPack_Default.asset");
            GameObject tilePrefabGo = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/TileView.prefab");
            TileView tilePrefab = tilePrefabGo != null ? tilePrefabGo.GetComponent<TileView>() : null;
            if (tileSet == null || theme == null || soundPack == null || tilePrefab == null)
            {
                throw new System.InvalidOperationException($"Missing required asset before building scene: tileSet={tileSet != null}, theme={theme != null}, soundPack={soundPack != null}, tilePrefab={tilePrefab != null}");
            }

            // 1. Main Camera
            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            Camera cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = theme.CameraBackdrop;
            camGo.transform.position = new Vector3(0, 0, -10);

            // 2. EventSystem (Input System package only -> InputSystemUIInputModule)
            GameObject esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            // 3. GameManager (SpeedMahjongManager + AudioFeedbackController)
            GameObject gmGo = new GameObject("GameManager", typeof(SpeedMahjongManager), typeof(AudioSource), typeof(AudioFeedbackController));
            SpeedMahjongManager manager = gmGo.GetComponent<SpeedMahjongManager>();
            manager.PlayerNames = new string[] { "你 You", "右家 Bot R", "對家 Bot T", "左家 Bot L" };
            manager.IsBotFlags = new bool[] { false, true, true, true };
            manager.AutoStartOnPlay = false;
            manager.DebugControlAllSeats = true;
            AudioFeedbackController audioCtrl = gmGo.GetComponent<AudioFeedbackController>();
            audioCtrl.SoundPack = soundPack;

            // 4. Portrait 9:16 Canvas (1080 x 1920)
            GameObject canvasGo = new GameObject("MainCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            // Studio dark backdrop behind 9:16 mobile stage
            GameObject studioBg = CreateImageObj("StudioBackdrop", canvasGo.transform, null, theme.CameraBackdrop, false);
            StretchFull((RectTransform)studioBg.transform);

            // Strict 9:16 Portrait Mobile Stage (fills edge-to-edge on 9:16 phones, frames cleanly on desktop!)
            GameObject stageGo = new GameObject("PhoneStage", typeof(RectTransform), typeof(AspectRatioFitter), typeof(RectMask2D));
            stageGo.transform.SetParent(canvasGo.transform, false);
            StretchFull((RectTransform)stageGo.transform);
            AspectRatioFitter stageArf = stageGo.GetComponent<AspectRatioFitter>();
            stageArf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            stageArf.aspectRatio = 9f / 16f;

            // Full-bleed Felt Background inside PhoneStage
            GameObject feltGo = CreateImageObj("FeltBackground", stageGo.transform, theme.FeltBackground, theme.FeltTint, false);
            StretchFull((RectTransform)feltGo.transform);
            UnityEngine.UI.Image feltImg = feltGo.GetComponent<UnityEngine.UI.Image>();
            feltImg.type = UnityEngine.UI.Image.Type.Simple;
            feltImg.preserveAspect = false;

            // Safe Area Container (Vertical stack: HUD | TableArena | ActionBar | PlayerDock)
            GameObject safeGo = new GameObject("SafeAreaRoot", typeof(RectTransform), typeof(SafeAreaFitter), typeof(VerticalLayoutGroup), typeof(SpeedMahjongTableUI));
            safeGo.transform.SetParent(stageGo.transform, false);
            StretchFull((RectTransform)safeGo.transform);
            VerticalLayoutGroup rootVlg = safeGo.GetComponent<VerticalLayoutGroup>();
            rootVlg.childControlWidth = true;
            rootVlg.childControlHeight = true;
            rootVlg.childForceExpandWidth = true;
            rootVlg.childForceExpandHeight = false;
            rootVlg.spacing = 0f;

            SpeedMahjongTableUI ui = safeGo.GetComponent<SpeedMahjongTableUI>();
            SerializedObject uiSo = new SerializedObject(ui);
            uiSo.FindProperty("manager").objectReferenceValue = manager;
            uiSo.FindProperty("audioFeedback").objectReferenceValue = audioCtrl;
            uiSo.FindProperty("activeTileSet").objectReferenceValue = tileSet;
            uiSo.FindProperty("activeTableTheme").objectReferenceValue = theme;
            uiSo.FindProperty("activeSoundPack").objectReferenceValue = soundPack;
            uiSo.FindProperty("tileViewPrefab").objectReferenceValue = tilePrefab;
            uiSo.FindProperty("mainCamera").objectReferenceValue = cam;
            uiSo.FindProperty("feltBackgroundImage").objectReferenceValue = feltImg;

            // ========== A. TOP HUD BAR (132px) ==========
            GameObject hudGo = CreatePanel("TopHudBar", safeGo.transform, theme.RoundedRectSprite, theme.PanelDark, 132f);
            HorizontalLayoutGroup hudHlg = GetOrAdd<HorizontalLayoutGroup>(hudGo);
            hudHlg.padding = new RectOffset(22, 22, 16, 16);
            hudHlg.spacing = 14f;
            hudHlg.childAlignment = TextAnchor.MiddleCenter;
            hudHlg.childControlWidth = true;
            hudHlg.childControlHeight = true;
            hudHlg.childForceExpandWidth = false;
            hudHlg.childForceExpandHeight = false;
            uiSo.FindProperty("hudBarImage").objectReferenceValue = hudGo.GetComponent<UnityEngine.UI.Image>();

            // Left pills (Round + Wall)
            GameObject hudLeft = new GameObject("HudLeft", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            hudLeft.transform.SetParent(hudGo.transform, false);
            LayoutElement hlLe = hudLeft.GetComponent<LayoutElement>();
            hlLe.preferredWidth = 235f;
            hlLe.flexibleWidth = 0f;
            hlLe.flexibleHeight = 0f;
            VerticalLayoutGroup hudLeftVlg = hudLeft.GetComponent<VerticalLayoutGroup>();
            hudLeftVlg.spacing = 8f;
            hudLeftVlg.childAlignment = TextAnchor.MiddleCenter;
            hudLeftVlg.childControlWidth = true;
            hudLeftVlg.childControlHeight = true;
            hudLeftVlg.childForceExpandWidth = true;
            hudLeftVlg.childForceExpandHeight = false;

            TMP_Text hudRoundText = CreatePillLabel("RoundPill", hudLeft.transform, theme, "R1 · 第1局", 25f, theme.GoldAccent, 44f);
            TMP_Text hudWallText = CreatePillLabel("WallPill", hudLeft.transform, theme, "牌山 76", 24f, theme.TextPrimary, 42f);
            uiSo.FindProperty("hudRoundText").objectReferenceValue = hudRoundText;
            uiSo.FindProperty("hudWallText").objectReferenceValue = hudWallText;

            // Center Bonus Tile Card
            GameObject bonusBox = CreateImageObj("BonusBox", hudGo.transform, theme.RoundedRectSprite, theme.BonusPillBg, false);
            bonusBox.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            LayoutElement bonusLe = bonusBox.AddComponent<LayoutElement>();
            bonusLe.preferredWidth = 215f;
            bonusLe.preferredHeight = 96f;
            HorizontalLayoutGroup bonusHlg = GetOrAdd<HorizontalLayoutGroup>(bonusBox);
            bonusHlg.padding = new RectOffset(16, 14, 10, 10);
            bonusHlg.spacing = 12f;
            bonusHlg.childAlignment = TextAnchor.MiddleCenter;
            bonusHlg.childControlWidth = true;
            bonusHlg.childControlHeight = true;
            bonusHlg.childForceExpandWidth = false;
            bonusHlg.childForceExpandHeight = false;

            TMP_Text bonusTitle = CreateTmp("BonusLabel", bonusBox.transform, theme, "寶牌\n<size=18>BONUS</size>", 26f, theme.GoldAccent, TextAlignmentOptions.MidlineRight);
            bonusTitle.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            GameObject bonusSlotGo = new GameObject("BonusTileSlot", typeof(RectTransform), typeof(LayoutElement), typeof(HorizontalLayoutGroup));
            bonusSlotGo.transform.SetParent(bonusBox.transform, false);
            LayoutElement bSlotLe = bonusSlotGo.GetComponent<LayoutElement>();
            bSlotLe.minWidth = 60f;
            bSlotLe.preferredWidth = 60f;
            bSlotLe.flexibleWidth = 0f;
            bSlotLe.preferredHeight = 78f;
            bSlotLe.flexibleHeight = 0f;
            HorizontalLayoutGroup bSlotHlg = bonusSlotGo.GetComponent<HorizontalLayoutGroup>();
            bSlotHlg.childAlignment = TextAnchor.MiddleCenter;
            bSlotHlg.childControlWidth = false;
            bSlotHlg.childControlHeight = false;
            uiSo.FindProperty("bonusTileSlot").objectReferenceValue = (RectTransform)bonusSlotGo.transform;

            // Flexible spacer
            GameObject hudSpacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            hudSpacer.transform.SetParent(hudGo.transform, false);
            hudSpacer.GetComponent<LayoutElement>().flexibleWidth = 1f;

            // Right utility buttons (透視, 四家, 音效, ?)
            GameObject hudBtns = new GameObject("HudActions", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            hudBtns.transform.SetParent(hudGo.transform, false);
            HorizontalLayoutGroup hudBtnsHlg = GetOrAdd<HorizontalLayoutGroup>(hudBtns);
            hudBtnsHlg.spacing = 10f;
            hudBtnsHlg.childAlignment = TextAnchor.MiddleRight;
            hudBtnsHlg.childControlWidth = true;
            hudBtnsHlg.childControlHeight = true;
            hudBtnsHlg.childForceExpandWidth = false;
            hudBtnsHlg.childForceExpandHeight = false;

            var (btnPeek, btnPeekBg, btnPeekText) = CreateHudButton("BtnPeek", hudBtns.transform, theme, "透視", 96f, 70f);
            var (btnCtrl, btnCtrlBg, btnCtrlText) = CreateHudButton("BtnControlAll", hudBtns.transform, theme, "四家", 96f, 70f);
            var (btnMute, btnMuteBg, btnMuteText) = CreateHudButton("BtnMute", hudBtns.transform, theme, "音效", 96f, 70f);
            var (btnRules, _, _) = CreateHudButton("BtnRules", hudBtns.transform, theme, "?", 66f, 70f);

            uiSo.FindProperty("btnPeek").objectReferenceValue = btnPeek;
            uiSo.FindProperty("btnPeekBg").objectReferenceValue = btnPeekBg;
            uiSo.FindProperty("btnPeekText").objectReferenceValue = btnPeekText;
            uiSo.FindProperty("btnControlAll").objectReferenceValue = btnCtrl;
            uiSo.FindProperty("btnControlAllBg").objectReferenceValue = btnCtrlBg;
            uiSo.FindProperty("btnControlAllText").objectReferenceValue = btnCtrlText;
            uiSo.FindProperty("btnMute").objectReferenceValue = btnMute;
            uiSo.FindProperty("btnMuteBg").objectReferenceValue = btnMuteBg;
            uiSo.FindProperty("btnMuteText").objectReferenceValue = btnMuteText;
            uiSo.FindProperty("btnRules").objectReferenceValue = btnRules;

            // ========== B. TABLE ARENA (Flexible middle area) ==========
            GameObject arenaGo = new GameObject("TableArena", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            arenaGo.transform.SetParent(safeGo.transform, false);
            LayoutElement arenaLe = arenaGo.GetComponent<LayoutElement>();
            arenaLe.flexibleHeight = 1f;
            VerticalLayoutGroup arenaVlg = arenaGo.GetComponent<VerticalLayoutGroup>();
            arenaVlg.padding = new RectOffset(16, 16, 14, 10);
            arenaVlg.spacing = 12f;
            arenaVlg.childControlWidth = true;
            arenaVlg.childControlHeight = true;
            arenaVlg.childForceExpandWidth = true;
            arenaVlg.childForceExpandHeight = false;

            // Top Seat (Seat 2)
            var topSeatRefs = BuildHorizontalOpponentSeat("SeatTop_2", arenaGo.transform, theme, 166f);

            // Middle Row: Left Seat (3) | Discard Arena & Hub | Right Seat (1)
            GameObject midRow = new GameObject("ArenaMiddle", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            midRow.transform.SetParent(arenaGo.transform, false);
            midRow.GetComponent<LayoutElement>().flexibleHeight = 1f;
            HorizontalLayoutGroup midHlg = GetOrAdd<HorizontalLayoutGroup>(midRow);
            midHlg.spacing = 10f;
            midHlg.childControlWidth = true;
            midHlg.childControlHeight = true;
            midHlg.childForceExpandWidth = false;
            midHlg.childForceExpandHeight = true;

            var leftSeatRefs = BuildSideOpponentSeat("SeatLeft_3", midRow.transform, theme, 142f);

            // Center Discard & Compass Board
            GameObject centerBoard = CreateImageObj("TableCenter", midRow.transform, theme.RoundedRectSprite, theme.DiscardArenaBg, false);
            centerBoard.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            centerBoard.AddComponent<LayoutElement>().flexibleWidth = 1f;
            VerticalLayoutGroup centerVlg = GetOrAdd<VerticalLayoutGroup>(centerBoard);
            centerVlg.padding = new RectOffset(14, 14, 14, 14);
            centerVlg.spacing = 10f;
            centerVlg.childControlWidth = true;
            centerVlg.childControlHeight = true;
            centerVlg.childForceExpandWidth = true;
            centerVlg.childForceExpandHeight = false;

            RectTransform discardTop = CreateDiscardGrid("Discards_2_Top", centerBoard.transform, 1f);

            GameObject centerMid = new GameObject("CenterMiddleRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            centerMid.transform.SetParent(centerBoard.transform, false);
            LayoutElement cmLe = centerMid.GetComponent<LayoutElement>();
            cmLe.preferredHeight = 256f;
            cmLe.minHeight = 236f;
            cmLe.flexibleHeight = 0f;
            HorizontalLayoutGroup cmHlg = GetOrAdd<HorizontalLayoutGroup>(centerMid);
            cmHlg.spacing = 10f;
            cmHlg.childAlignment = TextAnchor.MiddleCenter;
            cmHlg.childControlWidth = true;
            cmHlg.childControlHeight = true;
            cmHlg.childForceExpandWidth = false;
            cmHlg.childForceExpandHeight = false;

            RectTransform discardLeft = CreateDiscardGrid("Discards_3_Left", centerMid.transform, 1f);

            // Center Compass Hub (crisp 224x224 square!)
            GameObject hubGo = CreateImageObj("CenterHub", centerMid.transform, theme.RoundedRectSprite, theme.CompassHubBg, false);
            hubGo.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            LayoutElement hubLe = hubGo.AddComponent<LayoutElement>();
            hubLe.preferredWidth = 224f;
            hubLe.preferredHeight = 224f;
            hubLe.minWidth = 224f;
            hubLe.minHeight = 224f;
            hubLe.flexibleWidth = 0f;
            hubLe.flexibleHeight = 0f;
            VerticalLayoutGroup hubVlg = GetOrAdd<VerticalLayoutGroup>(hubGo);
            hubVlg.padding = new RectOffset(12, 12, 18, 16);
            hubVlg.spacing = 8f;
            hubVlg.childAlignment = TextAnchor.MiddleCenter;
            hubVlg.childControlWidth = false;
            hubVlg.childControlHeight = false;
            hubVlg.childForceExpandWidth = false;
            hubVlg.childForceExpandHeight = false;
            uiSo.FindProperty("compassHubBg").objectReferenceValue = hubGo.GetComponent<UnityEngine.UI.Image>();

            // Gold border overlay on Compass Hub
            GameObject hubBorder = CreateImageObj("HubBorder", hubGo.transform, theme.RoundedBorderSprite, theme.GoldBorderStrong, false);
            hubBorder.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            hubBorder.AddComponent<LayoutElement>().ignoreLayout = true;
            StretchFull((RectTransform)hubBorder.transform);

            GameObject windRing = CreateImageObj("WindRing", hubGo.transform, theme.CircleSprite, theme.BonusPillBg, false);
            ((RectTransform)windRing.transform).sizeDelta = new Vector2(78f, 78f);
            TMP_Text hubWindText = CreateTmp("HubWind", windRing.transform, theme, "東", 38f, theme.GoldAccent, TextAlignmentOptions.Center);
            StretchFull((RectTransform)hubWindText.transform);

            TMP_Text hubStatusText = CreateTmp("HubStatus", hubGo.transform, theme, "開局換牌", 28f, theme.TextPrimary, TextAlignmentOptions.Center);
            ((RectTransform)hubStatusText.transform).sizeDelta = new Vector2(200f, 38f);

            TMP_Text hubSubText = CreateTmp("HubSub", hubGo.transform, theme, "1-Tile Swap", 20f, theme.TextMuted, TextAlignmentOptions.Center);
            ((RectTransform)hubSubText.transform).sizeDelta = new Vector2(200f, 28f);

            uiSo.FindProperty("hubWindText").objectReferenceValue = hubWindText;
            uiSo.FindProperty("hubStatusText").objectReferenceValue = hubStatusText;
            uiSo.FindProperty("hubSubText").objectReferenceValue = hubSubText;

            RectTransform discardRight = CreateDiscardGrid("Discards_1_Right", centerMid.transform, 1f);
            RectTransform discardBottom = CreateDiscardGrid("Discards_0_Bottom", centerBoard.transform, 1f);

            var rightSeatRefs = BuildSideOpponentSeat("SeatRight_1", midRow.transform, theme, 142f);

            // Wire opponent seats array (1=Right, 2=Top, 3=Left)
            SerializedProperty oppProp = uiSo.FindProperty("opponentSeats");
            oppProp.arraySize = 4;
            AssignSeatRefs(oppProp.GetArrayElementAtIndex(1), rightSeatRefs);
            AssignSeatRefs(oppProp.GetArrayElementAtIndex(2), topSeatRefs);
            AssignSeatRefs(oppProp.GetArrayElementAtIndex(3), leftSeatRefs);

            // Wire discard zones array
            SerializedProperty discProp = uiSo.FindProperty("discardZones");
            discProp.arraySize = 4;
            discProp.GetArrayElementAtIndex(0).objectReferenceValue = discardBottom;
            discProp.GetArrayElementAtIndex(1).objectReferenceValue = discardRight;
            discProp.GetArrayElementAtIndex(2).objectReferenceValue = discardTop;
            discProp.GetArrayElementAtIndex(3).objectReferenceValue = discardLeft;

            // Live Ticker Strip (64px)
            GameObject tickerGo = CreatePanel("TickerBar", arenaGo.transform, theme.RoundedRectSprite, theme.PanelDark, 64f);
            HorizontalLayoutGroup tickerHlg = GetOrAdd<HorizontalLayoutGroup>(tickerGo);
            tickerHlg.padding = new RectOffset(20, 12, 8, 8);
            tickerHlg.spacing = 12f;
            tickerHlg.childAlignment = TextAnchor.MiddleCenter;
            tickerHlg.childControlWidth = true;
            tickerHlg.childControlHeight = true;
            tickerHlg.childForceExpandWidth = false;
            tickerHlg.childForceExpandHeight = false;

            TMP_Text tickerTxt = CreateTmp("TickerText", tickerGo.transform, theme, "歡迎來到 速雀 Speed Mahjong", 24f, theme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            tickerTxt.overflowMode = TextOverflowModes.Ellipsis;
            tickerTxt.textWrappingMode = TextWrappingModes.NoWrap;
            tickerTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            uiSo.FindProperty("tickerText").objectReferenceValue = tickerTxt;

            var (btnLog, _, btnLogTxt) = CreateHudButton("BtnLog", tickerGo.transform, theme, "記錄 Log", 148f, 48f);
            btnLogTxt.color = theme.GoldAccent;
            uiSo.FindProperty("btnLog").objectReferenceValue = btnLog;

            // ========== C. CONTEXTUAL ACTION BAR (154px) ==========
            GameObject actionBarGo = CreatePanel("ActionBar", safeGo.transform, theme.RoundedRectSprite, theme.PanelDark, 154f);
            VerticalLayoutGroup actionVlg = GetOrAdd<VerticalLayoutGroup>(actionBarGo);
            actionVlg.padding = new RectOffset(24, 24, 12, 12);
            actionVlg.spacing = 10f;
            actionVlg.childAlignment = TextAnchor.MiddleCenter;
            actionVlg.childControlWidth = true;
            actionVlg.childControlHeight = true;
            uiSo.FindProperty("actionBarBg").objectReferenceValue = actionBarGo.GetComponent<UnityEngine.UI.Image>();

            TMP_Text actionHint = CreateTmp("ActionHint", actionBarGo.transform, theme, "開局換牌：請揀選 1 張手牌", 26f, theme.TextPrimary, TextAlignmentOptions.Center);
            actionHint.gameObject.AddComponent<LayoutElement>().preferredHeight = 42f;
            uiSo.FindProperty("actionHintText").objectReferenceValue = actionHint;

            GameObject actionBtnsRow = new GameObject("ActionButtonsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            actionBtnsRow.transform.SetParent(actionBarGo.transform, false);
            actionBtnsRow.GetComponent<LayoutElement>().preferredHeight = 78f;
            HorizontalLayoutGroup abHlg = GetOrAdd<HorizontalLayoutGroup>(actionBtnsRow);
            abHlg.spacing = 14f;
            abHlg.childAlignment = TextAnchor.MiddleCenter;
            abHlg.childControlWidth = true;
            abHlg.childControlHeight = true;
            abHlg.childForceExpandWidth = false;
            uiSo.FindProperty("actionButtonsRow").objectReferenceValue = (RectTransform)actionBtnsRow.transform;

            // ========== D. BOTTOM PLAYER DOCK (332px) ==========
            GameObject dockGo = CreatePanel("PlayerDock", safeGo.transform, theme.RoundedRectSprite, theme.PanelDockTop, 332f);
            VerticalLayoutGroup dockVlg = GetOrAdd<VerticalLayoutGroup>(dockGo);
            dockVlg.padding = new RectOffset(22, 22, 14, 22);
            dockVlg.spacing = 14f;
            dockVlg.childControlWidth = true;
            dockVlg.childControlHeight = true;
            dockVlg.childForceExpandHeight = false;
            uiSo.FindProperty("playerDockBg").objectReferenceValue = dockGo.GetComponent<UnityEngine.UI.Image>();

            // Dock header row (Seat badge + status tags)
            GameObject dockHeader = new GameObject("DockHeader", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            dockHeader.transform.SetParent(dockGo.transform, false);
            dockHeader.GetComponent<LayoutElement>().preferredHeight = 58f;
            HorizontalLayoutGroup dhHlg = GetOrAdd<HorizontalLayoutGroup>(dockHeader);
            dhHlg.spacing = 12f;
            dhHlg.childAlignment = TextAnchor.MiddleLeft;
            dhHlg.childControlWidth = true;
            dhHlg.childControlHeight = true;
            dhHlg.childForceExpandWidth = false;

            GameObject dockBadge = CreateImageObj("DockSeatBadge", dockHeader.transform, theme.RoundedRectSprite, theme.PanelDark, false);
            dockBadge.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            HorizontalLayoutGroup dbHlg = GetOrAdd<HorizontalLayoutGroup>(dockBadge);
            dbHlg.padding = new RectOffset(14, 18, 8, 8);
            dbHlg.spacing = 12f;
            dbHlg.childAlignment = TextAnchor.MiddleLeft;
            dbHlg.childControlWidth = true;
            dbHlg.childControlHeight = true;
            dbHlg.childForceExpandWidth = false;
            dbHlg.childForceExpandHeight = false;
            ContentSizeFitter dbCsf = dockBadge.AddComponent<ContentSizeFitter>();
            dbCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject dockWindChip = CreateImageObj("WindChip", dockBadge.transform, theme.CircleSprite, theme.DealerWindBg, false);
            LayoutElement dwLe = dockWindChip.AddComponent<LayoutElement>();
            dwLe.minWidth = 42f;
            dwLe.preferredWidth = 42f;
            dwLe.minHeight = 42f;
            dwLe.preferredHeight = 42f;
            TMP_Text dockWindTxt = CreateTmp("WindText", dockWindChip.transform, theme, "東", 24f, Color.white, TextAlignmentOptions.Center);
            StretchFull((RectTransform)dockWindTxt.transform);

            TMP_Text dockNameTxt = CreateTmp("NameText", dockBadge.transform, theme, "你 You (East)", 26f, theme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            TMP_Text dockScoreTxt = CreateTmp("ScoreText", dockBadge.transform, theme, "100 pts", 26f, theme.GoldAccent, TextAlignmentOptions.MidlineLeft);

            uiSo.FindProperty("dockBadgeBg").objectReferenceValue = dockBadge.GetComponent<UnityEngine.UI.Image>();
            uiSo.FindProperty("dockWindChipBg").objectReferenceValue = dockWindChip.GetComponent<UnityEngine.UI.Image>();
            uiSo.FindProperty("dockWindText").objectReferenceValue = dockWindTxt;
            uiSo.FindProperty("dockNameText").objectReferenceValue = dockNameTxt;
            uiSo.FindProperty("dockScoreText").objectReferenceValue = dockScoreTxt;

            GameObject dockSpacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            dockSpacer.transform.SetParent(dockHeader.transform, false);
            dockSpacer.GetComponent<LayoutElement>().flexibleWidth = 1f;

            GameObject dockTags = new GameObject("StatusTagsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            dockTags.transform.SetParent(dockHeader.transform, false);
            HorizontalLayoutGroup dtHlg = GetOrAdd<HorizontalLayoutGroup>(dockTags);
            dtHlg.spacing = 8f;
            dtHlg.childAlignment = TextAnchor.MiddleRight;
            dtHlg.childControlWidth = true;
            dtHlg.childControlHeight = false;
            uiSo.FindProperty("dockStatusTagsRow").objectReferenceValue = (RectTransform)dockTags.transform;

            // Dock Hand Area (Meld + Hand Row)
            GameObject dockHandArea = new GameObject("DockHandArea", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            dockHandArea.transform.SetParent(dockGo.transform, false);
            dockHandArea.GetComponent<LayoutElement>().preferredHeight = 224f;
            HorizontalLayoutGroup dhaHlg = GetOrAdd<HorizontalLayoutGroup>(dockHandArea);
            dhaHlg.spacing = 22f;
            dhaHlg.childAlignment = TextAnchor.LowerCenter;
            dhaHlg.childControlWidth = true;
            dhaHlg.childControlHeight = true;
            dhaHlg.childForceExpandWidth = false;
            dhaHlg.childForceExpandHeight = false;

            GameObject dockMeld = CreateImageObj("DockMeldGroup", dockHandArea.transform, theme.RoundedRectSprite, theme.MeldGroupBg, false);
            dockMeld.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            HorizontalLayoutGroup dmHlg = GetOrAdd<HorizontalLayoutGroup>(dockMeld);
            dmHlg.padding = new RectOffset(8, 8, 8, 8);
            dmHlg.spacing = 4f;
            dmHlg.childAlignment = TextAnchor.MiddleCenter;
            dmHlg.childControlWidth = true;
            dmHlg.childControlHeight = true;
            dockMeld.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            dockMeld.SetActive(false);
            uiSo.FindProperty("dockMeldContainer").objectReferenceValue = (RectTransform)dockMeld.transform;
            uiSo.FindProperty("dockMeldBg").objectReferenceValue = dockMeld.GetComponent<UnityEngine.UI.Image>();

            GameObject dockHandRow = new GameObject("DockHandRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            dockHandRow.transform.SetParent(dockHandArea.transform, false);
            LayoutElement dhrLe = dockHandRow.GetComponent<LayoutElement>();
            dhrLe.preferredHeight = 204f;
            HorizontalLayoutGroup dhrHlg = GetOrAdd<HorizontalLayoutGroup>(dockHandRow);
            dhrHlg.spacing = 12f;
            dhrHlg.childAlignment = TextAnchor.LowerCenter;
            dhrHlg.childControlWidth = false;
            dhrHlg.childControlHeight = false;
            dhrHlg.childForceExpandWidth = false;
            dhrHlg.childForceExpandHeight = false;
            dockHandRow.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            uiSo.FindProperty("dockHandContainer").objectReferenceValue = (RectTransform)dockHandRow.transform;

            // ========== E. CALLOUT BANNER OVERLAY ==========
            CalloutBannerView banner = BuildCalloutBanner(stageGo.transform, theme);
            uiSo.FindProperty("calloutBanner").objectReferenceValue = banner;

            // ========== F. MODALS (Result, Rules, Log) ==========
            BuildResultModal(stageGo.transform, theme, uiSo);
            BuildRulesModal(stageGo.transform, theme, uiSo);
            BuildLogModal(stageGo.transform, theme, uiSo);

            uiSo.ApplyModifiedPropertiesWithoutUndo();

            string scenePath = $"{ScenesDir}/MainTable.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
        }

        private static SpeedMahjongTableUI.SeatPanelRefs BuildHorizontalOpponentSeat(string name, Transform parent, TableThemeSO theme, float height)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement goLe = go.GetComponent<LayoutElement>();
            goLe.preferredHeight = height;
            goLe.minHeight = height;
            goLe.flexibleHeight = 0f;
            VerticalLayoutGroup vlg = go.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            var refs = new SpeedMahjongTableUI.SeatPanelRefs();

            // Badge
            GameObject badge = CreateImageObj("Badge", go.transform, theme.RoundedRectSprite, theme.PanelDark, false);
            badge.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            HorizontalLayoutGroup bhlg = GetOrAdd<HorizontalLayoutGroup>(badge);
            bhlg.padding = new RectOffset(14, 16, 6, 6);
            bhlg.spacing = 10f;
            bhlg.childAlignment = TextAnchor.MiddleCenter;
            bhlg.childControlWidth = true;
            bhlg.childControlHeight = true;
            bhlg.childForceExpandWidth = false;
            bhlg.childForceExpandHeight = false;
            badge.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            badge.AddComponent<LayoutElement>().preferredHeight = 46f;
            refs.BadgeBg = badge.GetComponent<UnityEngine.UI.Image>();

            GameObject wChip = CreateImageObj("WindChip", badge.transform, theme.CircleSprite, theme.DefaultWindBg, false);
            LayoutElement wLe = wChip.AddComponent<LayoutElement>();
            wLe.minWidth = 34f;
            wLe.preferredWidth = 34f;
            wLe.minHeight = 34f;
            wLe.preferredHeight = 34f;
            refs.WindChipBg = wChip.GetComponent<UnityEngine.UI.Image>();
            refs.WindText = CreateTmp("WindText", wChip.transform, theme, "西", 20f, Color.white, TextAlignmentOptions.Center);
            StretchFull((RectTransform)refs.WindText.transform);

            refs.NameText = CreateTmp("NameText", badge.transform, theme, "對家 Bot T", 22f, theme.TextPrimary, TextAlignmentOptions.Center);
            refs.ScoreText = CreateTmp("ScoreText", badge.transform, theme, "100", 23f, theme.GoldAccent, TextAlignmentOptions.Center);

            // Tiles row (Meld + Hand)
            GameObject row = new GameObject("TilesRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(go.transform, false);
            row.GetComponent<LayoutElement>().preferredHeight = 88f;
            HorizontalLayoutGroup rhlg = GetOrAdd<HorizontalLayoutGroup>(row);
            rhlg.spacing = 12f;
            rhlg.childAlignment = TextAnchor.MiddleCenter;
            rhlg.childControlWidth = false;
            rhlg.childControlHeight = false;
            rhlg.childForceExpandWidth = false;
            rhlg.childForceExpandHeight = false;

            GameObject meld = CreateImageObj("MeldGroup", row.transform, theme.RoundedRectSprite, theme.MeldGroupBg, false);
            meld.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            HorizontalLayoutGroup mhlg = GetOrAdd<HorizontalLayoutGroup>(meld);
            mhlg.padding = new RectOffset(5, 5, 5, 5);
            mhlg.spacing = 3f;
            mhlg.childControlWidth = false;
            mhlg.childControlHeight = false;
            ContentSizeFitter mcsf = meld.AddComponent<ContentSizeFitter>();
            mcsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            mcsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            meld.SetActive(false);
            refs.MeldBg = meld.GetComponent<UnityEngine.UI.Image>();
            refs.MeldContainer = (RectTransform)meld.transform;

            GameObject hand = new GameObject("HandRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            hand.transform.SetParent(row.transform, false);
            HorizontalLayoutGroup hhlg = GetOrAdd<HorizontalLayoutGroup>(hand);
            hhlg.spacing = 6f;
            hhlg.childAlignment = TextAnchor.MiddleCenter;
            hhlg.childControlWidth = false;
            hhlg.childControlHeight = false;
            hhlg.childForceExpandWidth = false;
            hhlg.childForceExpandHeight = false;
            ContentSizeFitter hcsf = hand.GetComponent<ContentSizeFitter>();
            hcsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            hcsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            refs.HandContainer = (RectTransform)hand.transform;

            return refs;
        }

        private static SpeedMahjongTableUI.SeatPanelRefs BuildSideOpponentSeat(string name, Transform parent, TableThemeSO theme, float width)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;
            le.flexibleWidth = 0f;
            VerticalLayoutGroup vlg = go.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var refs = new SpeedMahjongTableUI.SeatPanelRefs();

            // Compact vertical badge
            GameObject badge = CreateImageObj("Badge", go.transform, theme.RoundedRectSprite, theme.PanelDark, false);
            badge.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            VerticalLayoutGroup bvlg = GetOrAdd<VerticalLayoutGroup>(badge);
            bvlg.padding = new RectOffset(8, 8, 10, 10);
            bvlg.spacing = 4f;
            bvlg.childAlignment = TextAnchor.MiddleCenter;
            bvlg.childControlWidth = false;
            bvlg.childControlHeight = false;
            bvlg.childForceExpandWidth = false;
            bvlg.childForceExpandHeight = false;
            LayoutElement badgeLe = badge.AddComponent<LayoutElement>();
            badgeLe.minHeight = 128f;
            badgeLe.preferredHeight = 128f;
            badgeLe.flexibleHeight = 0f;
            refs.BadgeBg = badge.GetComponent<UnityEngine.UI.Image>();

            GameObject wChip = CreateImageObj("WindChip", badge.transform, theme.CircleSprite, theme.DefaultWindBg, false);
            ((RectTransform)wChip.transform).sizeDelta = new Vector2(36f, 36f);
            refs.WindChipBg = wChip.GetComponent<UnityEngine.UI.Image>();
            refs.WindText = CreateTmp("WindText", wChip.transform, theme, "南", 21f, Color.white, TextAlignmentOptions.Center);
            StretchFull((RectTransform)refs.WindText.transform);

            refs.NameText = CreateTmp("NameText", badge.transform, theme, "Bot", 20f, theme.TextPrimary, TextAlignmentOptions.Center);
            ((RectTransform)refs.NameText.transform).sizeDelta = new Vector2(width - 16f, 26f);

            refs.ScoreText = CreateTmp("ScoreText", badge.transform, theme, "100", 23f, theme.GoldAccent, TextAlignmentOptions.Center);
            ((RectTransform)refs.ScoreText.transform).sizeDelta = new Vector2(width - 16f, 28f);

            // Meld column
            GameObject meld = CreateImageObj("MeldGroup", go.transform, theme.RoundedRectSprite, theme.MeldGroupBg, false);
            meld.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            VerticalLayoutGroup mvlg = GetOrAdd<VerticalLayoutGroup>(meld);
            mvlg.padding = new RectOffset(5, 5, 5, 5);
            mvlg.spacing = 3f;
            mvlg.childAlignment = TextAnchor.MiddleCenter;
            mvlg.childControlWidth = false;
            mvlg.childControlHeight = false;
            ContentSizeFitter mcsf = meld.AddComponent<ContentSizeFitter>();
            mcsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            mcsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            meld.SetActive(false);
            refs.MeldBg = meld.GetComponent<UnityEngine.UI.Image>();
            refs.MeldContainer = (RectTransform)meld.transform;

            // Hand column
            GameObject hand = new GameObject("HandColumn", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            hand.transform.SetParent(go.transform, false);
            VerticalLayoutGroup hvlg = hand.GetComponent<VerticalLayoutGroup>();
            hvlg.spacing = 5f;
            hvlg.childAlignment = TextAnchor.MiddleCenter;
            hvlg.childControlWidth = false;
            hvlg.childControlHeight = false;
            ContentSizeFitter hcsf = hand.GetComponent<ContentSizeFitter>();
            hcsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            hcsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            refs.HandContainer = (RectTransform)hand.transform;

            return refs;
        }

        private static RectTransform CreateDiscardGrid(string name, Transform parent, float flex)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(GridLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.flexibleHeight = flex;
            le.flexibleWidth = flex;
            GridLayoutGroup grid = go.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(58f, 77f);
            grid.spacing = new Vector2(5f, 5f);
            grid.childAlignment = TextAnchor.MiddleCenter;
            return (RectTransform)go.transform;
        }

        private static CalloutBannerView BuildCalloutBanner(Transform canvasTransform, TableThemeSO theme)
        {
            GameObject root = new GameObject("CalloutBanner", typeof(RectTransform), typeof(CanvasGroup), typeof(CalloutBannerView));
            root.transform.SetParent(canvasTransform, false);
            RectTransform rt = (RectTransform)root.transform;
            rt.anchorMin = new Vector2(0f, 0.44f);
            rt.anchorMax = new Vector2(1f, 0.60f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            GameObject ribbon = CreateImageObj("Ribbon", root.transform, theme.RoundedRectSprite, theme.BtnWinBg, false);
            ribbon.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            RectTransform ribRt = (RectTransform)ribbon.transform;
            ribRt.anchorMin = new Vector2(0.05f, 0.08f);
            ribRt.anchorMax = new Vector2(0.95f, 0.92f);
            ribRt.offsetMin = Vector2.zero;
            ribRt.offsetMax = Vector2.zero;

            VerticalLayoutGroup vlg = GetOrAdd<VerticalLayoutGroup>(ribbon);
            vlg.padding = new RectOffset(24, 24, 20, 20);
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;

            TMP_Text mainTxt = CreateTmp("MainLabel", ribbon.transform, theme, "食糊！WIN", 58f, Color.white, TextAlignmentOptions.Center);
            TMP_Text subTxt = CreateTmp("SubLabel", ribbon.transform, theme, "4 番 Faan", 28f, theme.GoldAccent, TextAlignmentOptions.Center);

            CalloutBannerView view = root.GetComponent<CalloutBannerView>();
            SerializedObject so = new SerializedObject(view);
            so.FindProperty("canvasGroup").objectReferenceValue = root.GetComponent<CanvasGroup>();
            so.FindProperty("ribbonRect").objectReferenceValue = ribRt;
            so.FindProperty("ribbonBackground").objectReferenceValue = ribbon.GetComponent<UnityEngine.UI.Image>();
            so.FindProperty("mainLabel").objectReferenceValue = mainTxt;
            so.FindProperty("subLabel").objectReferenceValue = subTxt;
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static void BuildResultModal(Transform canvasTransform, TableThemeSO theme, SerializedObject uiSo)
        {
            var (backdrop, card) = CreateModalShell("ResultModal", canvasTransform, theme, 0.88f, 0.72f);
            CanvasGroup cg = backdrop.AddComponent<CanvasGroup>();
            uiSo.FindProperty("resultModalRoot").objectReferenceValue = backdrop;
            uiSo.FindProperty("resultModalGroup").objectReferenceValue = cg;

            // Header row
            GameObject header = new GameObject("Header", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            header.transform.SetParent(card.transform, false);
            header.GetComponent<LayoutElement>().preferredHeight = 96f;
            HorizontalLayoutGroup hhlg = GetOrAdd<HorizontalLayoutGroup>(header);
            hhlg.spacing = 14f;
            hhlg.childAlignment = TextAnchor.MiddleCenter;
            hhlg.childControlWidth = true;
            hhlg.childControlHeight = true;
            hhlg.childForceExpandWidth = false;
            hhlg.childForceExpandHeight = false;

            GameObject titles = new GameObject("Titles", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            titles.transform.SetParent(header.transform, false);
            titles.GetComponent<LayoutElement>().flexibleWidth = 1f;
            VerticalLayoutGroup tvlg = GetOrAdd<VerticalLayoutGroup>(titles);
            tvlg.spacing = 4f;
            tvlg.childControlWidth = true;
            tvlg.childControlHeight = true;

            TMP_Text rTitle = CreateTmp("ResultTitle", titles.transform, theme, "食糊！WIN", 42f, theme.GoldAccent, TextAlignmentOptions.MidlineLeft);
            TMP_Text rSub = CreateTmp("ResultSubtitle", titles.transform, theme, "", 24f, theme.TextMuted, TextAlignmentOptions.MidlineLeft);
            uiSo.FindProperty("resultTitleText").objectReferenceValue = rTitle;
            uiSo.FindProperty("resultSubtitleText").objectReferenceValue = rSub;

            GameObject faanPill = CreateImageObj("FaanBadge", header.transform, theme.RoundedRectSprite, theme.BtnWinBg, false);
            faanPill.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            LayoutElement fpLe = faanPill.AddComponent<LayoutElement>();
            fpLe.minWidth = 152f;
            fpLe.preferredWidth = 152f;
            fpLe.flexibleWidth = 0f;
            fpLe.minHeight = 60f;
            fpLe.preferredHeight = 60f;
            fpLe.flexibleHeight = 0f;
            TMP_Text rBadge = CreateTmp("FaanText", faanPill.transform, theme, "4 番", 30f, Color.white, TextAlignmentOptions.Center);
            StretchFull((RectTransform)rBadge.transform);
            uiSo.FindProperty("resultFaanBadgeText").objectReferenceValue = rBadge;

            // Winning Hand showcase
            GameObject handBox = CreateImageObj("ResultHandBox", card.transform, theme.RoundedRectSprite, new Color(0, 0, 0, 0.30f), false);
            handBox.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            handBox.AddComponent<LayoutElement>().preferredHeight = 160f;
            HorizontalLayoutGroup handHlg = GetOrAdd<HorizontalLayoutGroup>(handBox);
            handHlg.padding = new RectOffset(16, 16, 16, 16);
            handHlg.spacing = 10f;
            handHlg.childAlignment = TextAnchor.MiddleCenter;
            handHlg.childControlWidth = true;
            handHlg.childControlHeight = true;
            handHlg.childForceExpandWidth = false;
            uiSo.FindProperty("resultHandContainer").objectReferenceValue = (RectTransform)handBox.transform;

            // Faan Breakdown list
            GameObject breakdown = new GameObject("BreakdownList", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            breakdown.transform.SetParent(card.transform, false);
            breakdown.GetComponent<LayoutElement>().flexibleHeight = 1f;
            VerticalLayoutGroup bvlg = GetOrAdd<VerticalLayoutGroup>(breakdown);
            bvlg.spacing = 8f;
            bvlg.childControlWidth = true;
            bvlg.childControlHeight = false;
            bvlg.childForceExpandHeight = false;
            uiSo.FindProperty("resultBreakdownContainer").objectReferenceValue = (RectTransform)breakdown.transform;

            // Scoreboard (4 rows)
            GameObject scoreboard = new GameObject("Scoreboard", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            scoreboard.transform.SetParent(card.transform, false);
            scoreboard.GetComponent<LayoutElement>().preferredHeight = 264f;
            VerticalLayoutGroup svlg = GetOrAdd<VerticalLayoutGroup>(scoreboard);
            svlg.spacing = 8f;
            svlg.childControlWidth = true;
            svlg.childControlHeight = false;
            uiSo.FindProperty("resultScoreboardContainer").objectReferenceValue = (RectTransform)scoreboard.transform;

            // Footer buttons
            GameObject footer = new GameObject("Footer", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            footer.transform.SetParent(card.transform, false);
            footer.GetComponent<LayoutElement>().preferredHeight = 84f;
            HorizontalLayoutGroup fhlg = GetOrAdd<HorizontalLayoutGroup>(footer);
            fhlg.spacing = 16f;
            fhlg.childControlWidth = true;
            fhlg.childControlHeight = true;

            UnityEngine.UI.Button btnNew = CreateModalButton("BtnNewMatch", footer.transform, theme, "新賽局 New Match", theme.BtnSecondaryBg, theme.TextPrimary);
            UnityEngine.UI.Button btnNext = CreateModalButton("BtnNextRound", footer.transform, theme, "下一局 Next Round →", theme.BtnPrimaryBg, theme.TextDarkOnGold);
            uiSo.FindProperty("btnNewMatchFromResult").objectReferenceValue = btnNew;
            uiSo.FindProperty("btnNextRound").objectReferenceValue = btnNext;

            backdrop.SetActive(false);
        }

        private static void BuildRulesModal(Transform canvasTransform, TableThemeSO theme, SerializedObject uiSo)
        {
            var (backdrop, card) = CreateModalShell("RulesModal", canvasTransform, theme, 0.90f, 0.78f);
            uiSo.FindProperty("rulesModalRoot").objectReferenceValue = backdrop;

            var btnClose = AddModalHeader(card.transform, theme, "速雀規則 · Rules", "100-Tile 2-Suit Strategic 4-Tile HK Mahjong");
            uiSo.FindProperty("btnCloseRules").objectReferenceValue = btnClose;

            TMP_Text body = AddModalScrollText("RulesScroll", card.transform, theme, 25f);
            uiSo.FindProperty("rulesBodyText").objectReferenceValue = body;

            GameObject footer = new GameObject("Footer", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            footer.transform.SetParent(card.transform, false);
            footer.GetComponent<LayoutElement>().preferredHeight = 80f;
            HorizontalLayoutGroup fhlg = GetOrAdd<HorizontalLayoutGroup>(footer);
            fhlg.spacing = 14f;
            fhlg.childControlWidth = true;
            fhlg.childControlHeight = true;

            UnityEngine.UI.Button btnReset = CreateModalButton("BtnResetMatch", footer.transform, theme, "重開新賽局 Reset", theme.BtnSecondaryBg, theme.TextPrimary);
            UnityEngine.UI.Button btnDone = CreateModalButton("BtnDoneRules", footer.transform, theme, "明白 Got It", theme.BtnPrimaryBg, theme.TextDarkOnGold);
            uiSo.FindProperty("btnResetMatchInRules").objectReferenceValue = btnReset;
            uiSo.FindProperty("btnDoneRules").objectReferenceValue = btnDone;

            backdrop.SetActive(false);
        }

        private static void BuildLogModal(Transform canvasTransform, TableThemeSO theme, SerializedObject uiSo)
        {
            var (backdrop, card) = CreateModalShell("LogModal", canvasTransform, theme, 0.88f, 0.72f);
            uiSo.FindProperty("logModalRoot").objectReferenceValue = backdrop;

            var btnClose = AddModalHeader(card.transform, theme, "牌局記錄 · Action Log", "Debug & Replay Inspection");
            uiSo.FindProperty("btnCloseLog").objectReferenceValue = btnClose;

            GameObject debugRow = new GameObject("DebugControls", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            debugRow.transform.SetParent(card.transform, false);
            debugRow.GetComponent<LayoutElement>().preferredHeight = 68f;
            HorizontalLayoutGroup dhlg = GetOrAdd<HorizontalLayoutGroup>(debugRow);
            dhlg.spacing = 14f;
            dhlg.childControlWidth = true;
            dhlg.childControlHeight = true;

            UnityEngine.UI.Button btnStep = CreateModalButton("BtnStepBot", debugRow.transform, theme, "手動行一步 Bot Step", theme.BtnSecondaryBg, theme.GoldAccent);
            UnityEngine.UI.Button btnReset = CreateModalButton("BtnResetFromLog", debugRow.transform, theme, "重開新局 Reset", theme.BtnSecondaryBg, theme.TextPrimary);
            uiSo.FindProperty("btnStepBot").objectReferenceValue = btnStep;
            uiSo.FindProperty("btnResetFromLog").objectReferenceValue = btnReset;

            TMP_Text body = AddModalScrollText("LogScroll", card.transform, theme, 24f);
            uiSo.FindProperty("logBodyText").objectReferenceValue = body;

            backdrop.SetActive(false);
        }

        // --- Layout Construction Utilities ---

        private static (GameObject backdrop, GameObject card) CreateModalShell(string name, Transform parent, TableThemeSO theme, float widthFrac, float heightFrac)
        {
            GameObject backdrop = CreateImageObj(name, parent, null, theme.ModalBackdrop, true);
            StretchFull((RectTransform)backdrop.transform);

            GameObject card = CreateImageObj("ModalCard", backdrop.transform, theme.RoundedRectSprite, theme.ModalCardBg, true);
            card.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            RectTransform crt = (RectTransform)card.transform;
            float mx = (1f - widthFrac) * 0.5f;
            float my = (1f - heightFrac) * 0.5f;
            crt.anchorMin = new Vector2(mx, my);
            crt.anchorMax = new Vector2(1f - mx, 1f - my);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;

            VerticalLayoutGroup vlg = GetOrAdd<VerticalLayoutGroup>(card);
            vlg.padding = new RectOffset(30, 30, 28, 28);
            vlg.spacing = 18f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;

            GameObject border = CreateImageObj("GoldBorder", card.transform, theme.RoundedBorderSprite, theme.GoldBorderSubtle, false);
            border.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            border.AddComponent<LayoutElement>().ignoreLayout = true;
            StretchFull((RectTransform)border.transform);

            return (backdrop, card);
        }

        private static UnityEngine.UI.Button AddModalHeader(Transform card, TableThemeSO theme, string title, string subtitle)
        {
            GameObject header = new GameObject("Header", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            header.transform.SetParent(card, false);
            header.GetComponent<LayoutElement>().preferredHeight = 82f;
            HorizontalLayoutGroup hlg = GetOrAdd<HorizontalLayoutGroup>(header);
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;

            GameObject titles = new GameObject("Titles", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            titles.transform.SetParent(header.transform, false);
            titles.GetComponent<LayoutElement>().flexibleWidth = 1f;
            VerticalLayoutGroup tvlg = GetOrAdd<VerticalLayoutGroup>(titles);
            tvlg.spacing = 4f;
            tvlg.childControlWidth = true;
            tvlg.childControlHeight = true;

            CreateTmp("Title", titles.transform, theme, title, 36f, theme.GoldAccent, TextAlignmentOptions.MidlineLeft);
            CreateTmp("Subtitle", titles.transform, theme, subtitle, 21f, theme.TextMuted, TextAlignmentOptions.MidlineLeft);

            var (closeBtn, _, _) = CreateHudButton("BtnClose", header.transform, theme, "✕", 64f, 64f);
            return closeBtn;
        }

        private static TMP_Text AddModalScrollText(string name, Transform card, TableThemeSO theme, float fontSize)
        {
            GameObject scrollGo = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(RectMask2D), typeof(ScrollRect), typeof(LayoutElement));
            scrollGo.transform.SetParent(card, false);
            scrollGo.GetComponent<LayoutElement>().flexibleHeight = 1f;
            scrollGo.GetComponent<UnityEngine.UI.Image>().color = new Color(0, 0, 0, 0.22f);

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scrollGo.transform, false);
            RectTransform crt = (RectTransform)content.transform;
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;

            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(20, 20, 18, 18);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;

            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            TMP_Text txt = CreateTmp("BodyText", content.transform, theme, "", fontSize, theme.TextPrimary, TextAlignmentOptions.TopLeft);
            txt.lineSpacing = 12f;

            ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = crt;
            sr.viewport = (RectTransform)scrollGo.transform;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 36f;

            return txt;
        }

        private static GameObject CreatePanel(string name, Transform parent, Sprite sprite, Color color, float height)
        {
            GameObject go = CreateImageObj(name, parent, sprite, color, false);
            go.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            le.flexibleHeight = 0f;
            return go;
        }

        private static TMP_Text CreatePillLabel(string name, Transform parent, TableThemeSO theme, string text, float size, Color textColor, float height)
        {
            GameObject pill = CreateImageObj(name, parent, theme.RoundedRectSprite, new Color(1f, 1f, 1f, 0.08f), false);
            pill.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Sliced;
            LayoutElement le = pill.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            le.flexibleHeight = 0f;
            TMP_Text tmp = CreateTmp("Label", pill.transform, theme, text, size, textColor, TextAlignmentOptions.Center);
            StretchFull((RectTransform)tmp.transform);
            return tmp;
        }

        private static (UnityEngine.UI.Button btn, UnityEngine.UI.Image bg, TMP_Text txt) CreateHudButton(string name, Transform parent, TableThemeSO theme, string label, float width, float height)
        {
            GameObject go = CreateImageObj(name, parent, theme.RoundedRectSprite, theme.BtnSecondaryBg, true);
            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.type = UnityEngine.UI.Image.Type.Sliced;
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;
            le.preferredHeight = height;

            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;

            TMP_Text txt = CreateTmp("Label", go.transform, theme, label, 24f, theme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull((RectTransform)txt.transform);
            return (btn, img, txt);
        }

        private static UnityEngine.UI.Button CreateModalButton(string name, Transform parent, TableThemeSO theme, string label, Color bg, Color fg)
        {
            GameObject go = CreateImageObj(name, parent, theme.ButtonSprite, bg, true);
            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.type = UnityEngine.UI.Image.Type.Sliced;
            go.AddComponent<LayoutElement>().flexibleWidth = 1f;

            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;

            TMP_Text txt = CreateTmp("Label", go.transform, theme, label, 27f, fg, TextAlignmentOptions.Center);
            StretchFull((RectTransform)txt.transform);
            return btn;
        }

        private static GameObject CreateImageObj(string name, Transform parent, Sprite sprite, Color color, bool raycast)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            return go;
        }

        private static TextMeshProUGUI CreateTmp(string name, Transform parent, TableThemeSO theme, string text, float size, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (theme != null && theme.PrimaryFont != null) tmp.font = theme.PrimaryFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void AssignSeatRefs(SerializedProperty elem, SpeedMahjongTableUI.SeatPanelRefs refs)
        {
            elem.FindPropertyRelative("BadgeBg").objectReferenceValue = refs.BadgeBg;
            elem.FindPropertyRelative("WindChipBg").objectReferenceValue = refs.WindChipBg;
            elem.FindPropertyRelative("WindText").objectReferenceValue = refs.WindText;
            elem.FindPropertyRelative("NameText").objectReferenceValue = refs.NameText;
            elem.FindPropertyRelative("ScoreText").objectReferenceValue = refs.ScoreText;
            elem.FindPropertyRelative("MeldContainer").objectReferenceValue = refs.MeldContainer;
            elem.FindPropertyRelative("MeldBg").objectReferenceValue = refs.MeldBg;
            elem.FindPropertyRelative("HandContainer").objectReferenceValue = refs.HandContainer;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        private static void EnsureDir(string unityPath)
        {
            string full = Path.Combine(Directory.GetCurrentDirectory(), unityPath);
            if (!Directory.Exists(full)) Directory.CreateDirectory(full);
        }
    }
}
