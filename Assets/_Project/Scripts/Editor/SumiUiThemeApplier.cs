using System.IO;
using Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// Applies the complete Sumi-e Pixel Art UI theme (UIFrame_1..5 9-slice frames +
    /// PixelifySans Regular/Bold typography) across MainGame.unity and CombatTest.unity.
    /// Run via Unity top menu: Tools -> Apply Sumi-e UI Theme.
    /// </summary>
    public static class SumiUiThemeApplier
    {
        private const string FramesDir = "Assets/_Project/Art/UI/Frames";
        private const string FontsDir = "Assets/_Project/Fonts";
        private const string MainGamePath = "Assets/_Project/Scenes/MainGame.unity";
        private const string CombatTestPath = "Assets/_Project/Scenes/CombatTest.unity";

        private static readonly Vector4 FrameBorder = new Vector4(5f, 5f, 5f, 5f);

        [MenuItem("Tools/Apply Sumi-e UI Theme")]
        public static void ApplySumiTheme()
        {
            ConfigureFrameImporters();
            TryGenerateTmpFontAssets();

            Sprite frame1 = AssetDatabase.LoadAssetAtPath<Sprite>($"{FramesDir}/UIFrame_1.png"); // Parchment panel
            Sprite frame2 = AssetDatabase.LoadAssetAtPath<Sprite>($"{FramesDir}/UIFrame_2.png"); // Dark Sumi-e button
            Sprite frame3 = AssetDatabase.LoadAssetAtPath<Sprite>($"{FramesDir}/UIFrame_3.png"); // Spell slot / card
            Sprite frame4 = AssetDatabase.LoadAssetAtPath<Sprite>($"{FramesDir}/UIFrame_4.png"); // Bar frame
            Sprite frame5 = AssetDatabase.LoadAssetAtPath<Sprite>($"{FramesDir}/UIFrame_5.png"); // Crimson seal primary button

            Font regularFont = AssetDatabase.LoadAssetAtPath<Font>($"{FontsDir}/PixelifySans-Regular.ttf");
            Font boldFont = AssetDatabase.LoadAssetAtPath<Font>($"{FontsDir}/PixelifySans-Bold.ttf");

            if (frame1 == null || frame2 == null || frame3 == null || frame4 == null || frame5 == null)
            {
                Debug.LogError("[SumiUiThemeApplier] Missing one or more UIFrame_1..5 sprites under Assets/_Project/Art/UI/Frames/");
                return;
            }

            if (regularFont == null || boldFont == null)
            {
                Debug.LogError("[SumiUiThemeApplier] Missing PixelifySans-Regular.ttf or PixelifySans-Bold.ttf under Assets/_Project/Fonts/");
                return;
            }

            ApplyToScene(CombatTestPath, frame1, frame2, frame3, frame4, frame5, regularFont, boldFont);
            ApplyToScene(MainGamePath, frame1, frame2, frame3, frame4, frame5, regularFont, boldFont);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SumiUiThemeApplier] Sumi-e Pixel Art UI theme (UIFrame_1..5 + PixelifySans) applied to MainGame.unity and CombatTest.unity!");
        }

        private static void ConfigureFrameImporters()
        {
            for (int i = 1; i <= 5; i++)
            {
                string path = $"{FramesDir}/UIFrame_{i}.png";
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 16f;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;

                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMode = (int)SpriteImportMode.Single;
                settings.spritePixelsPerUnit = 16f;
                settings.spriteBorder = FrameBorder;
                importer.SetTextureSettings(settings);
                importer.spriteBorder = FrameBorder;

                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }

        private static void TryGenerateTmpFontAssets()
        {
            CreateTmpSdfIfMissing($"{FontsDir}/PixelifySans-Regular.ttf", $"{FontsDir}/PixelifySans-Regular SDF.asset");
            CreateTmpSdfIfMissing($"{FontsDir}/PixelifySans-Bold.ttf", $"{FontsDir}/PixelifySans-Bold SDF.asset");
        }

        private static void CreateTmpSdfIfMissing(string ttfPath, string sdfPath)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(sdfPath) != null)
            {
                return;
            }

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (sourceFont == null)
            {
                return;
            }

            try
            {
                var tmpAsset = TMPro.TMP_FontAsset.CreateFontAsset(sourceFont);
                if (tmpAsset != null)
                {
                    tmpAsset.name = Path.GetFileNameWithoutExtension(sdfPath);
                    AssetDatabase.CreateAsset(tmpAsset, sdfPath);
                    if (tmpAsset.material != null)
                    {
                        tmpAsset.material.name = tmpAsset.name + " Material";
                        AssetDatabase.AddObjectToAsset(tmpAsset.material, tmpAsset);
                    }

                    if (tmpAsset.atlasTexture != null)
                    {
                        tmpAsset.atlasTexture.name = tmpAsset.name + " Atlas";
                        AssetDatabase.AddObjectToAsset(tmpAsset.atlasTexture, tmpAsset);
                    }

                    EditorUtility.SetDirty(tmpAsset);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[SumiUiThemeApplier] TMP SDF creation skipped for {ttfPath} (UGUI PixelifySans Font is active): {ex.Message}");
            }
        }

        private static void ApplyToScene(
            string scenePath,
            Sprite frame1,
            Sprite frame2,
            Sprite frame3,
            Sprite frame4,
            Sprite frame5,
            Font regularFont,
            Font boldFont)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // 1. CombatHudCanvas
            GameObject hudGo = GameObject.Find("CombatHudCanvas");
            if (hudGo != null)
            {
                Transform hud = hudGo.transform;

                // Bars -> UIFrame_4 with 12px (3 sprite px * 4) inner padding for Fill
                StyleBar(hud.Find("PlayerHpBar"), frame4, boldFont, SumiUiStyle.ParchmentLight);
                StyleBar(hud.Find("EnemyHpBar"), frame4, boldFont, SumiUiStyle.ParchmentLight);
                StyleBar(hud.Find("EnemyAttackBar"), frame4, boldFont, SumiUiStyle.ParchmentLight);

                Transform shieldTr = hud.Find("ShieldIndicator");
                Image shieldInnerFillImg = null;
                if (shieldTr != null)
                {
                    SumiUiStyle.ApplySlicedFrame(shieldTr.GetComponent<Image>(), frame4, Color.white);

                    // Add or reuse an inner 12px-inset Fill behind ShieldText so active/idle color never distorts UIFrame_4
                    Transform fillTr = shieldTr.Find("Fill");
                    if (fillTr == null)
                    {
                        GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                        fillGo.transform.SetParent(shieldTr, false);
                        fillGo.transform.SetSiblingIndex(0);
                        fillTr = fillGo.transform;
                    }

                    RectTransform fillRt = fillTr.GetComponent<RectTransform>();
                    fillRt.anchorMin = Vector2.zero;
                    fillRt.anchorMax = Vector2.one;
                    fillRt.offsetMin = new Vector2(12f, 12f);
                    fillRt.offsetMax = new Vector2(-12f, -12f);

                    shieldInnerFillImg = fillTr.GetComponent<Image>();
                    shieldInnerFillImg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Tex_InkPixel.png");
                    shieldInnerFillImg.color = new Color(0.173f, 0.145f, 0.133f, 1f); // #2C2522 neutral dark
                    shieldInnerFillImg.raycastTarget = false;

                    StyleText(shieldTr.Find("ShieldText"), boldFont, new Color(0.722f, 0.682f, 0.604f, 1f)); // #B8AE9A
                }

                StyleText(hud.Find("EnemyInfoText"), boldFont, SumiUiStyle.DeepInk);
                StyleButton(hud.Find("NextEnemyButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);

                // SpellDock slots -> UIFrame_3
                SpellDockUI dockUI = hudGo.GetComponentInChildren<SpellDockUI>(true);
                if (dockUI != null)
                {
                    var dockSO = new SerializedObject(dockUI);
                    dockSO.FindProperty("readyBackgroundColor").colorValue = Color.white;
                    dockSO.FindProperty("cooldownBackgroundColor").colorValue = new Color(0.80f, 0.78f, 0.76f, 1f);

                    var slotsProp = dockSO.FindProperty("slots");
                    for (int i = 0; i < slotsProp.arraySize; i++)
                    {
                        var slotProp = slotsProp.GetArrayElementAtIndex(i);
                        Image bg = slotProp.FindPropertyRelative("backgroundImage").objectReferenceValue as Image;
                        if (bg != null)
                        {
                            SumiUiStyle.ApplySlicedFrame(bg, frame3, Color.white);
                        }

                        Text nameTxt = slotProp.FindPropertyRelative("nameText").objectReferenceValue as Text;
                        if (nameTxt != null)
                        {
                            nameTxt.font = regularFont;
                            nameTxt.fontStyle = FontStyle.Normal;
                            nameTxt.color = SumiUiStyle.DeepInk;
                        }

                        Text cdTxt = slotProp.FindPropertyRelative("cooldownText").objectReferenceValue as Text;
                        if (cdTxt != null)
                        {
                            cdTxt.font = boldFont;
                            cdTxt.fontStyle = FontStyle.Normal;
                            cdTxt.color = SumiUiStyle.ParchmentLight;
                        }
                    }

                    dockSO.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(dockUI);
                }

                // ResultPanel -> UIFrame_1 card + UIFrame_3 RunStatsBox + UIFrame_5 primary action + UIFrame_2 MainMenu button
                Transform resultCard = hud.Find("ResultPanel/Card");
                if (resultCard != null)
                {
                    SumiUiStyle.ApplySlicedFrame(resultCard.GetComponent<Image>(), frame1, Color.white);
                    StyleText(resultCard.Find("ResultTitleText"), boldFont, SumiUiStyle.DeepInk);
                    StyleButton(resultCard.Find("RestartButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                    StyleButton(resultCard.Find("MainMenuReturnButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);

                    Transform statsBox = resultCard.Find("RunStatsBox");
                    if (statsBox != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(statsBox.GetComponent<Image>(), frame3, Color.white);
                        StyleText(statsBox.Find("RunStatsText"), regularFont, SumiUiStyle.DeepInk);
                    }
                }

                // FloatingTextManager -> PixelifySans-Bold
                FloatingTextManager ftm = hudGo.GetComponentInChildren<FloatingTextManager>(true);
                if (ftm != null)
                {
                    var ftSO = new SerializedObject(ftm);
                    ftSO.FindProperty("boldFont").objectReferenceValue = boldFont;
                    ftSO.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(ftm);
                }

                Transform combatKoban = hud.Find("CombatKobanBadge");
                if (combatKoban != null)
                {
                    SumiUiStyle.ApplySlicedFrame(combatKoban.GetComponent<Image>(), frame4, Color.white);
                    StyleText(combatKoban.Find("KobanText"), boldFont, new Color(0.831f, 0.639f, 0.349f, 1f)); // #D4A359 gold
                }

                // TutorialHud overlay -> UIFrame_1 banner/card, UIFrame_2 Skip, UIFrame_5 Continue
                Transform tutHud = hud.Find("TutorialHud");
                if (tutHud != null)
                {
                    Transform banner = tutHud.Find("TutorialBanner");
                    if (banner != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(banner.GetComponent<Image>(), frame1, Color.white);
                        StyleText(banner.Find("BannerText"), boldFont, SumiUiStyle.DeepInk);
                    }
                    StyleButton(tutHud.Find("SkipTutorialButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                    Transform compCard = tutHud.Find("TutorialCompleteOverlay/CompleteCard");
                    if (compCard != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(compCard.GetComponent<Image>(), frame1, Color.white);
                        StyleText(compCard.Find("TitleText"), boldFont, SumiUiStyle.DeepInk);
                        StyleText(compCard.Find("SubtitleText"), regularFont, SumiUiStyle.DeepInk);
                        StyleButton(compCard.Find("ContinueButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                    }
                }

                // CombatHudUI shield inner fill, FlowComboBadge & high-contrast colors
                Transform flowBadgeTr = hud.Find("FlowComboBadge");
                if (flowBadgeTr != null)
                {
                    SumiUiStyle.ApplySlicedFrame(flowBadgeTr.GetComponent<Image>(), frame2, Color.white);
                    StyleText(flowBadgeTr.Find("Label"), boldFont, SumiUiStyle.ParchmentLight);
                }

                CombatHudUI hudUI = hudGo.GetComponent<CombatHudUI>();
                if (hudUI != null)
                {
                    var hSO = new SerializedObject(hudUI);
                    hSO.FindProperty("shieldInnerFill").objectReferenceValue = shieldInnerFillImg;
                    hSO.FindProperty("shieldInactiveColor").colorValue = new Color(0.173f, 0.145f, 0.133f, 1f);     // #2C2522
                    hSO.FindProperty("shieldActiveColor").colorValue = new Color(0.227f, 0.431f, 0.596f, 1f);       // #3A6E98
                    hSO.FindProperty("shieldTextInactiveColor").colorValue = new Color(0.722f, 0.682f, 0.604f, 1f); // #B8AE9A
                    hSO.FindProperty("shieldTextActiveColor").colorValue = SumiUiStyle.ParchmentLight;              // #F4ECD8
                    hSO.FindProperty("comboDarkFrameSprite").objectReferenceValue = frame2;
                    hSO.FindProperty("comboCrimsonFrameSprite").objectReferenceValue = frame5;
                    hSO.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(hudUI);
                }

                // Preserve KanjiGhostGuide alpha (0.18f) & sprite reference; ensure TMP font is PixelifySans-Regular SDF
                KanjiGhostGuide ghostGuide = hudGo.GetComponentInChildren<KanjiGhostGuide>(true);
                if (ghostGuide != null)
                {
                    var gSO = new SerializedObject(ghostGuide);
                    gSO.FindProperty("ghostColor").colorValue = KanjiGhostGuide.DefaultGhostColor;
                    gSO.FindProperty("hintColor").colorValue = KanjiGhostGuide.DefaultHintColor;

                    Image ghostImg = gSO.FindProperty("ghostImage").objectReferenceValue as Image;
                    if (ghostImg != null)
                    {
                        ghostImg.color = KanjiGhostGuide.DefaultGhostColor;
                        ghostImg.preserveAspect = true;
                        ghostImg.raycastTarget = false;
                        EditorUtility.SetDirty(ghostImg);
                    }

                    TMPro.TMP_Text hintTmp = gSO.FindProperty("hintLabel").objectReferenceValue as TMPro.TMP_Text;
                    if (hintTmp != null)
                    {
                        var regularTmpFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>($"{FontsDir}/PixelifySans-Regular SDF.asset");
                        if (regularTmpFont != null)
                        {
                            hintTmp.font = regularTmpFont;
                        }
                        hintTmp.color = KanjiGhostGuide.DefaultHintColor;
                        hintTmp.raycastTarget = false;
                        EditorUtility.SetDirty(hintTmp);
                    }

                    gSO.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(ghostGuide);
                }
            }

            // 2. DebugCanvas
            GameObject dbgTextGo = GameObject.Find("DebugText");
            if (dbgTextGo != null)
            {
                StyleText(dbgTextGo.transform, regularFont, SumiUiStyle.DeepInk);
            }

            // 3. RunUiCanvas (MainGame.unity)
            GameObject runCanvasGo = GameObject.Find("RunUiCanvas");
            if (runCanvasGo != null)
            {
                Transform run = runCanvasGo.transform;

                // MapPanel + MapUI (UIFrame_1 parchment outer frame + MapIcon_1..6 + UIFrame_3/5 nodes)
                Transform mapPanel = run.Find("MapPanel");
                if (mapPanel != null)
                {
                    Image mapBg = mapPanel.GetComponent<Image>();
                    if (mapBg != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(mapBg, frame1, Color.white);
                    }

                    StyleText(mapPanel.Find("TopStatusBar/HpStatusText"), boldFont, SumiUiStyle.ParchmentLight);
                    StyleText(mapPanel.Find("TopStatusBar/FloorStatusText"), boldFont, SumiUiStyle.ParchmentLight);
                    StyleText(mapPanel.Find("TopStatusBar/MapKobanBadge/KobanText"), boldFont, new Color(0.831f, 0.639f, 0.349f, 1f)); // #D4A359 gold

                    MapUI mapUI = mapPanel.GetComponent<MapUI>();
                    if (mapUI != null)
                    {
                        var mSO = new SerializedObject(mapUI);
                        mSO.FindProperty("nodeCardFrameSprite").objectReferenceValue = frame3;
                        mSO.FindProperty("bossCardFrameSprite").objectReferenceValue = frame5;
                        mSO.FindProperty("boldFont").objectReferenceValue = boldFont;

                        Sprite mIcon1 = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Map/MapIcon_1.png");
                        Sprite mIconElite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Map/MapIcon_Elite.png");
                        if (mIconElite == null) mIconElite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Map/MapIcon_2.png");
                        Sprite mIcon3 = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Map/MapIcon_3.png");
                        Sprite mIcon4 = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Map/MapIcon_4.png");
                        Sprite mIcon5 = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Map/MapIcon_5.png");
                        Sprite mIcon6 = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Map/MapIcon_6.png");
                        Sprite mIconShrine = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Map/MapIcon_Shrine.png");
                        Sprite mIconMerchant = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Map/MapIcon_Merchant.png");

                        if (mIcon1 != null) mSO.FindProperty("combatIcon").objectReferenceValue = mIcon1;
                        if (mIconElite != null) mSO.FindProperty("eliteIcon").objectReferenceValue = mIconElite;
                        if (mIcon3 != null) mSO.FindProperty("restIcon").objectReferenceValue = mIcon3;
                        if (mIcon4 != null) mSO.FindProperty("chestIcon").objectReferenceValue = mIcon4;
                        if (mIcon5 != null) mSO.FindProperty("bossIcon").objectReferenceValue = mIcon5;
                        if (mIcon6 != null) mSO.FindProperty("completedHankoIcon").objectReferenceValue = mIcon6;
                        if (mIconShrine != null) mSO.FindProperty("shrineIcon").objectReferenceValue = mIconShrine;
                        if (mIconMerchant != null) mSO.FindProperty("merchantIcon").objectReferenceValue = mIconMerchant;

                        mSO.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(mapUI);
                    }
                }

                // MainMenuPanel -> UIFrame_5 Play, UIFrame_2 Dojo & Codex & Quit & AudioMute
                Transform mm = run.Find("MainMenuPanel");
                if (mm != null)
                {
                    StyleText(mm.Find("TitleText"), boldFont, SumiUiStyle.DeepInk);
                    StyleButton(mm.Find("PlayButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                    StyleButton(mm.Find("DojoButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                    StyleButton(mm.Find("CodexButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                    StyleButton(mm.Find("QuitButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                    StyleButton(mm.Find("AudioMuteButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                    StyleButton(mm.Find("SettingsButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                    StyleButton(mm.Find("LanguageToggleButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                    StyleText(mm.Find("CareerRecordsText"), regularFont, SumiUiStyle.DeepInk);

                    Transform ascRoot = mm.Find("AscensionSelector");
                    if (ascRoot != null)
                    {
                        StyleButton(ascRoot.Find("ControlsRow/PrevButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                        StyleButton(ascRoot.Find("ControlsRow/NextButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                        StyleText(ascRoot.Find("ControlsRow/LevelText"), boldFont, SumiUiStyle.DeepInk);
                        StyleText(ascRoot.Find("SummaryText"), regularFont, SumiUiStyle.DeepInk);
                    }
                }

                // DojoPanel -> Sumi-e TopBar (UIFrame_2 buttons, DeepInk arena feedback)
                Transform dojo = run.Find("DojoPanel");
                if (dojo != null)
                {
                    Transform topBar = dojo.Find("TopBar");
                    if (topBar != null)
                    {
                        StyleButton(topBar.Find("BackButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                        StyleButton(topBar.Find("ChangeSetupButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                        StyleText(topBar.Find("DojoTitleText"), boldFont, SumiUiStyle.DeepInk);
                        StyleButton(topBar.Find("GuideToggleButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                    }

                    Transform fb = dojo.Find("FeedbackBanner");
                    if (fb != null)
                    {
                        StyleText(fb.Find("FeedbackText"), boldFont, SumiUiStyle.DeepInk);
                    }
                }

                // DojoSetupPanel -> UIFrame_1 card, UIFrame_5 Start/selected, UIFrame_2 Back/unselected
                Transform dojoSetup = run.Find("DojoSetupPanel");
                if (dojoSetup != null)
                {
                    Transform card = dojoSetup.Find("SetupCard");
                    if (card != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(card.GetComponent<Image>(), frame1, Color.white);
                        StyleText(card.Find("TitleText"), boldFont, SumiUiStyle.DeepInk);
                        StyleText(card.Find("EnemyHeaderText"), boldFont, SumiUiStyle.DeepInk);
                        StyleText(card.Find("ModeHeaderText"), boldFont, SumiUiStyle.DeepInk);
                        StyleText(card.Find("ModeDescriptionText"), regularFont, SumiUiStyle.DeepInk);

                        Transform modeRow = card.Find("ModeToggleRow");
                        if (modeRow != null)
                        {
                            StyleButton(modeRow.Find("PassiveModeButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                            StyleButton(modeRow.Find("AggressiveModeButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                        }

                        Transform btnRow = card.Find("ActionButtonsRow");
                        if (btnRow != null)
                        {
                            StyleButton(btnRow.Find("StartDojoButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                            StyleButton(btnRow.Find("SetupBackButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                        }
                    }
                }

                DojoPracticeController dojoCtrl = runCanvasGo.GetComponent<DojoPracticeController>();
                if (dojoCtrl != null)
                {
                    var dSO = new SerializedObject(dojoCtrl);
                    dSO.FindProperty("cardFrameSprite").objectReferenceValue = frame3;
                    dSO.FindProperty("darkButtonSprite").objectReferenceValue = frame2;
                    dSO.FindProperty("crimsonButtonSprite").objectReferenceValue = frame5;
                    dSO.FindProperty("boldFont").objectReferenceValue = boldFont;
                    dSO.FindProperty("regularFont").objectReferenceValue = regularFont;
                    dSO.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(dojoCtrl);
                }

                // RelicDraftPanel -> UIFrame_1 modal card + PixelifySans title + RelicDraftUI sprite/font refs
                Transform relicDraft = run.Find("RelicDraftPanel");
                if (relicDraft != null)
                {
                    Transform draftCard = relicDraft.Find("DraftCard");
                    if (draftCard != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(draftCard.GetComponent<Image>(), frame1, Color.white);
                        StyleText(draftCard.Find("TitleText"), boldFont, SumiUiStyle.DeepInk);
                    }

                    RelicDraftUI draftUI = relicDraft.GetComponent<RelicDraftUI>();
                    if (draftUI != null)
                    {
                        var rdSO = new SerializedObject(draftUI);
                        rdSO.FindProperty("cardFrameSprite").objectReferenceValue = frame3;
                        rdSO.FindProperty("cardPressedSprite").objectReferenceValue = frame5;
                        rdSO.FindProperty("boldFont").objectReferenceValue = boldFont;
                        rdSO.FindProperty("regularFont").objectReferenceValue = regularFont;
                        rdSO.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(draftUI);
                    }
                }

                // ShrineEventPanel -> UIFrame_1 card, UIFrame_5 Risk & Return buttons, UIFrame_2 Safe button
                Transform shrinePanel = run.Find("ShrineEventPanel");
                if (shrinePanel != null)
                {
                    Transform sCard = shrinePanel.Find("ShrineCard");
                    if (sCard != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(sCard.GetComponent<Image>(), frame1, Color.white);
                        StyleText(sCard.Find("TitleText"), boldFont, SumiUiStyle.DeepInk);
                        StyleText(sCard.Find("DescriptionText"), regularFont, SumiUiStyle.DeepInk);
                        StyleText(sCard.Find("HpStatusText"), boldFont, SumiUiStyle.DeepInk);

                        Transform choices = sCard.Find("ChoicesGroup");
                        if (choices != null)
                        {
                            StyleButton(choices.Find("OptionAButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                            StyleButton(choices.Find("OptionBButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                            StyleButton(choices.Find("OptionCButton"), frame3, boldFont, SumiUiStyle.DeepInk);
                        }

                        Transform outcome = sCard.Find("OutcomeGroup");
                        if (outcome != null)
                        {
                            StyleText(outcome.Find("OutcomeText"), boldFont, SumiUiStyle.DeepInk);
                            StyleButton(outcome.Find("ReturnToMapButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                        }
                    }
                }

                // CampfirePanel -> UIFrame_1 card, UIFrame_3 options (UIFrame_5 pressed), UIFrame_5 Return button
                Transform campfirePanel = run.Find("CampfirePanel");
                if (campfirePanel != null)
                {
                    Transform cfCard = campfirePanel.Find("CampfireCard");
                    if (cfCard != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(cfCard.GetComponent<Image>(), frame1, Color.white);
                        StyleText(cfCard.Find("TitleText"), boldFont, SumiUiStyle.DeepInk);
                        StyleText(cfCard.Find("StatusText"), regularFont, SumiUiStyle.DeepInk);

                        Transform choices = cfCard.Find("ChoicesGroup");
                        if (choices != null)
                        {
                            StyleButton(choices.Find("RestButton"), frame3, boldFont, SumiUiStyle.DeepInk);
                            StyleButton(choices.Find("SharpenButton"), frame3, boldFont, SumiUiStyle.DeepInk);
                        }

                        Transform outcome = cfCard.Find("OutcomeGroup");
                        if (outcome != null)
                        {
                            StyleText(outcome.Find("OutcomeText"), boldFont, SumiUiStyle.DeepInk);
                            StyleButton(outcome.Find("ReturnToMapButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                        }

                        Transform picker = cfCard.Find("UpgradePickerGroup");
                        if (picker != null)
                        {
                            StyleButton(picker.Find("UpgradeBackButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                        }
                    }

                    CampfireUI cfUI = campfirePanel.GetComponent<CampfireUI>();
                    if (cfUI != null)
                    {
                        var cfSO = new SerializedObject(cfUI);
                        cfSO.FindProperty("optionNormalSprite").objectReferenceValue = frame3;
                        cfSO.FindProperty("optionPressedSprite").objectReferenceValue = frame5;
                        cfSO.FindProperty("boldFont").objectReferenceValue = boldFont;
                        cfSO.FindProperty("regularFont").objectReferenceValue = regularFont;
                        cfSO.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(cfUI);
                    }
                }

                // MerchantPanel -> UIFrame_1 card, UIFrame_3 shop slots, UIFrame_2/4 buy buttons, UIFrame_5 Return button
                Transform merchantPanel = run.Find("MerchantPanel");
                if (merchantPanel != null)
                {
                    Transform mCard = merchantPanel.Find("MerchantCard");
                    if (mCard != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(mCard.GetComponent<Image>(), frame1, Color.white);
                        StyleText(mCard.Find("HeaderRow/TitleText"), boldFont, SumiUiStyle.DeepInk);
                        StyleText(mCard.Find("StatusRow/KobanAmountText"), boldFont, new Color(0.55f, 0.38f, 0.08f, 1f));
                        StyleText(mCard.Find("StatusRow/HpStatusText"), boldFont, SumiUiStyle.DeepInk);

                        Transform grid = mCard.Find("ShopGrid");
                        if (grid != null)
                        {
                            for (int s = 0; s < 4; s++)
                            {
                                Transform slot = grid.Find($"Slot_{s}");
                                if (slot == null) continue;
                                SumiUiStyle.ApplySlicedFrame(slot.GetComponent<Image>(), frame3, Color.white);
                                StyleText(slot.Find("NameText"), boldFont, SumiUiStyle.DeepInk);
                                StyleText(slot.Find("DescText"), regularFont, SumiUiStyle.DeepInk);
                                StyleButton(slot.Find("BuyButton"), frame2, boldFont, new Color(0.831f, 0.639f, 0.349f, 1f));
                            }
                        }

                        StyleButton(mCard.Find("ReturnToMapButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                    }

                    MerchantUI mUI = merchantPanel.GetComponent<MerchantUI>();
                    if (mUI != null)
                    {
                        var mSO = new SerializedObject(mUI);
                        mSO.FindProperty("cardFrameSprite").objectReferenceValue = frame3;
                        mSO.FindProperty("buyButtonNormalSprite").objectReferenceValue = frame2;
                        mSO.FindProperty("buyButtonDisabledSprite").objectReferenceValue = frame4;

                        Sprite sharpenSp = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Kanji/KanjiIcon_1.png");
                        Sprite healSp = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Kanji/KanjiIcon_6.png");
                        Sprite maxHpSp = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Map/MapIcon_3.png");
                        if (sharpenSp != null) mSO.FindProperty("sharpenIconSprite").objectReferenceValue = sharpenSp;
                        if (healSp != null) mSO.FindProperty("healPotionIconSprite").objectReferenceValue = healSp;
                        if (maxHpSp != null) mSO.FindProperty("maxHpFallbackIconSprite").objectReferenceValue = maxHpSp;

                        mSO.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(mUI);
                    }
                }

                // RelicHudBar -> UIFrame_1 tooltip + PixelifySans title/desc
                Transform relicHud = run.Find("RelicHudBar");
                if (relicHud != null)
                {
                    Transform tip = relicHud.Find("TooltipBox");
                    if (tip != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(tip.GetComponent<Image>(), frame1, Color.white);
                        StyleText(tip.Find("TooltipTitle"), boldFont, SumiUiStyle.DeepInk);
                        StyleText(tip.Find("TooltipDescription"), regularFont, SumiUiStyle.DeepInk);
                    }
                }

                // PauseToggleButton (||) -> UIFrame_2
                StyleButton(run.Find("PauseToggleButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);

                // PausePanel -> UIFrame_1 card, UIFrame_5 Resume, UIFrame_2 Codex & MainMenu
                Transform pauseCardFrame = run.Find("PausePanel/CardFrame");
                if (pauseCardFrame != null)
                {
                    SumiUiStyle.ApplySlicedFrame(pauseCardFrame.GetComponent<Image>(), frame1, Color.white);
                    Transform cardFill = pauseCardFrame.Find("CardFill");
                    if (cardFill != null)
                    {
                        Image fillImg = cardFill.GetComponent<Image>();
                        if (fillImg != null) fillImg.color = new Color(1f, 1f, 1f, 0f); // Transparent so UIFrame_1 shines cleanly

                        StyleText(cardFill.Find("TitleText"), boldFont, SumiUiStyle.DeepInk);
                        StyleText(cardFill.Find("SfxVolumeLabel"), regularFont, SumiUiStyle.DeepInk);
                        StyleButton(cardFill.Find("ResumeButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                        StyleButton(cardFill.Find("CodexButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                        StyleButton(cardFill.Find("SettingsButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                        StyleButton(cardFill.Find("AudioMuteButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                        StyleButton(cardFill.Find("HapticsToggleButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                        StyleButton(cardFill.Find("MainMenuButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                    }
                }

                // ChestPanel -> UIFrame_1 parchment backdrop + UIFrame_3 reward card + UIFrame_5 buttons + ChestOpen_1..5
                Transform chest = run.Find("ChestPanel");
                if (chest != null)
                {
                    Image chestBg = chest.GetComponent<Image>();
                    if (chestBg != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(chestBg, frame1, Color.white);
                    }

                    StyleText(chest.Find("HeaderTitleText"), boldFont, SumiUiStyle.DeepInk);
                    StyleText(chest.Find("TapHintText"), boldFont, SumiUiStyle.DeepInk);
                    StyleButton(chest.Find("OpenChestButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);

                    Transform rewardRoot = chest.Find("RewardRevealGroup");
                    Transform rFrame = rewardRoot != null ? rewardRoot.Find("RewardCardFrame") : chest.Find("RewardCardFrame");
                    if (rFrame != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(rFrame.GetComponent<Image>(), frame3, Color.white);
                        Transform rFill = rFrame.Find("RewardCardFill");
                        if (rFill != null)
                        {
                            Image fImg = rFill.GetComponent<Image>();
                            if (fImg != null) fImg.color = new Color(1f, 1f, 1f, 0f);
                            StyleText(rFill.Find("RewardNameText"), boldFont, SumiUiStyle.DeepInk);
                            StyleText(rFill.Find("RewardDescriptionText"), regularFont, SumiUiStyle.DeepInk);
                        }
                    }

                    Transform claimBtnTr = rewardRoot != null ? rewardRoot.Find("ClaimButton") : chest.Find("ClaimButton");
                    StyleButton(claimBtnTr, frame5, boldFont, SumiUiStyle.ParchmentLight);

                    ChestOpenAnimator chestAnim = chest.GetComponent<ChestOpenAnimator>();
                    if (chestAnim != null)
                    {
                        var caSO = new SerializedObject(chestAnim);
                        var framesProp = caSO.FindProperty("frames");
                        framesProp.arraySize = 5;
                        for (int f = 0; f < 5; f++)
                        {
                            Sprite fSp = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Project/Art/UI/Chest/ChestOpen_{f + 1}.png");
                            if (fSp != null) framesProp.GetArrayElementAtIndex(f).objectReferenceValue = fSp;
                        }
                        caSO.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(chestAnim);
                    }
                }

                // RestPanel -> UIFrame_1 card + UIFrame_5 Heal button
                Transform rest = run.Find("RestPanel");
                if (rest != null)
                {
                    Transform rFrame = rest.Find("CardFrame");
                    if (rFrame != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(rFrame.GetComponent<Image>(), frame1, Color.white);
                        Transform rFill = rFrame.Find("CardFill");
                        if (rFill != null)
                        {
                            Image fImg = rFill.GetComponent<Image>();
                            if (fImg != null) fImg.color = new Color(1f, 1f, 1f, 0f);
                            StyleText(rFill.Find("TitleText"), boldFont, SumiUiStyle.DeepInk);
                            StyleText(rFill.Find("HpInfoText"), regularFont, SumiUiStyle.DeepInk);
                            StyleButton(rFill.Find("HealButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                        }
                    }
                }

                // SpellCodexPanel -> UIFrame_3 rows + UIFrame_2 Close button
                Transform settingsPanel = run.Find("SettingsPanel");
                if (settingsPanel != null)
                {
                    Transform sCard = settingsPanel.Find("SettingsCard");
                    if (sCard != null)
                    {
                        SumiUiStyle.ApplySlicedFrame(sCard.GetComponent<Image>(), frame1, Color.white);
                        StyleText(sCard.Find("TitleText"), boldFont, SumiUiStyle.DeepInk);
                        StyleText(sCard.Find("AmbienceRow/Label"), boldFont, SumiUiStyle.DeepInk);
                        StyleText(sCard.Find("AmbienceRow/PercentText"), boldFont, new Color(0.55f, 0.38f, 0.08f, 1f));
                        StyleText(sCard.Find("SfxRow/Label"), boldFont, SumiUiStyle.DeepInk);
                        StyleText(sCard.Find("SfxRow/PercentText"), boldFont, new Color(0.55f, 0.38f, 0.08f, 1f));
                        StyleButton(sCard.Find("LanguageButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                        StyleButton(sCard.Find("ScreenShakeButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                        StyleButton(sCard.Find("HapticsButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                        StyleButton(sCard.Find("ReplayTutorialButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);
                        StyleButton(sCard.Find("CloseButton"), frame5, boldFont, SumiUiStyle.ParchmentLight);
                    }

                    SettingsUI sUI = settingsPanel.GetComponent<SettingsUI>();
                    if (sUI != null)
                    {
                        var stSO = new SerializedObject(sUI);
                        stSO.FindProperty("toggleOnSprite").objectReferenceValue = frame5;
                        stSO.FindProperty("toggleOffSprite").objectReferenceValue = frame2;
                        stSO.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(sUI);
                    }
                }

                // SpellCodexPanel -> UIFrame_3 rows + UIFrame_2 Close button
                Transform codex = run.Find("SpellCodexPanel");
                if (codex != null)
                {
                    StyleText(codex.Find("TitleText"), boldFont, SumiUiStyle.DeepInk);
                    StyleButton(codex.Find("CloseButton"), frame2, boldFont, SumiUiStyle.ParchmentLight);

                    SpellCodexUI codexUI = codex.GetComponent<SpellCodexUI>();
                    if (codexUI != null)
                    {
                        var cSO = new SerializedObject(codexUI);
                        cSO.FindProperty("cardFrameSprite").objectReferenceValue = frame3;
                        cSO.FindProperty("boldFont").objectReferenceValue = boldFont;
                        cSO.FindProperty("regularFont").objectReferenceValue = regularFont;
                        cSO.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(codexUI);
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static void StyleBar(Transform barRoot, Sprite frame4, Font boldFont, Color labelColor)
        {
            if (barRoot == null)
            {
                return;
            }

            SumiUiStyle.ApplySlicedFrame(barRoot.GetComponent<Image>(), frame4, Color.white);

            // Inset inner Fill bar strictly inside the 3px sprite border (3 * 4 = 12 Canvas px)
            Transform fillTr = barRoot.Find("Fill");
            if (fillTr != null)
            {
                RectTransform rt = fillTr.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(12f, 12f);
                rt.offsetMax = new Vector2(-12f, -12f);
            }

            StyleText(barRoot.Find("ValueText"), boldFont, labelColor);
        }

        private static void StyleButton(Transform buttonTr, Sprite frameSprite, Font font, Color textColor)
        {
            if (buttonTr == null)
            {
                return;
            }

            Image img = buttonTr.GetComponent<Image>();
            SumiUiStyle.ApplySlicedFrame(img, frameSprite, Color.white);
            StyleText(buttonTr.Find("Label"), font, textColor);
        }

        private static void StyleText(Transform textTr, Font font, Color color)
        {
            if (textTr == null)
            {
                return;
            }

            Text txt = textTr.GetComponent<Text>();
            if (txt != null)
            {
                txt.font = font;
                txt.fontStyle = FontStyle.Normal;
                txt.color = color;
            }
        }
    }
}
