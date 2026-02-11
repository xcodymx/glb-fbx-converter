// GLB ↔ FBX Converter v1.7
// Copyright (c) 2025 Cody. All rights reserved.
// Licensed under the MIT License. See LICENSE.md in the package root for details.

#if UNITY_EDITOR && HAS_GLTFAST && HAS_FBX_EXPORTER
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEditor.Formats.Fbx.Exporter;
using GLTFast;

namespace CodyTools.GLBFBXConverter
{

/// <summary>
/// Editor tool that converts GLB files to FBX with mesh and textures preserved.
/// Requires: com.unity.cloud.gltfast and com.unity.formats.fbx
/// These packages are detected and installed automatically via GLBtoFBXSetup.
/// </summary>
public class GLBtoFBXConverter : EditorWindow
{
    private const string VERSION = "v1.7";
    private const string AUTHOR = "Cody";
    private const string OUTPUT_FOLDER_PREF_KEY = "GLBtoFBX_OutputFolder";
    private const string USE_IMPORT_NAME_PREF_KEY = "GLBtoFBX_UseImportName";
    private const string DEPS_COLLAPSED_PREF_KEY = "GLBtoFBX_DepsCollapsed";
    private const string INPUT_PATH_PREF_KEY = "GLBtoFBX_InputPath";
    private const string EXPORT_NAME_PREF_KEY = "GLBtoFBX_ExportName";
    private const string VERBOSE_LOG_PREF_KEY = "GLBtoFBX_VerboseLog";
    private const string SUBFOLDER_PREF_KEY = "GLBtoFBX_SubfolderPerFile";
    private const string AUTO_PREFAB_PREF_KEY = "GLBtoFBX_AutoPrefab";
    private const string SCALE_OVERRIDE_PREF_KEY = "GLBtoFBX_ScaleOverride";
    private const string HISTORY_PREF_KEY = "GLBtoFBX_History";
    private const string OPTIONS_COLLAPSED_PREF_KEY = "GLBtoFBX_OptionsCollapsed";
    private const string MATERIAL_PRESET_PREF_KEY = "GLBtoFBX_MaterialPreset";
    private const string TEXTURE_RESIZE_PREF_KEY = "GLBtoFBX_TextureResize";
    private const string AUTO_LOD_PREF_KEY = "GLBtoFBX_AutoLOD";
    private const string LOD_LEVELS_PREF_KEY = "GLBtoFBX_LODLevels";
    private const string TEXTURE_FORMAT_PREF_KEY = "GLBtoFBX_TextureFormat";
    private const string EXTRACT_ANIMS_PREF_KEY = "GLBtoFBX_ExtractAnims";
    private const string MESH_OPTIMIZE_PREF_KEY = "GLBtoFBX_MeshOptimize";
    private const string CONVERSION_MODE_PREF_KEY = "GLBtoFBX_ConversionMode";
    private const int MAX_HISTORY = 10;

    private static readonly string DEFAULT_FBX_FOLDER = Path.Combine(Application.dataPath, "FBX");
    private static readonly string DEFAULT_GLB_FOLDER = Path.Combine(Application.dataPath, "GLB");

    // Package identifiers
    private const string GLTFAST_PACKAGE = "com.unity.cloud.gltfast";
    private const string FBX_PACKAGE = "com.unity.formats.fbx";

    // Git URLs for dependency info
    private const string GLTFAST_GIT_URL = "https://github.com/Unity-Technologies/com.unity.cloud.gltfast.git";
    private const string FBX_GIT_URL = "https://github.com/Unity-Technologies/com.unity.formats.fbx.git";

    private string inputPath = "";
    private string outputFolder = "";
    private string exportName = "";
    private bool useImportName = true;
    private bool depsCollapsed = false;
    private bool isConverting = false;
    private bool locateAfterConvert = false;
    private string statusMessage = "";
    private string lastExportedFbxAssetPath = "";
    private Vector2 scrollPos;
    private Vector2 logScrollPos;
    private List<string> log = new List<string>();
    private double conversionStartTime;
    private string lastConversionDuration = "";
    private bool verboseLog = false;
    private bool subfolderPerFile = false;
    private bool autoPrefab = false;
    private float scaleOverride = 1.0f;
    private List<string> conversionHistory = new List<string>(); // asset paths of recently converted FBXs
    private bool historyCollapsed = true;
    private bool optionsCollapsed = false;
    private int materialPreset = 0; // 0=Auto-detect, 1=URP Lit, 2=Standard, 3=Unlit
    private int textureResize = 0;  // 0=Original, 1=2048, 2=1024, 3=512, 4=256
    private bool autoLOD = false;
    private int lodLevels = 3; // 1-4 LOD levels

    // Conversion stats (populated after each conversion)
    private string lastStatsText = "";
    private long lastSourceFileSize = 0;
    private long lastOutputFileSize = 0;
    private int lastVertexCount = 0;
    private int lastTriangleCount = 0;
    private int lastMeshCount = 0;
    private int lastMaterialCount = 0;
    private int lastTextureCount = 0;
    private int textureFormat = 0;  // 0=PNG, 1=TGA, 2=EXR (HDR), 3=JPEG
    private bool extractAnimations = true;
    private bool meshOptimize = false;

    // Conversion mode: 0 = GLB→FBX (default), 1 = FBX→GLB (reverse)
    private int conversionMode = 0;

    // Preview thumbnail
    private Texture2D previewTexture = null;
    private string previewSourcePath = ""; // tracks which file generated the current preview

    // Cached File.Exists result to avoid hitting filesystem every OnGUI frame
    private string _cachedInputPathForExists = null;
    private bool _cachedInputPathExists = false;

    // Batch conversion list (populated by multi-file drag-and-drop or Add Files button)
    [System.Serializable]
    private class BatchEntry
    {
        public string sourcePath;
        public string exportName;
        public BatchEntry(string path)
        {
            sourcePath = path;
            exportName = Path.GetFileNameWithoutExtension(path);
        }
    }
    private List<BatchEntry> batchList = new List<BatchEntry>();
    private int batchTotal = 0;
    private int batchCompleted = 0;
    private Vector2 batchScrollPos;

    // ================================================================
    //  CACHED GUI STYLES (lazily initialized once per domain reload)
    // ================================================================

    // Section accent colors
    private static readonly Color AccentImport = new Color(0.35f, 0.55f, 0.85f);
    private static readonly Color AccentExportName = new Color(0.35f, 0.75f, 0.45f);
    private static readonly Color AccentExportLoc = new Color(0.85f, 0.55f, 0.25f);
    private static readonly Color AccentOptions = new Color(0.55f, 0.55f, 0.6f);
    private static readonly Color AccentHistory = new Color(0.65f, 0.5f, 0.75f);
    private static readonly Color AccentBatch = new Color(0.75f, 0.6f, 0.35f);
    private static readonly Color HeaderBg = new Color(0.16f, 0.20f, 0.26f);

    // Cached colors used every OnGUI frame (avoids per-frame struct allocations)
    private static readonly Color DropBgNormal = new Color(0.18f, 0.18f, 0.18f, 1f);
    private static readonly Color DropBgActive = new Color(0.15f, 0.35f, 0.15f, 1f);
    private static readonly Color DropBorderNormal = new Color(0.35f, 0.35f, 0.35f);
    private static readonly Color DropBorderActive = new Color(0.3f, 0.8f, 0.3f);
    private static readonly Color PreviewCardBg = new Color(0.12f, 0.12f, 0.12f);
    private static readonly Color PreviewCardBorder = new Color(0.3f, 0.3f, 0.3f);
    private static readonly Color ConvertBtnGreenBg = new Color(0.3f, 0.7f, 0.35f);
    private static readonly Color ConvertBtnBlueBg = new Color(0.35f, 0.5f, 0.8f);
    private static readonly Color StatsBg = new Color(0.15f, 0.22f, 0.15f, 0.5f);
    private static readonly Color LogBg = new Color(0.13f, 0.13f, 0.13f);
    private static readonly Color OptionSeparator = new Color(0.35f, 0.35f, 0.35f);

    // Cached GUIContent for controls with tooltips (avoids per-frame allocations)
    private static readonly GUIContent GC_UseImportName = new GUIContent("Use import filename as default name",
        "When enabled, the export name is automatically set to match the imported filename. Uncheck to type a custom name.");
    private static readonly GUIContent GC_SubfolderPerFile = new GUIContent("Create subfolder per file",
        "Creates a separate folder named after each file inside the output directory.");
    private static readonly GUIContent GC_AutoPrefab = new GUIContent("Create prefab from model",
        "Automatically generates a .prefab asset from the exported FBX.");
    private static readonly GUIContent GC_GenerateLODs = new GUIContent("Generate LODs",
        "Creates Level of Detail meshes. LOD0 = original, LOD1 ~50%, LOD2 ~25%, LOD3 ~12%. A LODGroup component is added for automatic distance-based switching.");
    private static readonly GUIContent GC_LODLevels = new GUIContent("Levels:", "Number of LOD levels (including LOD0).");
    private static readonly GUIContent GC_OptimizeMeshes = new GUIContent("Optimize meshes",
        "Reorders vertices/triangles for better GPU cache performance. Free performance gain, zero visual change.");
    private static readonly GUIContent GC_Scale = new GUIContent("Scale:", "Multiplies model size before export. Default = 1 (no change).");
    private static readonly GUIContent GC_TexFormat = new GUIContent("Format:",
        "PNG: Lossless, supports transparency.\nTGA: Uncompressed Targa.\nEXR: HDR float precision.\nJPEG: Lossy, smaller files, no alpha. Normal maps always saved as PNG.");
    private static readonly GUIContent GC_TexMaxSize = new GUIContent("Max Size:",
        "Caps texture dimensions. Original = no resize. Useful for high-res marketplace models.");
    private static readonly GUIContent GC_MaterialPreset = new GUIContent("Material Preset:",
        "Auto-detect: URP Lit if available, else Standard.\nURP Lit / Standard / Unlit: Forces that shader.");
    private static readonly GUIContent GC_ExtractAnims = new GUIContent("Extract animations",
        "Saves embedded animation clips as separate .anim assets.");
    private static readonly GUIContent GC_Verbose = new GUIContent("Verbose", "Show detailed diagnostics.");

    // Cached popup arrays (avoids per-frame array allocations)
    private static readonly string[] PopupFormatNames = { "PNG", "TGA", "EXR (HDR)", "JPEG" };
    private static readonly string[] PopupResizeNames = { "Original", "2048", "1024", "512", "256" };
    private static readonly string[] PopupPresetNames = { "Auto-detect", "URP Lit", "Standard", "Unlit" };
    private static readonly string[] TexExtensions = { ".png", ".tga", ".exr", ".jpg" };
    private static readonly int[] ResizeCaps = { 0, 2048, 1024, 512, 256 };

    // Cached subtitle string (constant, never changes)
    private static readonly string SubtitleText = $"{VERSION}  \u2022  by {AUTHOR}  \u2022  Converts .glb/.gltf to .fbx with textures";
    private static readonly string SubtitleTextReverse = $"{VERSION}  \u2022  by {AUTHOR}  \u2022  Converts .fbx to .glb (glTF-binary)";
    private static readonly string FooterText = $"{VERSION} GLBtoFBX by {AUTHOR}";

    // Cached invalid filename chars (Path.GetInvalidFileNameChars() allocates a new array each call)
    private static readonly char[] InvalidFileNameChars = Path.GetInvalidFileNameChars();

    // Cached shader property name arrays for texture lookups in Step 4
    // (avoids allocating new arrays per material entry)
    private static readonly string[] AlbedoProps = { "_BaseColorTexture", "baseColorTexture", "_BaseMap", "_MainTex", "_AlbedoMap" };
    private static readonly string[] MetallicProps = { "_MetallicGlossMap", "_MetallicMap", "metallicRoughnessTexture" };
    private static readonly string[] NormalProps = { "_BumpMap", "_NormalMap", "normalTexture", "_NormalMapTexture" };
    private static readonly string[] OcclusionProps = { "_OcclusionMap", "occlusionTexture" };
    private static readonly string[] EmissionTexProps = { "_EmissionMap", "emissiveTexture", "_EmissiveTexture" };

    // Cached drop zone label strings (avoids per-frame string allocation)
    private const string DropLabelActive = "\u2193  Drop GLB/glTF file(s) here  \u2193";
    private const string DropLabelNormal = "\u2191  Drag & drop GLB/glTF files here  \u2191";
    private const string DropLabelActiveReverse = "\u2193  Drop FBX file(s) here  \u2193";
    private const string DropLabelNormalReverse = "\u2191  Drag & drop FBX files here  \u2191";

    // Conversion mode popup
    private static readonly string[] ConversionModeNames = { "GLB \u2192 FBX", "FBX \u2192 GLB" };

    private static GUIStyle s_titleStyle;
    private static GUIStyle s_subtitleStyle;
    private static GUIStyle s_SectionHeaderStyle;
    private static GUIStyle s_InputFieldStyle;
    private static GUIStyle s_exportFieldStyle;
    private static GUIStyle s_depIconInstalledStyle;
    private static GUIStyle s_depIconMissingStyle;
    private static GUIStyle s_urlStyle;
    private static GUIStyle s_depSummaryInstalledStyle;
    private static GUIStyle s_depSummaryMissingStyle;
    private static GUIStyle s_dropZoneLabelStyle;
    private static GUIStyle s_convertBtnGreenStyle;
    private static GUIStyle s_convertBtnBlueStyle;
    private static GUIStyle s_logEntryStyle;
    private static GUIStyle s_statsLabelStyle;
    private static GUIStyle s_closeBtnStyle;

    private static GUIStyle TitleStyle => s_titleStyle ??= new GUIStyle(EditorStyles.boldLabel)
    {
        fontSize = 20, alignment = TextAnchor.MiddleCenter,
        normal = { textColor = Color.white }
    };
    private static GUIStyle SubtitleStyle => s_subtitleStyle ??= new GUIStyle(EditorStyles.miniLabel)
    {
        alignment = TextAnchor.MiddleCenter,
        normal = { textColor = new Color(0.6f, 0.65f, 0.7f) }
    };
    private static GUIStyle SectionHeaderStyle => s_SectionHeaderStyle ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
    private static GUIStyle InputFieldStyle => s_InputFieldStyle ??= new GUIStyle(EditorStyles.textField) { fontSize = 12, fixedHeight = 24 };
    private static GUIStyle ExportFieldStyle => s_exportFieldStyle ??= new GUIStyle(EditorStyles.textField) { fontSize = 14, fixedHeight = 28, fontStyle = FontStyle.Bold };
    private static GUIStyle DepIconInstalledStyle => s_depIconInstalledStyle ??= new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = new Color(0.2f, 0.8f, 0.2f) }, fontSize = 14 };
    private static GUIStyle DepIconMissingStyle => s_depIconMissingStyle ??= new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = new Color(0.9f, 0.2f, 0.2f) }, fontSize = 14 };
    private static GUIStyle UrlStyle => s_urlStyle ??= new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, normal = { textColor = new Color(0.6f, 0.7f, 1f) } };
    private static GUIStyle DepSummaryInstalledStyle => s_depSummaryInstalledStyle ??= new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = new Color(0.2f, 0.8f, 0.2f) } };
    private static GUIStyle DepSummaryMissingStyle => s_depSummaryMissingStyle ??= new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = new Color(0.9f, 0.6f, 0.2f) } };
    private static GUIStyle DropZoneLabelStyle => s_dropZoneLabelStyle ??= new GUIStyle(EditorStyles.centeredGreyMiniLabel) { fontSize = 12 };
    private static Font s_monoFont;
    private static Font MonoFont
    {
        get
        {
            if (s_monoFont == null)
            {
                // CreateDynamicFontFromOSFont always returns non-null (Unity provides a
                // fallback even for non-existent font names). Use Font.GetOSInstalledFontNames()
                // to verify the font actually exists before creating it.
                var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
                string[] monos = { "Menlo", "Consolas", "Courier New", "Liberation Mono" };
                foreach (var name in monos)
                {
                    if (installed.Contains(name))
                    {
                        s_monoFont = Font.CreateDynamicFontFromOSFont(name, 10);
                        break;
                    }
                }
                // Final fallback: use whatever Unity gives us for "Courier New" (widely available)
                if (s_monoFont == null)
                    s_monoFont = Font.CreateDynamicFontFromOSFont("Courier New", 10);
            }
            return s_monoFont;
        }
    }
    private static GUIStyle LogEntryStyle => s_logEntryStyle ??= new GUIStyle(EditorStyles.miniLabel) { font = MonoFont, richText = true };
    private static GUIStyle StatsLabelStyle => s_statsLabelStyle ??= new GUIStyle(EditorStyles.wordWrappedMiniLabel) { richText = true };

    private static GUIStyle GetConvertBtnGreenStyle()
    {
        if (s_convertBtnGreenStyle == null)
        {
            s_convertBtnGreenStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 13, fontStyle = FontStyle.Bold, fixedHeight = 38
            };
            s_convertBtnGreenStyle.normal.textColor = Color.white;
            s_convertBtnGreenStyle.hover.textColor = Color.white;
        }
        return s_convertBtnGreenStyle;
    }

    private static GUIStyle GetConvertBtnBlueStyle()
    {
        if (s_convertBtnBlueStyle == null)
        {
            s_convertBtnBlueStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12, fontStyle = FontStyle.Bold, fixedHeight = 34
            };
            s_convertBtnBlueStyle.normal.textColor = new Color(0.85f, 0.9f, 1f);
            s_convertBtnBlueStyle.hover.textColor = Color.white;
        }
        return s_convertBtnBlueStyle;
    }

    private static GUIStyle GetCloseBtnStyle()
    {
        if (s_closeBtnStyle == null)
        {
            s_closeBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 10, fixedHeight = 22
            };
            s_closeBtnStyle.normal.textColor = new Color(0.65f, 0.65f, 0.65f);
        }
        return s_closeBtnStyle;
    }

    private void OnEnable()
    {
        // Set a comfortable default window size on first open
        minSize = new Vector2(480, 600);
        if (position.width < 500 || position.height < 620)
            position = new Rect(position.x, position.y, 520, 720);

        // Clean up stale preview texture from before domain reload
        // (OnDestroy is not called during domain reloads, so the texture object leaks)
        if (previewTexture != null)
        {
            DestroyImmediate(previewTexture);
            previewTexture = null;
            previewSourcePath = "";
        }

        // Load all saved preferences
        outputFolder = EditorPrefs.GetString(OUTPUT_FOLDER_PREF_KEY, "");
        useImportName = EditorPrefs.GetBool(USE_IMPORT_NAME_PREF_KEY, true);
        depsCollapsed = EditorPrefs.GetBool(DEPS_COLLAPSED_PREF_KEY, false);
        inputPath = EditorPrefs.GetString(INPUT_PATH_PREF_KEY, "");
        exportName = EditorPrefs.GetString(EXPORT_NAME_PREF_KEY, "");
        verboseLog = EditorPrefs.GetBool(VERBOSE_LOG_PREF_KEY, false);
        subfolderPerFile = EditorPrefs.GetBool(SUBFOLDER_PREF_KEY, false);
        autoPrefab = EditorPrefs.GetBool(AUTO_PREFAB_PREF_KEY, false);
        scaleOverride = EditorPrefs.GetFloat(SCALE_OVERRIDE_PREF_KEY, 1.0f);
        optionsCollapsed = EditorPrefs.GetBool(OPTIONS_COLLAPSED_PREF_KEY, false);
        materialPreset = EditorPrefs.GetInt(MATERIAL_PRESET_PREF_KEY, 0);
        textureResize = EditorPrefs.GetInt(TEXTURE_RESIZE_PREF_KEY, 0);
        autoLOD = EditorPrefs.GetBool(AUTO_LOD_PREF_KEY, false);
        lodLevels = EditorPrefs.GetInt(LOD_LEVELS_PREF_KEY, 3);
        textureFormat = EditorPrefs.GetInt(TEXTURE_FORMAT_PREF_KEY, 0);
        extractAnimations = EditorPrefs.GetBool(EXTRACT_ANIMS_PREF_KEY, true);
        meshOptimize = EditorPrefs.GetBool(MESH_OPTIMIZE_PREF_KEY, false);
        conversionMode = EditorPrefs.GetInt(CONVERSION_MODE_PREF_KEY, 0);
        LoadHistory();

        if (string.IsNullOrEmpty(outputFolder) || !Directory.Exists(outputFolder))
        {
            outputFolder = conversionMode == 1 ? DEFAULT_GLB_FOLDER : DEFAULT_FBX_FOLDER;
            EnsureOutputFolderExists();
        }

        // Clear input path if the file no longer exists
        if (!string.IsNullOrEmpty(inputPath) && !File.Exists(inputPath))
        {
            inputPath = "";
            exportName = "";
        }
    }

    private void OnDisable()
    {
        // Save all state so it survives domain reloads (play mode, recompile)
        EditorPrefs.SetString(OUTPUT_FOLDER_PREF_KEY, outputFolder);
        EditorPrefs.SetBool(USE_IMPORT_NAME_PREF_KEY, useImportName);
        EditorPrefs.SetBool(DEPS_COLLAPSED_PREF_KEY, depsCollapsed);
        EditorPrefs.SetString(INPUT_PATH_PREF_KEY, inputPath);
        EditorPrefs.SetString(EXPORT_NAME_PREF_KEY, exportName);
        EditorPrefs.SetBool(VERBOSE_LOG_PREF_KEY, verboseLog);
        EditorPrefs.SetBool(SUBFOLDER_PREF_KEY, subfolderPerFile);
        EditorPrefs.SetBool(AUTO_PREFAB_PREF_KEY, autoPrefab);
        EditorPrefs.SetFloat(SCALE_OVERRIDE_PREF_KEY, scaleOverride);
        EditorPrefs.SetBool(OPTIONS_COLLAPSED_PREF_KEY, optionsCollapsed);
        EditorPrefs.SetInt(MATERIAL_PRESET_PREF_KEY, materialPreset);
        EditorPrefs.SetInt(TEXTURE_RESIZE_PREF_KEY, textureResize);
        EditorPrefs.SetBool(AUTO_LOD_PREF_KEY, autoLOD);
        EditorPrefs.SetInt(LOD_LEVELS_PREF_KEY, lodLevels);
        EditorPrefs.SetInt(TEXTURE_FORMAT_PREF_KEY, textureFormat);
        EditorPrefs.SetBool(EXTRACT_ANIMS_PREF_KEY, extractAnimations);
        EditorPrefs.SetBool(MESH_OPTIMIZE_PREF_KEY, meshOptimize);
        EditorPrefs.SetInt(CONVERSION_MODE_PREF_KEY, conversionMode);
    }

    private void OnDestroy()
    {
        // Clear file-specific fields only on actual window close (not domain reload).
        // OnDestroy is NOT called during domain reloads — only on real close.
        EditorPrefs.SetString(INPUT_PATH_PREF_KEY, "");
        EditorPrefs.SetString(EXPORT_NAME_PREF_KEY, "");

        // Clean up preview texture
        if (previewTexture != null)
        {
            DestroyImmediate(previewTexture);
            previewTexture = null;
        }
    }

    private void EnsureOutputFolderExists()
    {
        if (!Directory.Exists(outputFolder))
        {
            Directory.CreateDirectory(outputFolder);
            AssetDatabase.Refresh();
        }
    }

    private void SaveOutputFolderPreference()
    {
        EditorPrefs.SetString(OUTPUT_FOLDER_PREF_KEY, outputFolder);
    }

    // ================================================================
    //  ON GUI — Main editor window layout
    // ================================================================

    private void OnGUI()
    {
        HandleDragAndDrop();
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        // ============================================================
        // HEADER BAR — Colored title banner
        // ============================================================
        bool isReverseMode = conversionMode == 1;
        Rect headerRect = GUILayoutUtility.GetRect(0, 52, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(headerRect, HeaderBg);
        // Subtle bottom highlight line
        EditorGUI.DrawRect(new Rect(headerRect.x, headerRect.yMax - 2, headerRect.width, 2), AccentImport);

        var titleRect = new Rect(headerRect.x, headerRect.y + 6, headerRect.width, 26);
        EditorGUI.LabelField(titleRect, isReverseMode ? "FBX \u2192 GLB Converter" : "GLB \u2192 FBX Converter", TitleStyle);
        var subRect = new Rect(headerRect.x, headerRect.y + 30, headerRect.width, 16);
        EditorGUI.LabelField(subRect, isReverseMode ? SubtitleTextReverse : SubtitleText, SubtitleStyle);

        GUILayout.Space(4);

        // Left/right padding for all content below the header
        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(10);
        EditorGUILayout.BeginVertical();

        // Mode toggle — switch between GLB→FBX and FBX→GLB
        EditorGUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        EditorGUILayout.LabelField("Mode:", GUILayout.Width(38));
        int newMode = EditorGUILayout.Popup(conversionMode, ConversionModeNames, GUILayout.Width(110));
        if (newMode != conversionMode)
        {
            conversionMode = newMode;
            EditorPrefs.SetInt(CONVERSION_MODE_PREF_KEY, conversionMode);
            // Reset input when switching modes
            inputPath = "";
            exportName = "";
            batchList.Clear();
            // Reset output folder to appropriate default for the new mode
            outputFolder = conversionMode == 1 ? DEFAULT_GLB_FOLDER : DEFAULT_FBX_FOLDER;
            SaveOutputFolderPreference();
            EnsureOutputFolderExists();
            // Clean up stale preview texture from previous mode
            if (previewTexture != null)
            {
                DestroyImmediate(previewTexture);
                previewTexture = null;
                previewSourcePath = "";
            }
            statusMessage = conversionMode == 0 ? "Switched to GLB \u2192 FBX mode." : "Switched to FBX \u2192 GLB mode.";
        }
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        GUILayout.Space(4);

        // ============================================================
        // DEPENDENCIES (collapsible, compact)
        // ============================================================
        bool hasGltfast = GLBtoFBXSetup.IsPackageInstalledCached(GLTFAST_PACKAGE);
        bool hasFbx = GLBtoFBXSetup.IsPackageInstalledCached(FBX_PACKAGE);
        bool isInstalling = !string.IsNullOrEmpty(GLBtoFBXSetup.InstallingPackage);

        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(8);
        bool newCollapsed = EditorGUILayout.Foldout(!depsCollapsed, "Dependencies", true, EditorStyles.foldoutHeader);
        if (!newCollapsed != depsCollapsed)
        {
            depsCollapsed = !newCollapsed;
            EditorPrefs.SetBool(DEPS_COLLAPSED_PREF_KEY, depsCollapsed);
        }
        if (depsCollapsed)
        {
            bool allInstalled = hasGltfast && hasFbx;
            GUILayout.Label(
                allInstalled ? "All Installed \u2714" : "Missing Packages",
                allInstalled ? DepSummaryInstalledStyle : DepSummaryMissingStyle);
        }
        EditorGUILayout.EndHorizontal();

        if (!depsCollapsed)
        {
            GUILayout.Space(2);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(8);
            EditorGUILayout.BeginVertical("box");
            DrawDependencyRow("GLTFast (glTF/GLB Loader)", GLTFAST_PACKAGE, GLTFAST_GIT_URL, hasGltfast, isInstalling);
            GUILayout.Space(4);
            DrawDependencyRow("FBX Exporter", FBX_PACKAGE, FBX_GIT_URL, hasFbx, isInstalling);
            if (isInstalling)
            {
                GUILayout.Space(4);
                EditorGUILayout.HelpBox($"Installing {GLBtoFBXSetup.InstallingPackage}...", MessageType.None);
            }
            EditorGUILayout.EndVertical();
            GUILayout.Space(8);
            EditorGUILayout.EndHorizontal();
        }

        GUILayout.Space(6);

        // ============================================================
        // IMPORT SECTION — card with blue accent
        // ============================================================
        BeginSectionCard(AccentImport);

        EditorGUILayout.LabelField(isReverseMode ? "Import FBX File" : "Import GLB/glTF File", SectionHeaderStyle);
        GUILayout.Space(4);

        // Drop zone visual — taller, more visible
        Rect dropRect = GUILayoutUtility.GetRect(0, 56, GUILayout.ExpandWidth(true));
        bool isDragging = Event.current.type == EventType.DragUpdated || Event.current.type == EventType.DragPerform;
        bool hasDragValid = isDragging && (isReverseMode ? HasValidFBXInDrag() : HasValidGLBInDrag());
        EditorGUI.DrawRect(dropRect, hasDragValid ? DropBgActive : DropBgNormal);
        // 2px border (avoids Retina flicker from 1px)
        Color borderColor = hasDragValid ? DropBorderActive : DropBorderNormal;
        DrawRectBorder(dropRect, borderColor, 2);
        if (isReverseMode)
            EditorGUI.LabelField(dropRect, hasDragValid ? DropLabelActiveReverse : DropLabelNormalReverse, DropZoneLabelStyle);
        else
            EditorGUI.LabelField(dropRect, hasDragValid ? DropLabelActive : DropLabelNormal, DropZoneLabelStyle);

        GUILayout.Space(4);

        EditorGUILayout.BeginHorizontal();
        inputPath = EditorGUILayout.TextField(inputPath, InputFieldStyle, GUILayout.Height(24));
        if (GUILayout.Button("Browse", GUILayout.Width(70), GUILayout.Height(24)))
        {
            string filter = isReverseMode ? "fbx" : "glb,gltf";
            string title = isReverseMode ? "Select FBX File" : "Select GLB/glTF File";
            string path = EditorUtility.OpenFilePanel(title, "", filter);
            if (!string.IsNullOrEmpty(path))
            {
                inputPath = path;
                if (useImportName) exportName = Path.GetFileNameWithoutExtension(path);
            }
        }
        if (GUILayout.Button("Add Folder", GUILayout.Width(80), GUILayout.Height(24)))
        {
            string dialogTitle = isReverseMode ? "Select Folder with FBX Files" : "Select Folder with GLB/glTF Files";
            string folder = EditorUtility.OpenFolderPanel(dialogTitle, "", "");
            if (!string.IsNullOrEmpty(folder)) AddFolderToQueue(folder);
        }
        EditorGUILayout.EndHorizontal();

        // Preview thumbnail inline
        if (InputFileExists())
        {
            if (isReverseMode)
            {
                // FBX preview: use Unity's built-in AssetPreview if the file is inside Assets
                if (inputPath.StartsWith(Application.dataPath))
                {
                    string fbxPreviewPath = ("Assets" + inputPath.Substring(Application.dataPath.Length)).Replace('\\', '/');
                    var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPreviewPath);
                    if (fbxAsset != null)
                    {
                        var preview = AssetPreview.GetAssetPreview(fbxAsset);
                        if (preview != null)
                        {
                            GUILayout.Space(8);
                            float maxPreviewSize = 120;
                            Rect previewOuter = GUILayoutUtility.GetRect(maxPreviewSize + 8, maxPreviewSize + 8, GUILayout.ExpandWidth(false));
                            EditorGUI.DrawRect(previewOuter, PreviewCardBg);
                            DrawRectBorder(previewOuter, PreviewCardBorder, 1);
                            Rect previewInner = new Rect(previewOuter.x + 4, previewOuter.y + 4, maxPreviewSize, maxPreviewSize);
                            EditorGUI.DrawPreviewTexture(previewInner, preview);
                        }
                        else if (AssetPreview.IsLoadingAssetPreview(fbxAsset.GetInstanceID()))
                        {
                            // Preview is loading asynchronously — schedule a repaint to pick it up
                            EditorApplication.delayCall += Repaint;
                        }
                    }
                }
            }
            else
            {
                // GLB preview: use custom PreviewRenderUtility-based thumbnail
                if (previewSourcePath != inputPath)
                {
                    previewSourcePath = inputPath;
                    EditorApplication.delayCall += GeneratePreviewThumbnail;
                }
                if (previewTexture != null)
                {
                    GUILayout.Space(8);
                    float maxPreviewSize = 120;
                    float aspect = (float)previewTexture.width / previewTexture.height;
                    float drawW = aspect >= 1f ? maxPreviewSize : maxPreviewSize * aspect;
                    float drawH = aspect >= 1f ? maxPreviewSize / aspect : maxPreviewSize;
                    Rect previewOuter = GUILayoutUtility.GetRect(drawW + 8, drawH + 8, GUILayout.ExpandWidth(false));
                    EditorGUI.DrawRect(previewOuter, PreviewCardBg);
                    DrawRectBorder(previewOuter, PreviewCardBorder, 1);
                    Rect previewInner = new Rect(previewOuter.x + 4, previewOuter.y + 4, drawW, drawH);
                    EditorGUI.DrawPreviewTexture(previewInner, previewTexture);
                }
            }
        }
        else
        {
            if (previewTexture != null)
            {
                DestroyImmediate(previewTexture);
                previewTexture = null;
                previewSourcePath = "";
            }
        }

        EndSectionCard();
        GUILayout.Space(4);

        // ============================================================
        // EXPORT NAME SECTION — card with green accent
        // ============================================================
        BeginSectionCard(AccentExportName);

        EditorGUILayout.BeginHorizontal();
        bool newUseImportName = EditorGUILayout.ToggleLeft(GC_UseImportName, useImportName);
        if (newUseImportName != useImportName)
        {
            useImportName = newUseImportName;
            EditorPrefs.SetBool(USE_IMPORT_NAME_PREF_KEY, useImportName);
            if (useImportName && !string.IsNullOrEmpty(inputPath))
                exportName = Path.GetFileNameWithoutExtension(inputPath);
        }
        EditorGUILayout.EndHorizontal();

        bool nameDisabled = useImportName;
        GUILayout.Space(4);
        EditorGUI.BeginDisabledGroup(nameDisabled);

        EditorGUILayout.LabelField("Export Name", SectionHeaderStyle);
        GUILayout.Space(4);

        EditorGUILayout.BeginHorizontal();
        exportName = EditorGUILayout.TextField(exportName, ExportFieldStyle, GUILayout.Height(28));
        if (GUILayout.Button("Clear", GUILayout.Width(55), GUILayout.Height(28)))
        {
            exportName = "";
            useImportName = false;
            EditorPrefs.SetBool(USE_IMPORT_NAME_PREF_KEY, false);
            GUI.FocusControl(null);
        }
        EditorGUILayout.EndHorizontal();

        // Naming preview
        if (!string.IsNullOrEmpty(exportName))
        {
            string safeName = SanitizeFilename(exportName.Trim());
            string prefix = subfolderPerFile ? $"{safeName}/" : "";
            GUILayout.Space(3);
            string preview;
            if (isReverseMode)
            {
                preview = $"GLB:  {prefix}{safeName}.glb";
            }
            else
            {
                string pExt = (textureFormat >= 0 && textureFormat < TexExtensions.Length) ? TexExtensions[textureFormat] : ".png";
                preview = $"FBX:       {prefix}{safeName}.fbx\n" +
                    $"Materials: {prefix}Materials/{safeName}_Mat0.mat, ...\n" +
                    $"Textures:  {prefix}{safeName}_BaseMap{pExt}, ...";
                if (autoPrefab) preview += $"\nPrefab:    {prefix}{safeName}.prefab";
            }
            EditorGUILayout.HelpBox(preview, MessageType.None);
        }
        else
        {
            GUILayout.Space(3);
            EditorGUILayout.HelpBox("Uncheck the toggle above to enter a custom name.", MessageType.Warning);
        }
        EditorGUI.EndDisabledGroup();

        EndSectionCard();
        GUILayout.Space(4);

        // ============================================================
        // EXPORT LOCATION SECTION — card with orange accent
        // ============================================================
        BeginSectionCard(AccentExportLoc);

        EditorGUILayout.LabelField("Export Location", SectionHeaderStyle);
        GUILayout.Space(4);

        EditorGUILayout.BeginHorizontal();
        outputFolder = EditorGUILayout.TextField(outputFolder, InputFieldStyle, GUILayout.Height(24));
        if (GUILayout.Button("Browse", GUILayout.Width(70), GUILayout.Height(24)))
        {
            string path = EditorUtility.SaveFolderPanel("Select Output Folder", outputFolder, "");
            if (!string.IsNullOrEmpty(path))
            {
                outputFolder = path;
                SaveOutputFolderPreference();
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Save as Default", GUILayout.Width(120)))
        {
            SaveOutputFolderPreference();
            statusMessage = "Default output folder saved.";
        }
        if (GUILayout.Button("Reset to Default", GUILayout.Width(120)))
        {
            outputFolder = isReverseMode ? DEFAULT_GLB_FOLDER : DEFAULT_FBX_FOLDER;
            SaveOutputFolderPreference();
            EnsureOutputFolderExists();
            statusMessage = isReverseMode ? "Output folder reset to Assets/GLB." : "Output folder reset to Assets/FBX.";
        }
        EditorGUILayout.EndHorizontal();

        EndSectionCard();
        GUILayout.Space(4);

        // ============================================================
        // OPTIONS SECTION — card with grey accent, collapsible
        // ============================================================
        BeginSectionCard(AccentOptions);

        EditorGUILayout.BeginHorizontal();
        bool newOptsExpanded = EditorGUILayout.Foldout(!optionsCollapsed, "\u2699  Options", true, EditorStyles.foldoutHeader);
        if (!newOptsExpanded != optionsCollapsed)
        {
            optionsCollapsed = !newOptsExpanded;
            EditorPrefs.SetBool(OPTIONS_COLLAPSED_PREF_KEY, optionsCollapsed);
        }
        EditorGUILayout.EndHorizontal();

        if (!optionsCollapsed)
        {
            GUILayout.Space(4);

            // --- Output toggles ---
            DrawOptionGroupLabel("Output");
            EditorGUILayout.BeginHorizontal();
            bool newSubfolder = EditorGUILayout.ToggleLeft(GC_SubfolderPerFile, subfolderPerFile, GUILayout.Width(200));
            if (newSubfolder != subfolderPerFile) { subfolderPerFile = newSubfolder; EditorPrefs.SetBool(SUBFOLDER_PREF_KEY, subfolderPerFile); }
            if (!isReverseMode)
            {
                bool newAutoPrefab = EditorGUILayout.ToggleLeft(GC_AutoPrefab, autoPrefab, GUILayout.Width(200));
                if (newAutoPrefab != autoPrefab) { autoPrefab = newAutoPrefab; EditorPrefs.SetBool(AUTO_PREFAB_PREF_KEY, autoPrefab); }
            }
            EditorGUILayout.EndHorizontal();

            // Scale applies to both directions
            GUILayout.Space(2);
            DrawOptionGroupLabel("Model");
            EditorGUILayout.BeginHorizontal();

            if (!isReverseMode)
            {
                bool newAutoLOD = EditorGUILayout.ToggleLeft(GC_GenerateLODs, autoLOD, GUILayout.Width(130));
                if (newAutoLOD != autoLOD) { autoLOD = newAutoLOD; EditorPrefs.SetBool(AUTO_LOD_PREF_KEY, autoLOD); }
                if (autoLOD)
                {
                    EditorGUILayout.LabelField(GC_LODLevels, GUILayout.Width(45));
                    int newLodLevels = EditorGUILayout.IntSlider(lodLevels, 2, 4, GUILayout.Width(130));
                    if (newLodLevels != lodLevels) { lodLevels = newLodLevels; EditorPrefs.SetInt(LOD_LEVELS_PREF_KEY, lodLevels); }
                }
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (!isReverseMode)
            {
                bool newMeshOpt = EditorGUILayout.ToggleLeft(GC_OptimizeMeshes, meshOptimize, GUILayout.Width(130));
                if (newMeshOpt != meshOptimize) { meshOptimize = newMeshOpt; EditorPrefs.SetBool(MESH_OPTIMIZE_PREF_KEY, meshOptimize); }
                GUILayout.Space(10);
            }

            EditorGUILayout.LabelField(GC_Scale, GUILayout.Width(40));
            float newScale = EditorGUILayout.FloatField(scaleOverride, GUILayout.Width(50));
            if (newScale != scaleOverride && newScale > 0f) { scaleOverride = newScale; EditorPrefs.SetFloat(SCALE_OVERRIDE_PREF_KEY, scaleOverride); }
            if (scaleOverride != 1.0f)
            {
                EditorGUILayout.LabelField($"({scaleOverride:G}x)", EditorStyles.miniLabel, GUILayout.Width(40));
                if (GUILayout.Button("Reset", GUILayout.Width(45), GUILayout.Height(16))) { scaleOverride = 1.0f; EditorPrefs.SetFloat(SCALE_OVERRIDE_PREF_KEY, 1.0f); }
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            // Texture and Advanced settings only apply to GLB→FBX
            if (!isReverseMode)
            {
                GUILayout.Space(2);

                // --- Texture settings ---
                DrawOptionGroupLabel("Textures");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(GC_TexFormat, GUILayout.Width(55));
                int newFormat = EditorGUILayout.Popup(textureFormat, PopupFormatNames, GUILayout.Width(90));
                if (newFormat != textureFormat) { textureFormat = newFormat; EditorPrefs.SetInt(TEXTURE_FORMAT_PREF_KEY, textureFormat); }

                GUILayout.Space(15);
                EditorGUILayout.LabelField(GC_TexMaxSize, GUILayout.Width(60));
                int newResize = EditorGUILayout.Popup(textureResize, PopupResizeNames, GUILayout.Width(80));
                if (newResize != textureResize) { textureResize = newResize; EditorPrefs.SetInt(TEXTURE_RESIZE_PREF_KEY, textureResize); }
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();

                GUILayout.Space(2);

                // --- Advanced settings ---
                DrawOptionGroupLabel("Advanced");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(GC_MaterialPreset, GUILayout.Width(100));
                int newPreset = EditorGUILayout.Popup(materialPreset, PopupPresetNames, GUILayout.Width(110));
                if (newPreset != materialPreset) { materialPreset = newPreset; EditorPrefs.SetInt(MATERIAL_PRESET_PREF_KEY, materialPreset); }

                GUILayout.Space(15);
                bool newExtractAnims = EditorGUILayout.ToggleLeft(GC_ExtractAnims, extractAnimations, GUILayout.Width(140));
                if (newExtractAnims != extractAnimations) { extractAnimations = newExtractAnims; EditorPrefs.SetBool(EXTRACT_ANIMS_PREF_KEY, extractAnimations); }
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }

            // Reset all options to defaults
            GUILayout.Space(6);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Reset Options to Default", GUILayout.Width(170), GUILayout.Height(20)))
            {
                ResetOptionsToDefault();
            }
            EditorGUILayout.EndHorizontal();
        }

        EndSectionCard();
        GUILayout.Space(4);

        // ============================================================
        // RECENT CONVERSIONS (history) — collapsible
        // ============================================================
        if (conversionHistory.Count > 0)
        {
            BeginSectionCard(AccentHistory);

            EditorGUILayout.BeginHorizontal();
            bool newHistCollapsed = EditorGUILayout.Foldout(!historyCollapsed, $"Recent Conversions ({conversionHistory.Count})", true, EditorStyles.foldoutHeader);
            if (!newHistCollapsed != historyCollapsed)
                historyCollapsed = !newHistCollapsed;
            if (GUILayout.Button("Clear", GUILayout.Width(50), GUILayout.Height(18)))
            {
                conversionHistory.Clear();
                SaveHistory();
            }
            EditorGUILayout.EndHorizontal();

            if (!historyCollapsed)
            {
                GUILayout.Space(2);
                for (int h = conversionHistory.Count - 1; h >= 0; h--)
                {
                    string histPath = conversionHistory[h];
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField(Path.GetFileName(histPath), EditorStyles.miniLabel);
                    if (GUILayout.Button("Locate", GUILayout.Width(55), GUILayout.Height(16)))
                    {
                        var histAsset = AssetDatabase.LoadAssetAtPath<Object>(histPath);
                        if (histAsset != null) { Selection.activeObject = histAsset; EditorGUIUtility.PingObject(histAsset); }
                        else statusMessage = $"Asset not found: {histPath}";
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }

            EndSectionCard();
            GUILayout.Space(4);
        }

        // ============================================================
        // BATCH LIST
        // ============================================================
        if (batchList.Count > 0 && !isConverting)
        {
            BeginSectionCard(AccentBatch);

            EditorGUILayout.LabelField($"Batch Queue ({batchList.Count + 1} files)", SectionHeaderStyle);
            GUILayout.Space(4);

            // Current file (item #1)
            EditorGUILayout.BeginHorizontal("box");
            EditorGUILayout.LabelField("1.", GUILayout.Width(20));
            EditorGUILayout.LabelField(Path.GetFileName(inputPath), EditorStyles.miniLabel, GUILayout.Width(160));
            exportName = EditorGUILayout.TextField(exportName, GUILayout.Height(20));
            GUILayout.Space(24);
            EditorGUILayout.EndHorizontal();

            float listHeight = Mathf.Min(batchList.Count * 26f, 300f);
            batchScrollPos = EditorGUILayout.BeginScrollView(batchScrollPos, GUILayout.Height(listHeight + 4));
            int removeIndex = -1;
            for (int i = 0; i < batchList.Count; i++)
            {
                EditorGUILayout.BeginHorizontal("box");
                EditorGUILayout.LabelField($"{i + 2}.", GUILayout.Width(20));
                EditorGUILayout.LabelField(Path.GetFileName(batchList[i].sourcePath), EditorStyles.miniLabel, GUILayout.Width(160));
                batchList[i].exportName = EditorGUILayout.TextField(batchList[i].exportName, GUILayout.Height(20));
                if (GUILayout.Button("\u2715", GUILayout.Width(22), GUILayout.Height(20))) removeIndex = i;
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();

            if (removeIndex >= 0)
            {
                batchList.RemoveAt(removeIndex);
                if (batchList.Count == 0) statusMessage = "Batch cleared \u2014 single file mode.";
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Add Files", GUILayout.Height(22)))
            {
                string addFilter = isReverseMode ? "fbx" : "glb,gltf";
                string addTitle = isReverseMode ? "Add FBX Files" : "Add GLB/glTF Files";
                string path = EditorUtility.OpenFilePanel(addTitle, "", addFilter);
                if (!string.IsNullOrEmpty(path)) { batchList.Add(new BatchEntry(path)); statusMessage = $"Added: {Path.GetFileName(path)}"; }
            }
            if (GUILayout.Button("Clear Batch", GUILayout.Height(22)))
            {
                batchList.Clear(); batchTotal = 0; batchCompleted = 0;
                statusMessage = "Batch queue cleared \u2014 single file mode.";
            }
            EditorGUILayout.EndHorizontal();

            EndSectionCard();
            GUILayout.Space(4);
        }

        // ============================================================
        // CONVERT BUTTONS — colored, prominent
        // ============================================================
        GUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(8);
        EditorGUILayout.BeginVertical();

        EditorGUI.BeginDisabledGroup(isConverting);
        bool isBatch = batchList.Count > 0;
        string targetFormat = isReverseMode ? "GLB" : "FBX";
        string convertLabel = isConverting
            ? (isBatch ? $"Converting ({batchCompleted + 1}/{batchTotal})..." : "Converting...")
            : (isBatch ? $"\u25B6  Convert All ({batchList.Count + 1} files)" : $"\u25B6  Convert to {targetFormat}");
        string convertLocateLabel = isConverting
            ? "Converting..."
            : (isBatch ? "Convert All & Locate Last" : "Convert & Locate in Unity");

        // Primary convert button (green tinted)
        var origBg = GUI.backgroundColor;
        GUI.backgroundColor = ConvertBtnGreenBg;
        if (GUILayout.Button(convertLabel, GetConvertBtnGreenStyle()))
        {
            if (ValidateInputs()) { log.Clear(); locateAfterConvert = false; lastConversionDuration = ""; StartConversion(); }
        }
        GUI.backgroundColor = origBg;

        GUILayout.Space(3);

        // Secondary convert+locate button (blue tinted)
        GUI.backgroundColor = ConvertBtnBlueBg;
        if (GUILayout.Button(convertLocateLabel, GetConvertBtnBlueStyle()))
        {
            if (ValidateInputs()) { log.Clear(); locateAfterConvert = true; lastConversionDuration = ""; StartConversion(); }
        }
        GUI.backgroundColor = origBg;

        EditorGUI.EndDisabledGroup();

        GUILayout.Space(4);

        // Close button — small, right-aligned
        EditorGUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Close Window", GetCloseBtnStyle(), GUILayout.Width(90)))
        {
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            GUILayout.Space(8);
            EditorGUILayout.EndHorizontal();
            // End left/right padding wrapper
            EditorGUILayout.EndVertical();
            GUILayout.Space(10);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndScrollView();
            Close();
            return;
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
        GUILayout.Space(8);
        EditorGUILayout.EndHorizontal();

        // ============================================================
        // STATUS MESSAGE
        // ============================================================
        if (!string.IsNullOrEmpty(statusMessage))
        {
            GUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(8);
            EditorGUILayout.HelpBox(statusMessage,
                statusMessage.Contains("Error") ? MessageType.Error :
                statusMessage.Contains("Success") ? MessageType.Info :
                MessageType.Warning);
            GUILayout.Space(8);
            EditorGUILayout.EndHorizontal();
        }

        // ============================================================
        // POST-CONVERSION ACTIONS
        // ============================================================
        if (!isConverting && !string.IsNullOrEmpty(lastConversionDuration))
        {
            GUILayout.Space(2);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(8);
            if (GUILayout.Button("Open Output Folder", GUILayout.Height(24)))
            {
                if (Directory.Exists(outputFolder)) EditorUtility.RevealInFinder(outputFolder);
                else statusMessage = "Error: Output folder not found.";
            }
            if (!string.IsNullOrEmpty(lastExportedFbxAssetPath))
            {
                if (GUILayout.Button("Locate in Project", GUILayout.Height(24))) LocateExportedFBX();
            }
            GUILayout.Space(8);
            EditorGUILayout.EndHorizontal();
        }

        // ============================================================
        // CONVERSION STATS — success-tinted card
        // ============================================================
        if (!isConverting && !string.IsNullOrEmpty(lastStatsText))
        {
            GUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(8);
            EditorGUILayout.BeginVertical();
            Rect statsRect = EditorGUILayout.BeginVertical("box");
            EditorGUI.DrawRect(statsRect, StatsBg);
            EditorGUILayout.LabelField("\u2714  Conversion Stats", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(lastStatsText, StatsLabelStyle);
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndVertical();
            GUILayout.Space(8);
            EditorGUILayout.EndHorizontal();
        }

        // ============================================================
        // LOG — dark background, monospace entries
        // ============================================================
        if (log.Count > 0)
        {
            GUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(8);
            EditorGUILayout.BeginVertical();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Log", EditorStyles.boldLabel, GUILayout.Width(30));
            bool newVerbose = EditorGUILayout.ToggleLeft(GC_Verbose, verboseLog, GUILayout.Width(65));
            if (newVerbose != verboseLog) { verboseLog = newVerbose; EditorPrefs.SetBool(VERBOSE_LOG_PREF_KEY, verboseLog); }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Copy", GUILayout.Width(50), GUILayout.Height(18)))
            {
                EditorGUIUtility.systemCopyBuffer = string.Join("\n", log);
                statusMessage = "Log copied to clipboard.";
            }
            if (GUILayout.Button("Clear", GUILayout.Width(50), GUILayout.Height(18))) log.Clear();
            EditorGUILayout.EndHorizontal();

            // Dark log area
            Rect logOuterRect = EditorGUILayout.BeginVertical();
            EditorGUI.DrawRect(logOuterRect, LogBg);
            logScrollPos = EditorGUILayout.BeginScrollView(logScrollPos, GUILayout.Height(110));
            foreach (string entry in log)
                EditorGUILayout.LabelField(entry, LogEntryStyle);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndVertical();
            GUILayout.Space(8);
            EditorGUILayout.EndHorizontal();
        }

        // ============================================================
        // FOOTER
        // ============================================================
        GUILayout.Space(8);
        EditorGUILayout.LabelField(FooterText, SubtitleStyle);
        GUILayout.Space(6);

        // End left/right padding wrapper
        EditorGUILayout.EndVertical();
        GUILayout.Space(10);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndScrollView();
    }

    // ================================================================
    //  UI HELPER METHODS
    // ================================================================

    /// <summary>
    /// Begins a section card: a box with a colored left accent bar.
    /// Must be paired with EndSectionCard().
    /// </summary>
    private void BeginSectionCard(Color accentColor)
    {
        _currentAccentColor = accentColor;
        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(6);
        // Content box — the accent bar is drawn as an overlay in EndSectionCard
        _currentCardRect = EditorGUILayout.BeginVertical("box");
        GUILayout.Space(5);
        // Inner horizontal padding so content isn't flush against the accent bar
        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(8);
        EditorGUILayout.BeginVertical();
    }

    /// <summary>
    /// Ends a section card and draws the accent bar overlay.
    /// </summary>
    private void EndSectionCard()
    {
        // Close inner horizontal padding
        EditorGUILayout.EndVertical();
        GUILayout.Space(6);
        EditorGUILayout.EndHorizontal();
        GUILayout.Space(5);
        EditorGUILayout.EndVertical();
        GUILayout.Space(6);
        EditorGUILayout.EndHorizontal();
        // Draw accent bar overlaying the left edge of the card
        if (Event.current.type == EventType.Repaint && _currentCardRect.height > 0)
        {
            Rect accentRect = new Rect(_currentCardRect.x, _currentCardRect.y, 3, _currentCardRect.height);
            EditorGUI.DrawRect(accentRect, _currentAccentColor);
        }
    }

    // State for the section card accent bar drawing
    private Color _currentAccentColor;
    private Rect _currentCardRect;

    /// <summary>
    /// Returns whether inputPath exists, caching the result to avoid
    /// hitting the filesystem on every OnGUI frame.
    /// Cache is invalidated whenever inputPath changes.
    /// </summary>
    private bool InputFileExists()
    {
        if (_cachedInputPathForExists != inputPath)
        {
            _cachedInputPathForExists = inputPath;
            _cachedInputPathExists = !string.IsNullOrEmpty(inputPath) && File.Exists(inputPath);
        }
        return _cachedInputPathExists;
    }

    /// <summary>
    /// Draws a small label for option groups within the Options section.
    /// </summary>
    private void DrawOptionGroupLabel(string label)
    {
        var rect = EditorGUILayout.GetControlRect(false, 14);
        EditorGUI.LabelField(rect, label, EditorStyles.miniLabel);
        var lineRect = new Rect(rect.x, rect.yMax - 1, rect.width, 1);
        EditorGUI.DrawRect(lineRect, OptionSeparator);
        GUILayout.Space(2);
    }

    /// <summary>
    /// Resets all conversion options to their default values and saves to EditorPrefs.
    /// </summary>
    private void ResetOptionsToDefault()
    {
        subfolderPerFile = false;  EditorPrefs.SetBool(SUBFOLDER_PREF_KEY, false);
        autoPrefab = false;        EditorPrefs.SetBool(AUTO_PREFAB_PREF_KEY, false);
        scaleOverride = 1.0f;      EditorPrefs.SetFloat(SCALE_OVERRIDE_PREF_KEY, 1.0f);
        autoLOD = false;           EditorPrefs.SetBool(AUTO_LOD_PREF_KEY, false);
        lodLevels = 3;             EditorPrefs.SetInt(LOD_LEVELS_PREF_KEY, 3);
        meshOptimize = false;      EditorPrefs.SetBool(MESH_OPTIMIZE_PREF_KEY, false);
        textureFormat = 0;         EditorPrefs.SetInt(TEXTURE_FORMAT_PREF_KEY, 0);      // PNG
        textureResize = 0;         EditorPrefs.SetInt(TEXTURE_RESIZE_PREF_KEY, 0);      // Original
        materialPreset = 0;        EditorPrefs.SetInt(MATERIAL_PRESET_PREF_KEY, 0);     // Auto-detect
        extractAnimations = true;  EditorPrefs.SetBool(EXTRACT_ANIMS_PREF_KEY, true);
        verboseLog = false;        EditorPrefs.SetBool(VERBOSE_LOG_PREF_KEY, false);
        statusMessage = "Options reset to defaults.";
    }

    /// <summary>
    /// Draws a rectangular border of the given thickness.
    /// </summary>
    private static void DrawRectBorder(Rect rect, Color color, int thickness)
    {
        EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, thickness), color); // top
        EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color); // bottom
        EditorGUI.DrawRect(new Rect(rect.x, rect.y, thickness, rect.height), color); // left
        EditorGUI.DrawRect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color); // right
    }

    /// <summary>
    /// Handles drag-and-drop of .glb/.gltf files onto the editor window.
    /// Accepts single files (sets inputPath) or multiple files (queues batch).
    /// </summary>
    private void HandleDragAndDrop()
    {
        Event evt = Event.current;
        Rect dropArea = new Rect(0, 0, position.width, position.height);
        bool reverse = conversionMode == 1;
        bool hasValidDrag = reverse ? HasValidFBXInDrag() : HasValidGLBInDrag();

        switch (evt.type)
        {
            case EventType.DragUpdated:
                if (dropArea.Contains(evt.mousePosition) && hasValidDrag)
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    evt.Use();
                }
                break;

            case EventType.DragPerform:
                if (dropArea.Contains(evt.mousePosition) && hasValidDrag)
                {
                    DragAndDrop.AcceptDrag();
                    evt.Use();

                    var validPaths = new List<string>();
                    foreach (string path in DragAndDrop.paths)
                    {
                        if (reverse)
                        {
                            if (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                                validPaths.Add(path);
                        }
                        else
                        {
                            if (path.EndsWith(".glb", System.StringComparison.OrdinalIgnoreCase) ||
                                path.EndsWith(".gltf", System.StringComparison.OrdinalIgnoreCase))
                                validPaths.Add(path);
                        }
                    }

                    if (validPaths.Count == 1)
                    {
                        inputPath = validPaths[0];
                        if (useImportName) exportName = Path.GetFileNameWithoutExtension(validPaths[0]);
                        statusMessage = $"Dropped: {Path.GetFileName(validPaths[0])}";
                        Log($"File dropped: {Path.GetFileName(validPaths[0])}");
                    }
                    else if (validPaths.Count > 1)
                    {
                        batchList.Clear();
                        for (int i = 1; i < validPaths.Count; i++)
                            batchList.Add(new BatchEntry(validPaths[i]));
                        statusMessage = $"Batch: {validPaths.Count} files ready. Edit names below, then click Convert.";
                        string dropType = reverse ? "FBX" : "GLB/glTF";
                        Log($"Batch drop: {validPaths.Count} {dropType} files ({batchList.Count} queued + 1 current)");
                        inputPath = validPaths[0];
                        if (useImportName) exportName = Path.GetFileNameWithoutExtension(validPaths[0]);
                    }
                }
                break;
        }
    }

    /// <summary>
    /// Scans a folder (and subfolders) for .glb/.gltf files and adds them to the batch list.
    /// </summary>
    private void AddFolderToQueue(string folder)
    {
        bool reverse = conversionMode == 1;
        var files = new List<string>();
        foreach (string file in Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories))
        {
            if (reverse)
            {
                if (file.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                    files.Add(file);
            }
            else
            {
                if (file.EndsWith(".glb", System.StringComparison.OrdinalIgnoreCase) ||
                    file.EndsWith(".gltf", System.StringComparison.OrdinalIgnoreCase))
                    files.Add(file);
            }
        }

        if (files.Count == 0)
        {
            statusMessage = reverse
                ? "No .fbx files found in that folder."
                : "No .glb or .gltf files found in that folder.";
            return;
        }

        int startIndex = 0;
        if (string.IsNullOrEmpty(inputPath) || !File.Exists(inputPath))
        {
            inputPath = files[0];
            exportName = Path.GetFileNameWithoutExtension(files[0]);
            startIndex = 1;
        }

        for (int i = startIndex; i < files.Count; i++)
            batchList.Add(new BatchEntry(files[i]));

        int added = files.Count - startIndex;
        string folderName = Path.GetFileName(folder);
        string fileType = reverse ? "FBX" : "GLB/glTF";
        statusMessage = $"Found {files.Count} {fileType} file(s) in \"{folderName}\". {added} added to batch.";
        Log($"Folder scan: {folder} \u2014 {files.Count} file(s) found, {added} queued");
    }

    private static bool HasValidGLBInDrag()
    {
        if (DragAndDrop.paths == null || DragAndDrop.paths.Length == 0)
            return false;
        foreach (string path in DragAndDrop.paths)
        {
            if (path.EndsWith(".glb", System.StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith(".gltf", System.StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool HasValidFBXInDrag()
    {
        if (DragAndDrop.paths == null || DragAndDrop.paths.Length == 0)
            return false;
        foreach (string path in DragAndDrop.paths)
        {
            if (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Draws a dependency row with status icon, name, URL, and Install button.
    /// </summary>
    private void DrawDependencyRow(string displayName, string packageId, string gitUrl, bool installed, bool isInstalling)
    {
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label(installed ? "\u2714" : "\u2718",
            installed ? DepIconInstalledStyle : DepIconMissingStyle, GUILayout.Width(18));
        string statusText = installed ? $"{displayName} \u2014 Installed" : $"{displayName} \u2014 NOT INSTALLED";
        EditorGUILayout.LabelField(statusText);
        EditorGUI.BeginDisabledGroup(installed || isInstalling);
        string btnLabel = installed ? "Installed" : (isInstalling && GLBtoFBXSetup.InstallingPackage == packageId ? "Installing..." : "Install");
        if (GUILayout.Button(btnLabel, GUILayout.Width(80), GUILayout.Height(20)))
            GLBtoFBXSetup.InstallPackage(packageId);
        EditorGUI.EndDisabledGroup();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(22);
        EditorGUILayout.LabelField(gitUrl, UrlStyle, GUILayout.MinWidth(50));
        if (GUILayout.Button("Copy", GUILayout.Width(45), GUILayout.Height(16)))
        {
            EditorGUIUtility.systemCopyBuffer = gitUrl;
            statusMessage = $"Copied to clipboard: {gitUrl}";
        }
        EditorGUILayout.EndHorizontal();
    }

    // ================================================================
    //  VALIDATION
    // ================================================================

    private bool ValidateInputs()
    {
        bool reverse = conversionMode == 1;
        if (string.IsNullOrEmpty(inputPath) || !File.Exists(inputPath))
        {
            statusMessage = reverse
                ? "Error: Please select a valid .fbx file."
                : "Error: Please select a valid .glb or .gltf file.";
            return false;
        }
        if (reverse)
        {
            if (!inputPath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
            {
                statusMessage = "Error: File must be a .fbx file.";
                return false;
            }
        }
        else
        {
            if (!inputPath.EndsWith(".glb", System.StringComparison.OrdinalIgnoreCase) &&
                !inputPath.EndsWith(".gltf", System.StringComparison.OrdinalIgnoreCase))
            {
                statusMessage = "Error: File must be a .glb or .gltf file.";
                return false;
            }
        }
        if (string.IsNullOrEmpty(exportName) || string.IsNullOrEmpty(exportName.Trim()))
        {
            statusMessage = "Error: Please enter an export name.";
            return false;
        }
        if (string.IsNullOrEmpty(outputFolder))
        {
            statusMessage = "Error: Please select a valid output folder.";
            return false;
        }

        // Create output folder if it doesn't exist
        if (!Directory.Exists(outputFolder))
        {
            try
            {
                Directory.CreateDirectory(outputFolder);
                Log($"Created output folder: {outputFolder}");
            }
            catch (System.Exception ex)
            {
                statusMessage = $"Error: Could not create output folder: {ex.Message}";
                return false;
            }
        }

        return true;
    }

    // ================================================================
    //  CONVERSION PIPELINE
    // ================================================================

    /// <summary>
    /// Starts single or batch conversion. If batchList has entries,
    /// processes the current file first, then continues with the list.
    /// </summary>
    private void StartConversion()
    {
        if (batchList.Count > 0)
        {
            // Include current inputPath in the total count
            batchTotal = batchList.Count + 1;
            batchCompleted = 0;
        }
        else
        {
            batchTotal = 1;
            batchCompleted = 0;
        }

        conversionStartTime = EditorApplication.timeSinceStartup;
        if (conversionMode == 1)
            ConvertFBXtoGLB();
        else
            ConvertGLBtoFBX();
    }

    /// <summary>
    /// Called after each conversion completes to process the next file in batch.
    /// Pops the first entry from batchList and uses its custom export name.
    /// </summary>
    private void ProcessNextBatchItem()
    {
        batchCompleted++;

        // Loop to skip missing files without recursion (avoids stack overflow on large batches)
        while (true)
        {
            if (batchList.Count == 0)
            {
                // Batch complete
                double elapsed = EditorApplication.timeSinceStartup - conversionStartTime;
                lastConversionDuration = FormatDuration(elapsed);
                if (batchTotal > 1)
                {
                    statusMessage = $"Batch complete! {batchTotal} file(s) converted in {lastConversionDuration}.";
                    Log($"Batch conversion finished: {batchTotal} files in {lastConversionDuration}");
                }
                batchTotal = 0;
                batchCompleted = 0;
                return;
            }

            // Pop first entry from the list
            BatchEntry next = batchList[0];
            batchList.RemoveAt(0);

            if (!File.Exists(next.sourcePath))
            {
                Log($"Warning: Skipping missing file: {next.sourcePath}");
                batchCompleted++;
                continue; // skip to next item without recursion
            }

            inputPath = next.sourcePath;
            // Use the custom name the user entered (or the default if they didn't change it)
            exportName = string.IsNullOrWhiteSpace(next.exportName)
                ? Path.GetFileNameWithoutExtension(next.sourcePath)
                : next.exportName;
            Log($"--- Batch item {batchCompleted + 1}/{batchTotal}: {Path.GetFileName(next.sourcePath)} → {exportName} ---");
            if (conversionMode == 1)
                ConvertFBXtoGLB();
            else
                ConvertGLBtoFBX();
            return;
        }
    }

    private async void ConvertGLBtoFBX()
    {
        isConverting = true;
        statusMessage = "Loading GLB...";
        lastExportedFbxAssetPath = "";
        lastStatsText = "";
        Repaint();

        // Capture source file size for stats
        lastSourceFileSize = File.Exists(inputPath) ? new FileInfo(inputPath).Length : 0;

        GameObject rootObject = null;
        GltfImport gltfImport = null;
        List<Material> createdMaterials = null;

        try
        {
            // ---- Step 1: Load GLB with GLTFast ----
            Log("Loading GLB: " + Path.GetFileName(inputPath));
            EditorUtility.DisplayProgressBar("GLB \u2192 FBX", "Loading GLB file...", 0.1f);

            // Use UninterruptedDeferAgent to avoid DontDestroyOnLoad error in edit mode.
            var deferAgent = new UninterruptedDeferAgent();
            gltfImport = new GltfImport(deferAgent: deferAgent);
            string fileUri = new System.Uri(inputPath).AbsoluteUri;
            bool success = await gltfImport.Load(fileUri);

            if (!success)
            {
                statusMessage = "Error: Failed to load GLB file. Check console for details.";
                Log("Error: GLB load failed");
                if (batchList.Count > 0)
                    EditorApplication.delayCall += ProcessNextBatchItem;
                return;
            }

            Log($"GLB loaded \u2014 {gltfImport.MaterialCount} material(s), {gltfImport.TextureCount} texture(s)");

            // ---- Step 2: Instantiate into scene ----
            EditorUtility.DisplayProgressBar("GLB \u2192 FBX", "Instantiating scene...", 0.25f);
            string baseName = SanitizeFilename(exportName.Trim());
            rootObject = new GameObject(baseName);
            var instantiator = new GameObjectInstantiator(gltfImport, rootObject.transform);
            success = await gltfImport.InstantiateMainSceneAsync(instantiator);

            if (!success)
            {
                statusMessage = "Error: Failed to instantiate GLB scene.";
                Log("Error: GLB scene instantiation failed");
                if (batchList.Count > 0)
                    EditorApplication.delayCall += ProcessNextBatchItem;
                return;
            }

            int meshCount = 0;
            int matCount = 0;
            int totalVerts = 0;
            int totalTris = 0;
            // Single GetComponentsInChildren call — cached and reused for stats, texture counting, and material entries
            var allRenderers = rootObject.GetComponentsInChildren<Renderer>();
            foreach (var renderer in allRenderers)
            {
                Mesh mesh = null;
                if (renderer is SkinnedMeshRenderer smr)
                {
                    meshCount++;
                    mesh = smr.sharedMesh;
                }
                else if (renderer is MeshRenderer)
                {
                    meshCount++;
                    var mf = renderer.GetComponent<MeshFilter>();
                    if (mf != null) mesh = mf.sharedMesh;
                }
                matCount += renderer.sharedMaterials.Length;
                if (mesh != null)
                {
                    totalVerts += mesh.vertexCount;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                        totalTris += (int)mesh.GetIndexCount(s) / 3;
                }
            }
            Log($"Instantiated \u2014 {meshCount} renderer(s), {matCount} material slot(s), {totalVerts:N0} verts, {totalTris:N0} tris");

            // ---- Step 3: Extract and save textures ----
            EditorUtility.DisplayProgressBar("GLB \u2192 FBX", "Extracting textures...", 0.35f);
            statusMessage = "Extracting textures...";
            Repaint();

            // Count total textures upfront for per-texture progress reporting
            int totalTexturesEstimate = 0;
            foreach (var renderer in allRenderers)
            {
                foreach (var m in renderer.sharedMaterials)
                {
                    if (m == null) continue;
                    var s = m.shader;
                    for (int pi = 0; pi < s.GetPropertyCount(); pi++)
                    {
                        if (s.GetPropertyType(pi) == UnityEngine.Rendering.ShaderPropertyType.Texture
                            && m.GetTexture(s.GetPropertyName(pi)) is Texture2D)
                            totalTexturesEstimate++;
                    }
                }
            }

            // If subfolder-per-file is enabled, create a dedicated subfolder
            string effectiveOutputFolder = outputFolder;
            if (subfolderPerFile)
            {
                effectiveOutputFolder = Path.Combine(outputFolder, baseName);
                if (!Directory.Exists(effectiveOutputFolder))
                {
                    Directory.CreateDirectory(effectiveOutputFolder);
                    Log($"Created subfolder: {baseName}/");
                }
            }

            string fbxOutputPath = Path.Combine(effectiveOutputFolder, baseName + ".fbx");

            // Prevent silent overwrite of existing FBX files
            if (File.Exists(fbxOutputPath))
            {
                int fbxDupeIndex = 1;
                while (File.Exists(fbxOutputPath))
                {
                    fbxOutputPath = Path.Combine(effectiveOutputFolder, $"{baseName}_{fbxDupeIndex}.fbx");
                    fbxDupeIndex++;
                }
                Log($"FBX already exists — using: {Path.GetFileName(fbxOutputPath)}");
            }

            int texturesSaved = 0;
            // Convert textureResize dropdown index to pixel cap: 0=Original(0), 1=2048, 2=1024, 3=512, 4=256
            int texMaxSize = (textureResize >= 0 && textureResize < ResizeCaps.Length) ? ResizeCaps[textureResize] : 0;
            // Texture format: 0=PNG, 1=TGA, 2=EXR, 3=JPEG
            string texExt = (textureFormat >= 0 && textureFormat < TexExtensions.Length) ? TexExtensions[textureFormat] : ".png";
            // Maps each texture to its saved file path (deduplication — same texture used by multiple mats is saved once)
            var textureMap = new Dictionary<Texture, string>();
            // Per-material texture type associations: newMatName → (textureSuffix → savedFilePath)
            var perMaterialTextures = new Dictionary<string, Dictionary<string, string>>();
            // Per-material emission color: newMatName → emissive color (preserved across FBX export)
            var perMaterialEmission = new Dictionary<string, Color>();
            // Per-material scalar/color properties that must survive the FBX export round-trip
            var perMaterialBaseColor = new Dictionary<string, Color>();
            var perMaterialMetallic = new Dictionary<string, float>();
            var perMaterialSmoothness = new Dictionary<string, float>();
            var perMaterialBumpScale = new Dictionary<string, float>();
            var perMaterialAlphaCutoff = new Dictionary<string, float>();
            var perMaterialSurfaceType = new Dictionary<string, int>(); // 0=Opaque, 1=Transparent

            // Maps original GLB material names to our internal newName keys.
            // The FBX exporter preserves the original material names, so the externalized
            // .mat files will use those names — not our _Mat0/_Mat1 names.
            // This lets Step 6 look up textures/properties by either name.
            var originalNameToNewName = new Dictionary<string, string>();
            // Ordered list of original material names — used for index-based fallback
            // matching in Step 6 when name-based matching fails.
            var orderedOriginalNames = new List<string>();
            // Ordered list of our internal _Mat names in the same order
            var orderedNewNames = new List<string>();

            // Build ordered list of (srcMaterial, newName) pairs upfront so extraction
            // and remapping use the same unique names — avoids collisions when multiple
            // source materials share the same name (e.g. "Material", "Default").
            var materialEntries = new List<(Material srcMat, string newName, Renderer renderer, int slotIndex)>();
            int nameIndex = 0;
            foreach (var renderer in allRenderers)
            {
                var mats = renderer.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null) continue;
                    string newName = $"{baseName}_Mat{nameIndex}";
                    string origName = mats[m].name ?? "";
                    // Track original name → newName so Step 6 can find properties
                    // when the .mat file uses the original GLB material name.
                    // If multiple materials share the same name, only the first mapping
                    // is kept — duplicates use index-based fallback matching instead.
                    if (!string.IsNullOrEmpty(origName) && !originalNameToNewName.ContainsKey(origName))
                        originalNameToNewName[origName] = newName;
                    orderedOriginalNames.Add(origName);
                    orderedNewNames.Add(newName);
                    materialEntries.Add((mats[m], newName, renderer, m));
                    nameIndex++;
                }
            }

            int texturesProcessed = 0;

            foreach (var entry in materialEntries)
            {
                var mat = entry.srcMat;
                string newMatName = entry.newName;
                perMaterialTextures[newMatName] = new Dictionary<string, string>();

                // Capture material properties now so they survive the FBX export round-trip.
                // The FBX importer creates fresh materials that lose these values.

                // Base color
                Color srcBaseColor = Color.white;
                if (mat.HasProperty("_BaseColor"))
                    srcBaseColor = mat.GetColor("_BaseColor");
                else if (mat.HasProperty("_Color"))
                    srcBaseColor = mat.GetColor("_Color");
                else if (mat.HasProperty("baseColorFactor"))
                    srcBaseColor = mat.GetColor("baseColorFactor");
                perMaterialBaseColor[newMatName] = srcBaseColor;

                // Metallic
                if (mat.HasProperty("_Metallic"))
                    perMaterialMetallic[newMatName] = mat.GetFloat("_Metallic");

                // Smoothness / Glossiness
                if (mat.HasProperty("_Smoothness"))
                    perMaterialSmoothness[newMatName] = mat.GetFloat("_Smoothness");
                else if (mat.HasProperty("_Glossiness"))
                    perMaterialSmoothness[newMatName] = mat.GetFloat("_Glossiness");

                // Emission color
                Color emissiveColor = Color.black;
                if (mat.HasProperty("_EmissiveFactor"))
                    emissiveColor = mat.GetColor("_EmissiveFactor");
                else if (mat.HasProperty("_EmissionColor"))
                    emissiveColor = mat.GetColor("_EmissionColor");
                if (emissiveColor != Color.black)
                    perMaterialEmission[newMatName] = emissiveColor;

                // Normal map scale (bump strength)
                if (mat.HasProperty("_BumpScale"))
                    perMaterialBumpScale[newMatName] = mat.GetFloat("_BumpScale");
                else if (mat.HasProperty("_NormalScale"))
                    perMaterialBumpScale[newMatName] = mat.GetFloat("_NormalScale");
                else if (mat.HasProperty("normalScale"))
                    perMaterialBumpScale[newMatName] = mat.GetFloat("normalScale");

                // Surface type (opaque vs transparent) — URP uses _Surface float
                if (mat.HasProperty("_Surface"))
                    perMaterialSurfaceType[newMatName] = (int)mat.GetFloat("_Surface");
                else if (mat.renderQueue >= 2450) // Transparent queue
                    perMaterialSurfaceType[newMatName] = 1;

                // Alpha cutoff for cutout materials
                if (mat.HasProperty("_Cutoff"))
                    perMaterialAlphaCutoff[newMatName] = mat.GetFloat("_Cutoff");
                else if (mat.HasProperty("alphaCutoff"))
                    perMaterialAlphaCutoff[newMatName] = mat.GetFloat("alphaCutoff");

                var shader = mat.shader;
                int propCount = shader.GetPropertyCount();

                for (int i = 0; i < propCount; i++)
                {
                    if (shader.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Texture)
                        continue;

                    string propName = shader.GetPropertyName(i);
                    Texture tex = mat.GetTexture(propName);

                    if (tex == null || !(tex is Texture2D tex2D))
                        continue;

                    string typeSuffix = GetCleanTextureSuffix(propName);

                    // Save texture if not already saved
                    if (!textureMap.ContainsKey(tex))
                    {
                        string texFilename = $"{baseName}_{typeSuffix}";

                        // JPEG override: normal maps and metallic maps fall back to PNG
                        // because lossy compression destroys directional data and precision.
                        bool isNonLossySafe = IsNormalProperty(propName) || IsMetallicProperty(propName);
                        int effectiveFormat = textureFormat;
                        string effectiveExt = texExt;
                        if (textureFormat == 3 && isNonLossySafe)
                        {
                            effectiveFormat = 0; // PNG
                            effectiveExt = ".png";
                            LogVerbose($"  JPEG override: Using PNG for {typeSuffix} (lossy compression would damage this texture type)");
                        }

                        string fullPath = Path.Combine(effectiveOutputFolder, texFilename + effectiveExt);
                        int dupeIndex = 1;
                        while (File.Exists(fullPath))
                        {
                            fullPath = Path.Combine(effectiveOutputFolder, $"{texFilename}_{dupeIndex}{effectiveExt}");
                            dupeIndex++;
                        }

                        // Per-texture progress: 0.35 → 0.60 range reserved for texture extraction
                        texturesProcessed++;
                        float texProgress = totalTexturesEstimate > 0
                            ? 0.35f + 0.25f * ((float)texturesProcessed / totalTexturesEstimate)
                            : 0.45f;
                        EditorUtility.DisplayProgressBar("GLB \u2192 FBX",
                            $"Extracting textures ({texturesSaved + 1})... {Path.GetFileName(fullPath)}", texProgress);

                        if (SaveTexture2D(tex2D, fullPath, texMaxSize, effectiveFormat))
                        {
                            textureMap[tex] = fullPath;
                            texturesSaved++;
                            LogVerbose($"  Saved texture: {Path.GetFileName(fullPath)} ({tex2D.width}x{tex2D.height})");
                        }
                    }
                    else
                    {
                        texturesProcessed++;
                    }

                    // Record which texture type this material uses
                    if (textureMap.ContainsKey(tex))
                        perMaterialTextures[newMatName][typeSuffix] = textureMap[tex];
                }
            }

            Log($"Extracted {texturesSaved} texture(s)");

            // ---- Step 4: Remap materials for FBX export ----
            EditorUtility.DisplayProgressBar("GLB \u2192 FBX", "Remapping materials...", 0.6f);
            statusMessage = "Remapping materials...";
            Repaint();

            // Resolve shader based on Material Preset setting
            Shader targetShader = null;
            bool isURP = false;
            switch (materialPreset)
            {
                case 1: // URP Lit (forced)
                    targetShader = Shader.Find("Universal Render Pipeline/Lit");
                    isURP = targetShader != null;
                    break;
                case 2: // Standard (forced)
                    targetShader = Shader.Find("Standard");
                    break;
                case 3: // Unlit
                    targetShader = Shader.Find("Universal Render Pipeline/Unlit");
                    isURP = targetShader != null;
                    if (!isURP)
                        targetShader = Shader.Find("Unlit/Texture");
                    break;
                default: // 0 = Auto-detect
                    targetShader = Shader.Find("Universal Render Pipeline/Lit");
                    isURP = targetShader != null;
                    if (!isURP)
                        targetShader = Shader.Find("Standard");
                    break;
            }

            if (targetShader == null)
            {
                statusMessage = "Error: Could not find the selected shader. Check your render pipeline setup.";
                Log("Error: Target shader not found");
                if (batchList.Count > 0)
                    EditorApplication.delayCall += ProcessNextBatchItem;
                return;
            }

            string shaderName = targetShader.name;
            Log($"Using {shaderName} shader for material remapping");

            // Track all created materials so we can clean them up after FBX export
            // (scene-only materials become orphan Objects if not explicitly destroyed)
            createdMaterials = new List<Material>();

            // Group entries by renderer so we fetch/assign sharedMaterials once per renderer
            Renderer currentRenderer = null;
            Material[] currentMats = null;

            foreach (var entry in materialEntries)
            {
                var srcMat = entry.srcMat;
                int m = entry.slotIndex;

                // Only re-fetch the materials array when we move to a different renderer
                if (entry.renderer != currentRenderer)
                {
                    // Write back previous renderer's materials if any
                    if (currentRenderer != null)
                        currentRenderer.sharedMaterials = currentMats;

                    currentRenderer = entry.renderer;
                    currentMats = currentRenderer.sharedMaterials;
                }

                var newMat = new Material(targetShader);
                newMat.name = entry.newName;
                createdMaterials.Add(newMat);

                // Copy color
                Color baseColor = Color.white;
                if (srcMat.HasProperty("_BaseColor"))
                    baseColor = srcMat.GetColor("_BaseColor");
                else if (srcMat.HasProperty("_Color"))
                    baseColor = srcMat.GetColor("_Color");
                else if (srcMat.HasProperty("baseColorFactor"))
                    baseColor = srcMat.GetColor("baseColorFactor");

                if (isURP)
                    newMat.SetColor("_BaseColor", baseColor);
                else
                    newMat.color = baseColor;

                // Copy main texture (albedo)
                Texture mainTex = null;
                foreach (var prop in AlbedoProps)
                {
                    if (mainTex != null) break;
                    if (srcMat.HasProperty(prop))
                        mainTex = srcMat.GetTexture(prop);
                }

                if (mainTex != null)
                {
                    if (isURP)
                        newMat.SetTexture("_BaseMap", mainTex);
                    else
                        newMat.mainTexture = mainTex;
                }

                // Metallic/smoothness
                if (srcMat.HasProperty("_Metallic"))
                    newMat.SetFloat("_Metallic", srcMat.GetFloat("_Metallic"));

                if (srcMat.HasProperty("_Smoothness"))
                {
                    if (isURP) newMat.SetFloat("_Smoothness", srcMat.GetFloat("_Smoothness"));
                    else newMat.SetFloat("_Glossiness", srcMat.GetFloat("_Smoothness"));
                }
                else if (srcMat.HasProperty("_Glossiness"))
                {
                    if (isURP) newMat.SetFloat("_Smoothness", srcMat.GetFloat("_Glossiness"));
                    else newMat.SetFloat("_Glossiness", srcMat.GetFloat("_Glossiness"));
                }

                // Metallic/roughness map
                Texture metallicTex = null;
                foreach (var prop in MetallicProps)
                {
                    if (metallicTex != null) break;
                    if (srcMat.HasProperty(prop))
                        metallicTex = srcMat.GetTexture(prop);
                }
                if (metallicTex != null)
                {
                    newMat.SetTexture("_MetallicGlossMap", metallicTex);
                    newMat.EnableKeyword("_METALLICGLOSSMAP");
                }

                // Normal map
                Texture normalTex = null;
                foreach (var prop in NormalProps)
                {
                    if (normalTex != null) break;
                    if (srcMat.HasProperty(prop))
                        normalTex = srcMat.GetTexture(prop);
                }
                if (normalTex != null)
                {
                    newMat.SetTexture("_BumpMap", normalTex);
                    newMat.EnableKeyword("_NORMALMAP");
                }

                // Occlusion map
                Texture occlusionTex = null;
                foreach (var prop in OcclusionProps)
                {
                    if (occlusionTex != null) break;
                    if (srcMat.HasProperty(prop))
                        occlusionTex = srcMat.GetTexture(prop);
                }
                if (occlusionTex != null)
                {
                    newMat.SetTexture("_OcclusionMap", occlusionTex);
                }

                // Emission
                Texture emissionTex = null;
                foreach (var prop in EmissionTexProps)
                {
                    if (emissionTex != null) break;
                    if (srcMat.HasProperty(prop))
                        emissionTex = srcMat.GetTexture(prop);
                }

                Color emissiveColor = Color.black;
                bool hasEmission = false;
                if (srcMat.HasProperty("_EmissiveFactor"))
                {
                    emissiveColor = srcMat.GetColor("_EmissiveFactor");
                    hasEmission = emissiveColor != Color.black;
                }
                else if (srcMat.HasProperty("_EmissionColor"))
                {
                    emissiveColor = srcMat.GetColor("_EmissionColor");
                    hasEmission = emissiveColor != Color.black;
                }

                if (hasEmission || emissionTex != null)
                {
                    newMat.EnableKeyword("_EMISSION");
                    newMat.SetColor("_EmissionColor", emissiveColor);
                    if (isURP)
                        newMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                    else
                        newMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

                    if (emissionTex != null)
                        newMat.SetTexture("_EmissionMap", emissionTex);
                }

                currentMats[m] = newMat;
            }

            // Write back the last renderer's materials
            if (currentRenderer != null)
                currentRenderer.sharedMaterials = currentMats;

            Log($"Materials remapped to {shaderName} shader for FBX compatibility");

            // ---- Step 5: Export FBX ----
            EditorUtility.DisplayProgressBar("GLB \u2192 FBX", "Exporting FBX file...", 0.8f);
            statusMessage = "Exporting FBX...";
            Repaint();

            // Apply scale override before export
            if (scaleOverride != 1.0f)
            {
                rootObject.transform.localScale = Vector3.one * scaleOverride;
                Log($"Applied scale override: {scaleOverride:G}x");
            }

            string resultPath = ModelExporter.ExportObject(fbxOutputPath, rootObject);

            if (string.IsNullOrEmpty(resultPath))
            {
                statusMessage = "Error: FBX export failed.";
                Log("Error: FBX export returned empty path");
                if (batchList.Count > 0)
                    EditorApplication.delayCall += ProcessNextBatchItem;
                return;
            }

            long fileSize = new FileInfo(fbxOutputPath).Length;
            Log($"FBX exported: {fbxOutputPath} ({FormatFileSize(fileSize)})");

            // ---- Step 6: Create material assets and assign textures ----
            if (fbxOutputPath.StartsWith(Application.dataPath))
            {
                EditorUtility.DisplayProgressBar("GLB \u2192 FBX", "Creating materials with textures...", 0.9f);
                statusMessage = "Creating materials...";
                Repaint();

                AssetDatabase.Refresh();
                Log("Asset database refreshed");

                string fbxAssetPath = "Assets" + fbxOutputPath.Substring(Application.dataPath.Length);
                // Normalize to forward slashes — Path.GetDirectoryName returns backslashes on Windows
                // but AssetDatabase expects forward slashes
                fbxAssetPath = fbxAssetPath.Replace('\\', '/');
                string folderAssetPath = Path.GetDirectoryName(fbxAssetPath).Replace('\\', '/');
                lastExportedFbxAssetPath = fbxAssetPath;

                // Remap materials via ModelImporter
                var fbxImporter = AssetImporter.GetAtPath(fbxAssetPath) as ModelImporter;
                if (fbxImporter != null)
                {
                    fbxImporter.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    fbxImporter.materialLocation = ModelImporterMaterialLocation.External;
                    Log($"FBX importer configured: External materials, ImportStandard mode");

                    fbxImporter.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Local);
                    fbxImporter.SaveAndReimport();

                    // Ensure the Materials subfolder and its contents are fully registered
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                    // Also force-import each texture PNG so they're available as assets
                    // before we try to assign them to materials
                    foreach (var texKvp in textureMap)
                    {
                        string absTexPath = texKvp.Value;
                        if (absTexPath.StartsWith(Application.dataPath))
                        {
                            string texAssetPath = ("Assets" + absTexPath.Substring(Application.dataPath.Length)).Replace('\\', '/');
                            AssetDatabase.ImportAsset(texAssetPath, ImportAssetOptions.ForceSynchronousImport);
                        }
                    }

                    // Build a set of exact material names we created in this conversion.
                    var expectedMatNames = new HashSet<string>(perMaterialTextures.Keys);
                    foreach (var key in perMaterialEmission.Keys)
                        expectedMatNames.Add(key);
                    foreach (var key in perMaterialBaseColor.Keys)
                        expectedMatNames.Add(key);
                    foreach (var key in perMaterialBumpScale.Keys)
                        expectedMatNames.Add(key);
                    foreach (var key in perMaterialSurfaceType.Keys)
                        expectedMatNames.Add(key);
                    foreach (var key in perMaterialAlphaCutoff.Keys)
                        expectedMatNames.Add(key);

                    // Log the name mappings for debugging (verbose only)
                    LogVerbose($"Original → NewName mappings ({originalNameToNewName.Count}):");
                    foreach (var kvp in originalNameToNewName)
                        LogVerbose($"  \"{kvp.Key}\" → \"{kvp.Value}\"");
                    LogVerbose($"Ordered material names ({orderedNewNames.Count}):");
                    for (int oi = 0; oi < orderedNewNames.Count; oi++)
                        LogVerbose($"  [{oi}] orig=\"{orderedOriginalNames[oi]}\" → new=\"{orderedNewNames[oi]}\"");

                    // Find .mat files created by SearchAndRemapMaterials.
                    // IMPORTANT: Only look in the Materials/ subfolder — NOT the parent folder.
                    // The parent folder may contain stale .mat files from previous conversions
                    // that would incorrectly match via index-based fallback.
                    var matPaths = new HashSet<string>();
                    string materialsSubAssetPath = folderAssetPath + "/Materials";
                    string materialsAbsPath = Path.Combine(effectiveOutputFolder, "Materials");

                    // Method 1: AssetDatabase.FindAssets in the Materials/ subfolder only
                    if (AssetDatabase.IsValidFolder(materialsSubAssetPath))
                    {
                        string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { materialsSubAssetPath });
                        foreach (string guid in matGuids)
                            matPaths.Add(AssetDatabase.GUIDToAssetPath(guid));
                        LogVerbose($"FindAssets found {matGuids.Length} material(s) in {materialsSubAssetPath}");
                    }

                    // Method 2: Direct filesystem scan as fallback (in case FindAssets missed them)
                    if (Directory.Exists(materialsAbsPath))
                    {
                        foreach (string matFile in Directory.GetFiles(materialsAbsPath, "*.mat"))
                        {
                            string absPath = matFile.Replace('\\', '/');
                            if (absPath.StartsWith(Application.dataPath))
                            {
                                string assetPath = ("Assets" + absPath.Substring(Application.dataPath.Length)).Replace('\\', '/');
                                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                                matPaths.Add(assetPath);
                            }
                        }
                        LogVerbose($"Filesystem scan: {materialsAbsPath}");
                    }

                    // Fallback: if no Materials/ subfolder exists, search parent folder
                    // (some Unity versions may not create a subfolder for single-material FBXs)
                    if (matPaths.Count == 0)
                    {
                        string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { folderAssetPath });
                        foreach (string guid in matGuids)
                        {
                            string matPath = AssetDatabase.GUIDToAssetPath(guid);
                            // Only include materials whose filename contains our baseName
                            // to avoid picking up stale materials from other conversions
                            string matFileName = Path.GetFileNameWithoutExtension(matPath);
                            if (NormalizeName(matFileName).Contains(NormalizeName(baseName)))
                                matPaths.Add(matPath);
                        }
                        LogVerbose($"Fallback: searched parent folder, found {matPaths.Count} matching material(s)");
                    }

                    Log($"Found {matPaths.Count} material(s) to process");
                    foreach (string mp in matPaths)
                        LogVerbose($"  {mp}");

                    int matsFixed = 0;

                    // Resolve each .mat file to its lookupKey, then apply properties.
                    // Two-pass approach: first try name matching, then index-based fallback
                    // for any materials that couldn't be matched by name.
                    var matPathList = new List<string>(matPaths);
                    var resolvedKeys = new Dictionary<string, string>(); // matPath → lookupKey
                    // Track which ordered indices have been claimed by name matching,
                    // so index-based fallback doesn't double-assign.
                    var claimedIndices = new HashSet<int>();

                    // Pass 1: Name-based matching
                    foreach (string matPath in matPathList)
                    {
                        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (mat == null) continue;

                        string matFileName = Path.GetFileNameWithoutExtension(matPath);
                        string lookupKey = ResolveMaterialLookupKey(
                            matFileName, mat.name, expectedMatNames, originalNameToNewName);

                        if (lookupKey != null)
                        {
                            resolvedKeys[matPath] = lookupKey;
                            int idx = orderedNewNames.IndexOf(lookupKey);
                            if (idx >= 0) claimedIndices.Add(idx);
                            LogVerbose($"  Name matched: \"{matFileName}\" → {lookupKey}");
                        }
                    }

                    // Pass 2: Index-based fallback for unmatched materials
                    int fallbackIdx = 0;
                    foreach (string matPath in matPathList)
                    {
                        if (resolvedKeys.ContainsKey(matPath)) continue;

                        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (mat == null) continue;

                        // Find next unclaimed index
                        while (fallbackIdx < orderedNewNames.Count && claimedIndices.Contains(fallbackIdx))
                            fallbackIdx++;

                        if (fallbackIdx < orderedNewNames.Count)
                        {
                            string matFileName = Path.GetFileNameWithoutExtension(matPath);
                            string fallbackKey = orderedNewNames[fallbackIdx];
                            resolvedKeys[matPath] = fallbackKey;
                            claimedIndices.Add(fallbackIdx);
                            LogVerbose($"  Index fallback [{fallbackIdx}]: \"{matFileName}\" → {fallbackKey}");
                            fallbackIdx++;
                        }
                        else
                        {
                            string matFileName = Path.GetFileNameWithoutExtension(matPath);
                            LogVerbose($"  Skipping: \"{matFileName}\" — no matching material data");
                        }
                    }

                    // Apply properties to all resolved materials
                    foreach (var kvp in resolvedKeys)
                    {
                        var mat = AssetDatabase.LoadAssetAtPath<Material>(kvp.Key);
                        if (mat == null) continue;

                        LogVerbose($"  Applying properties: \"{Path.GetFileNameWithoutExtension(kvp.Key)}\" → {kvp.Value}");

                        if (ApplyMaterialProperties(mat, kvp.Value, targetShader, isURP,
                            perMaterialTextures, perMaterialBaseColor, perMaterialMetallic,
                            perMaterialSmoothness, perMaterialBumpScale, perMaterialSurfaceType,
                            perMaterialAlphaCutoff, perMaterialEmission))
                        {
                            matsFixed++;
                        }
                    }

                    AssetDatabase.SaveAssets();
                    Log($"Assigned textures to {matsFixed} material(s)");
                }
                else
                {
                    Log("Warning: Could not get ModelImporter for FBX \u2014 materials may need manual texture assignment");
                }
            }

            if (!fbxOutputPath.StartsWith(Application.dataPath))
            {
                Log("Warning: Output folder is outside Assets/ — material-to-texture assignment was skipped. " +
                    "Move the output folder inside your project's Assets/ folder for automatic material setup.");
                statusMessage = $"Success (partial): Exported FBX + textures to:\n{effectiveOutputFolder}\n\n" +
                    "⚠ Materials were NOT configured because the output is outside Assets/.\n" +
                    "Move output to an Assets/ subfolder for full automatic setup.";
            }
            else
            {
                statusMessage = $"Success! Exported to:\n{fbxOutputPath}\nMaterials + textures in: {effectiveOutputFolder}";
            }

            // ---- Step 7: Auto-prefab generation ----
            if (autoPrefab && fbxOutputPath.StartsWith(Application.dataPath) && !string.IsNullOrEmpty(lastExportedFbxAssetPath))
            {
                EditorUtility.DisplayProgressBar("GLB \u2192 FBX", "Creating prefab...", 0.95f);
                var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(lastExportedFbxAssetPath);
                if (fbxAsset != null)
                {
                    string prefabDir = Path.GetDirectoryName(lastExportedFbxAssetPath).Replace('\\', '/');
                    string prefabPath = prefabDir + "/" + baseName + ".prefab";
                    // Avoid overwriting existing prefabs
                    if (AssetDatabase.LoadAssetAtPath<Object>(prefabPath) != null)
                    {
                        int pi = 1;
                        while (AssetDatabase.LoadAssetAtPath<Object>(prefabDir + "/" + baseName + "_" + pi + ".prefab") != null)
                            pi++;
                        prefabPath = prefabDir + "/" + baseName + "_" + pi + ".prefab";
                    }
                    // Instantiate the FBX model, save as prefab, then clean up
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
                    if (instance != null)
                    {
                        var prefab = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                        DestroyImmediate(instance);
                        if (prefab != null)
                        {
                            Log($"Prefab created: {prefabPath}");
                            statusMessage += $"\nPrefab: {Path.GetFileName(prefabPath)}";
                        }
                        else
                        {
                            Log("Warning: Prefab creation failed");
                        }
                    }
                    else
                    {
                        Log("Warning: Could not instantiate FBX for prefab creation");
                    }
                }
            }

            // ---- Step 8: Auto-LOD generation ----
            if (autoLOD && fbxOutputPath.StartsWith(Application.dataPath) && !string.IsNullOrEmpty(lastExportedFbxAssetPath))
            {
                EditorUtility.DisplayProgressBar("GLB \u2192 FBX", "Generating LODs...", 0.97f);
                try
                {
                    GenerateLODs(lastExportedFbxAssetPath, baseName, lodLevels);
                }
                catch (System.Exception lodEx)
                {
                    Log($"Warning: LOD generation failed: {lodEx.Message}");
                }
            }

            // ---- Step 9: Animation extraction ----
            if (extractAnimations && fbxOutputPath.StartsWith(Application.dataPath) && !string.IsNullOrEmpty(lastExportedFbxAssetPath))
            {
                try
                {
                    int animCount = ExtractAnimations(gltfImport, lastExportedFbxAssetPath, baseName);
                    if (animCount > 0)
                        statusMessage += $"\nAnimations: {animCount} clip(s) extracted";
                }
                catch (System.Exception animEx)
                {
                    Log($"Warning: Animation extraction failed: {animEx.Message}");
                }
            }

            // ---- Step 10: Mesh optimization ----
            if (meshOptimize && fbxOutputPath.StartsWith(Application.dataPath) && !string.IsNullOrEmpty(lastExportedFbxAssetPath))
            {
                try
                {
                    int optimized = OptimizeMeshes(lastExportedFbxAssetPath);
                    if (optimized > 0)
                        Log($"Optimized {optimized} mesh(es) for GPU cache performance");
                }
                catch (System.Exception optEx)
                {
                    Log($"Warning: Mesh optimization failed: {optEx.Message}");
                }
            }

            // Add to conversion history
            if (!string.IsNullOrEmpty(lastExportedFbxAssetPath))
                AddToHistory(lastExportedFbxAssetPath);

            // Build conversion stats
            lastOutputFileSize = File.Exists(fbxOutputPath) ? new FileInfo(fbxOutputPath).Length : 0;
            lastVertexCount = totalVerts;
            lastTriangleCount = totalTris;
            lastMeshCount = meshCount;
            lastMaterialCount = matCount;
            lastTextureCount = texturesSaved;
            lastStatsText =
                $"Source:  {FormatFileSize(lastSourceFileSize)}   →   FBX: {FormatFileSize(lastOutputFileSize)}\n" +
                $"Meshes: {lastMeshCount}    Materials: {lastMaterialCount}    Textures: {lastTextureCount}\n" +
                $"Vertices: {lastVertexCount:N0}    Triangles: {lastTriangleCount:N0}";

            // Track elapsed time for single (non-batch) conversions
            if (batchTotal <= 1)
            {
                double elapsed = EditorApplication.timeSinceStartup - conversionStartTime;
                lastConversionDuration = FormatDuration(elapsed);
                statusMessage += $"\nCompleted in {lastConversionDuration}.";
            }

            // Locate in Project window if requested (only on last file for batch)
            bool isLastInBatch = batchList.Count == 0;
            if (locateAfterConvert && !string.IsNullOrEmpty(lastExportedFbxAssetPath) && isLastInBatch)
            {
                LocateExportedFBX();
                // Close the converter window after locating (only for single file)
                if (batchTotal <= 1)
                    EditorApplication.delayCall += () => Close();
            }

            // Continue batch if more files remain
            if (batchList.Count > 0)
            {
                EditorApplication.delayCall += ProcessNextBatchItem;
            }
        }
        catch (System.Exception ex)
        {
            statusMessage = $"Error: {ex.Message}";
            Log($"Exception: {ex}");
            Debug.LogException(ex);

            // On error during batch, skip this file and continue with the rest
            if (batchList.Count > 0)
            {
                Log($"Skipping failed file, continuing batch...");
                EditorApplication.delayCall += ProcessNextBatchItem;
            }
        }
        finally
        {
            // Clean up temporary materials created in Step 4 to prevent memory leaks.
            // Must happen before DestroyImmediate(rootObject) since the renderers
            // still reference these materials.
            if (createdMaterials != null)
            {
                foreach (var mat in createdMaterials)
                {
                    if (mat != null)
                        DestroyImmediate(mat);
                }
            }

            if (rootObject != null)
                DestroyImmediate(rootObject);

            if (gltfImport != null)
            {
                gltfImport.Dispose();
                gltfImport = null;
            }

            EditorUtility.ClearProgressBar();
            isConverting = false;
            Repaint();
        }
    }

    /// <summary>
    /// Pings and selects the exported FBX file in Unity's Project window.
    /// </summary>
    private void LocateExportedFBX()
    {
        if (string.IsNullOrEmpty(lastExportedFbxAssetPath)) return;

        var asset = AssetDatabase.LoadAssetAtPath<Object>(lastExportedFbxAssetPath);
        if (asset != null)
        {
            // Select the asset in Project window
            Selection.activeObject = asset;
            // Ping it (highlights with yellow flash)
            EditorGUIUtility.PingObject(asset);
            Log($"Located in Project: {lastExportedFbxAssetPath}");
        }
        else
        {
            Log($"Warning: Could not locate asset at {lastExportedFbxAssetPath}");
        }
    }

    // ================================================================
    //  FBX → GLB REVERSE CONVERSION
    // ================================================================

    /// <summary>
    /// Converts an FBX file to GLB (glTF-binary) format using GLTFast's export API.
    /// Loads the FBX as a Unity asset, instantiates it, then exports via GameObjectExport.
    /// Supports scale override, subfolder-per-file, and batch conversion.
    /// </summary>
    private async void ConvertFBXtoGLB()
    {
        isConverting = true;
        statusMessage = "Loading FBX...";
        lastExportedFbxAssetPath = "";
        lastStatsText = "";
        Repaint();

        // Capture source file size for stats
        lastSourceFileSize = File.Exists(inputPath) ? new FileInfo(inputPath).Length : 0;

        GameObject rootObject = null;
        // Declared outside try so finally can always clean up temp files on error
        string tempCopyPath = null;

        try
        {
            // ---- Step 1: Load FBX ----
            Log("Loading FBX: " + Path.GetFileName(inputPath));
            EditorUtility.DisplayProgressBar("FBX \u2192 GLB", "Loading FBX file...", 0.1f);

            // The FBX must be inside the Assets folder for AssetDatabase to load it.
            // If it's outside, we need to copy it temporarily.
            string fbxAssetPath = null;
            bool isInsideAssets = inputPath.StartsWith(Application.dataPath);

            if (isInsideAssets)
            {
                fbxAssetPath = "Assets" + inputPath.Substring(Application.dataPath.Length);
                fbxAssetPath = fbxAssetPath.Replace('\\', '/');
            }
            else
            {
                // Copy to a temporary location inside Assets
                string tempDir = Path.Combine(Application.dataPath, "__TempFBXImport__");
                if (!Directory.Exists(tempDir))
                    Directory.CreateDirectory(tempDir);
                tempCopyPath = Path.Combine(tempDir, Path.GetFileName(inputPath));
                File.Copy(inputPath, tempCopyPath, true);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                fbxAssetPath = ("Assets/__TempFBXImport__/" + Path.GetFileName(inputPath)).Replace('\\', '/');
                Log("FBX is outside Assets/ — created temporary copy for import");
            }

            AssetDatabase.ImportAsset(fbxAssetPath, ImportAssetOptions.ForceSynchronousImport);

            var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxAssetPath);
            if (fbxPrefab == null)
            {
                statusMessage = "Error: Failed to load FBX file. Ensure it's a valid FBX.";
                Log("Error: FBX load failed — AssetDatabase could not load the model");
                if (batchList.Count > 0)
                    EditorApplication.delayCall += ProcessNextBatchItem;
                return;
            }

            // ---- Step 2: Instantiate ----
            EditorUtility.DisplayProgressBar("FBX \u2192 GLB", "Instantiating model...", 0.3f);
            string baseName = SanitizeFilename(exportName.Trim());
            rootObject = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
            if (rootObject == null)
            {
                // Fallback: Instantiate as regular object
                rootObject = Object.Instantiate(fbxPrefab);
            }
            rootObject.name = baseName;

            // Collect stats
            int meshCount = 0, matCount = 0, totalVerts = 0, totalTris = 0;
            foreach (var renderer in rootObject.GetComponentsInChildren<Renderer>())
            {
                Mesh mesh = null;
                if (renderer is SkinnedMeshRenderer smr)
                {
                    meshCount++;
                    mesh = smr.sharedMesh;
                }
                else if (renderer is MeshRenderer)
                {
                    meshCount++;
                    var mf = renderer.GetComponent<MeshFilter>();
                    if (mf != null) mesh = mf.sharedMesh;
                }
                matCount += renderer.sharedMaterials.Length;
                if (mesh != null)
                {
                    totalVerts += mesh.vertexCount;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                        totalTris += (int)mesh.GetIndexCount(s) / 3;
                }
            }
            Log($"Instantiated \u2014 {meshCount} renderer(s), {matCount} material(s), {totalVerts:N0} verts, {totalTris:N0} tris");

            // Apply scale override before export
            if (scaleOverride != 1.0f)
            {
                rootObject.transform.localScale = Vector3.one * scaleOverride;
                Log($"Applied scale override: {scaleOverride:G}x");
            }

            // ---- Step 3: Determine output path ----
            EditorUtility.DisplayProgressBar("FBX \u2192 GLB", "Preparing export...", 0.5f);
            statusMessage = "Preparing GLB export...";
            Repaint();

            string effectiveOutputFolder = outputFolder;
            if (subfolderPerFile)
            {
                effectiveOutputFolder = Path.Combine(outputFolder, baseName);
                if (!Directory.Exists(effectiveOutputFolder))
                {
                    Directory.CreateDirectory(effectiveOutputFolder);
                    Log($"Created subfolder: {baseName}/");
                }
            }

            string glbOutputPath = Path.Combine(effectiveOutputFolder, baseName + ".glb");

            // Prevent silent overwrite
            if (File.Exists(glbOutputPath))
            {
                int dupeIndex = 1;
                while (File.Exists(glbOutputPath))
                {
                    glbOutputPath = Path.Combine(effectiveOutputFolder, $"{baseName}_{dupeIndex}.glb");
                    dupeIndex++;
                }
                Log($"GLB already exists — using: {Path.GetFileName(glbOutputPath)}");
            }

            // Ensure output folder exists
            string glbDir = Path.GetDirectoryName(glbOutputPath);
            if (!Directory.Exists(glbDir))
                Directory.CreateDirectory(glbDir);

            // ---- Step 4: Export to GLB via GLTFast Export API (via reflection) ----
            // GLTFast.Export is in a separate assembly (glTFast.Export) with autoReferenced=false,
            // so we can't use it directly from Assembly-CSharp-Editor. Reflection is required.
            EditorUtility.DisplayProgressBar("FBX \u2192 GLB", "Exporting to GLB...", 0.7f);
            statusMessage = "Exporting GLB...";
            Repaint();

            bool success = await ExportToGLBViaReflection(rootObject, glbOutputPath, baseName);

            if (!success)
            {
                statusMessage = "Error: GLB export failed. Check console for details.";
                Log("Error: GLB export returned false — see console for GLTFast error details");
                if (batchList.Count > 0)
                    EditorApplication.delayCall += ProcessNextBatchItem;
                return;
            }

            long glbFileSize = File.Exists(glbOutputPath) ? new FileInfo(glbOutputPath).Length : 0;
            Log($"GLB exported: {glbOutputPath} ({FormatFileSize(glbFileSize)})");

            // If the output is inside Assets, refresh so it appears in the Project window
            if (glbOutputPath.StartsWith(Application.dataPath))
            {
                AssetDatabase.Refresh();
                lastExportedFbxAssetPath = ("Assets" + glbOutputPath.Substring(Application.dataPath.Length)).Replace('\\', '/');
            }

            if (glbOutputPath.StartsWith(Application.dataPath))
            {
                statusMessage = $"Success! Exported GLB to:\n{glbOutputPath}";
            }
            else
            {
                statusMessage = $"Success! Exported GLB to:\n{glbOutputPath}\n\n" +
                    "\u26A0 Output is outside Assets/ — file won't appear in Unity's Project window.";
            }

            // Add to conversion history
            if (!string.IsNullOrEmpty(lastExportedFbxAssetPath))
                AddToHistory(lastExportedFbxAssetPath);

            // Build conversion stats
            lastOutputFileSize = glbFileSize;
            lastVertexCount = totalVerts;
            lastTriangleCount = totalTris;
            lastMeshCount = meshCount;
            lastMaterialCount = matCount;
            lastTextureCount = 0; // textures are embedded in GLB
            lastStatsText =
                $"Source FBX:  {FormatFileSize(lastSourceFileSize)}   \u2192   GLB: {FormatFileSize(lastOutputFileSize)}\n" +
                $"Meshes: {lastMeshCount}    Materials: {lastMaterialCount}\n" +
                $"Vertices: {lastVertexCount:N0}    Triangles: {lastTriangleCount:N0}";

            // Track elapsed time for single (non-batch) conversions
            if (batchTotal <= 1)
            {
                double elapsed = EditorApplication.timeSinceStartup - conversionStartTime;
                lastConversionDuration = FormatDuration(elapsed);
                statusMessage += $"\nCompleted in {lastConversionDuration}.";
            }

            // Locate in Project window if requested
            bool isLastInBatch = batchList.Count == 0;
            if (locateAfterConvert && !string.IsNullOrEmpty(lastExportedFbxAssetPath) && isLastInBatch)
            {
                LocateExportedFBX();
                if (batchTotal <= 1)
                    EditorApplication.delayCall += () => Close();
            }

            // Continue batch if more files remain
            if (batchList.Count > 0)
                EditorApplication.delayCall += ProcessNextBatchItem;
        }
        catch (System.Exception ex)
        {
            statusMessage = $"Error: {ex.Message}";
            Log($"Exception: {ex}");
            Debug.LogException(ex);

            if (batchList.Count > 0)
            {
                Log("Skipping failed file, continuing batch...");
                EditorApplication.delayCall += ProcessNextBatchItem;
            }
        }
        finally
        {
            if (rootObject != null)
                DestroyImmediate(rootObject);

            // Always clean up temp copy (even on exception)
            CleanupTempFBX(tempCopyPath);

            EditorUtility.ClearProgressBar();
            isConverting = false;
            Repaint();
        }
    }

    /// <summary>
    /// Cleans up a temporary FBX copy created when converting files from outside Assets/.
    /// </summary>
    private static void CleanupTempFBX(string tempCopyPath)
    {
        if (string.IsNullOrEmpty(tempCopyPath)) return;

        try
        {
            if (File.Exists(tempCopyPath))
                File.Delete(tempCopyPath);
            // Also delete the .meta file
            string metaPath = tempCopyPath + ".meta";
            if (File.Exists(metaPath))
                File.Delete(metaPath);
            // Remove the temp directory if empty
            string tempDir = Path.GetDirectoryName(tempCopyPath);
            if (Directory.Exists(tempDir) && Directory.GetFiles(tempDir).Length == 0 && Directory.GetDirectories(tempDir).Length == 0)
            {
                Directory.Delete(tempDir);
                string dirMeta = tempDir + ".meta";
                if (File.Exists(dirMeta))
                    File.Delete(dirMeta);
            }
            AssetDatabase.Refresh();
        }
        catch (System.Exception)
        {
            // Non-critical — temp files will be cleaned up manually
        }
    }

    /// <summary>
    /// Exports a GameObject hierarchy to GLB via GLTFast's GameObjectExport API using reflection.
    /// The glTFast.Export assembly has autoReferenced=false, so it cannot be used directly
    /// from the default Assembly-CSharp-Editor. This method uses System.Reflection to:
    ///   1. Create ExportSettings (Format = Binary, FileConflictResolution = Overwrite)
    ///   2. Create GameObjectExportSettings (OnlyActiveInHierarchy = true)
    ///   3. Construct GameObjectExport(exportSettings, goExportSettings)
    ///   4. Call AddScene(GameObject[], string)
    ///   5. Await SaveToFileAndDispose(string)
    /// Returns true on success, false on failure.
    /// </summary>
    private async System.Threading.Tasks.Task<bool> ExportToGLBViaReflection(
        GameObject rootObject, string outputPath, string sceneName)
    {
        const string exportAssembly = "glTFast.Export";
        const string exportNs = "GLTFast.Export";
        const System.Reflection.BindingFlags pub = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;

        try
        {
            // Find the glTFast.Export assembly
            System.Reflection.Assembly exportAsm = null;
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetName().Name == exportAssembly)
                {
                    exportAsm = asm;
                    break;
                }
            }
            if (exportAsm == null)
            {
                Log("Error: glTFast.Export assembly not found. Ensure com.unity.cloud.gltfast is installed.");
                return false;
            }

            // Get types
            var exportSettingsType = exportAsm.GetType($"{exportNs}.ExportSettings");
            var goExportSettingsType = exportAsm.GetType($"{exportNs}.GameObjectExportSettings");
            var gameObjExportType = exportAsm.GetType($"{exportNs}.GameObjectExport");
            var gltfFormatType = exportAsm.GetType($"{exportNs}.GltfFormat");
            var fileConflictType = exportAsm.GetType($"{exportNs}.FileConflictResolution");

            if (exportSettingsType == null || goExportSettingsType == null || gameObjExportType == null)
            {
                Log("Error: Could not find GLTFast Export types. The package version may be incompatible.");
                return false;
            }

            // Create ExportSettings
            var exportSettings = System.Activator.CreateInstance(exportSettingsType);

            // Set Format = GltfFormat.Binary (value 1)
            if (gltfFormatType != null)
            {
                var formatProp = exportSettingsType.GetProperty("Format", pub);
                if (formatProp != null)
                    formatProp.SetValue(exportSettings, System.Enum.ToObject(gltfFormatType, 1)); // Binary = 1
            }

            // Set FileConflictResolution = Overwrite (value 1)
            if (fileConflictType != null)
            {
                var fcrProp = exportSettingsType.GetProperty("FileConflictResolution", pub);
                if (fcrProp != null)
                    fcrProp.SetValue(exportSettings, System.Enum.ToObject(fileConflictType, 1)); // Overwrite = 1
            }

            // Create GameObjectExportSettings
            var goExportSettings = System.Activator.CreateInstance(goExportSettingsType);
            var onlyActiveProp = goExportSettingsType.GetProperty("OnlyActiveInHierarchy", pub);
            if (onlyActiveProp != null)
                onlyActiveProp.SetValue(goExportSettings, true);

            // Create GameObjectExport(exportSettings, goExportSettings)
            // Constructor: GameObjectExport(ExportSettings, GameObjectExportSettings, IMaterialExport, IDeferAgent, ICodeLogger)
            // Find the constructor that accepts ExportSettings (avoids picking a parameterless ctor by mistake)
            System.Reflection.ConstructorInfo ctor = null;
            foreach (var c in gameObjExportType.GetConstructors())
            {
                foreach (var p in c.GetParameters())
                {
                    if (p.ParameterType == exportSettingsType) { ctor = c; break; }
                }
                if (ctor != null) break;
            }
            if (ctor == null)
            {
                // Fallback: use first constructor
                ctor = gameObjExportType.GetConstructors()[0];
            }
            var ctorParams = ctor.GetParameters();
            var args = new object[ctorParams.Length];
            for (int i = 0; i < ctorParams.Length; i++)
            {
                if (ctorParams[i].ParameterType == exportSettingsType)
                    args[i] = exportSettings;
                else if (ctorParams[i].ParameterType == goExportSettingsType)
                    args[i] = goExportSettings;
                else
                    args[i] = null; // materialExport, deferAgent, logger — all optional
            }
            var exportObj = ctor.Invoke(args);

            // Call AddScene(GameObject[], string)
            var addSceneMethod = gameObjExportType.GetMethod("AddScene", new[]
            {
                typeof(GameObject[]),
                typeof(string)
            });
            if (addSceneMethod == null)
            {
                Log("Error: GameObjectExport.AddScene method not found.");
                return false;
            }
            var addSceneResult = addSceneMethod.Invoke(exportObj, new object[] { new[] { rootObject }, sceneName });
            if (addSceneResult is bool addSuccess && !addSuccess)
            {
                Log("Error: GameObjectExport.AddScene returned false — scene could not be added.");
                return false;
            }

            // Call SaveToFileAndDispose(string) — returns Task<bool>
            var saveMethod = gameObjExportType.GetMethod("SaveToFileAndDispose",
                new[] { typeof(string), typeof(System.Threading.CancellationToken) });
            if (saveMethod == null)
            {
                // Try overload without CancellationToken
                saveMethod = gameObjExportType.GetMethod("SaveToFileAndDispose",
                    new[] { typeof(string) });
            }
            if (saveMethod == null)
            {
                Log("Error: GameObjectExport.SaveToFileAndDispose method not found.");
                return false;
            }

            object taskObj;
            if (saveMethod.GetParameters().Length == 2)
                taskObj = saveMethod.Invoke(exportObj, new object[] { outputPath, System.Threading.CancellationToken.None });
            else
                taskObj = saveMethod.Invoke(exportObj, new object[] { outputPath });

            // Await the Task<bool>
            if (taskObj is System.Threading.Tasks.Task<bool> resultTask)
            {
                return await resultTask;
            }
            else
            {
                Log("Error: SaveToFileAndDispose did not return Task<bool>.");
                return false;
            }
        }
        catch (System.Exception ex)
        {
            Log($"Error during GLB export: {ex.Message}");
            if (ex.InnerException != null)
                Log($"  Inner: {ex.InnerException.Message}");
            Debug.LogException(ex);
            return false;
        }
    }

    // ================================================================
    //  MATERIAL NAME RESOLUTION
    // ================================================================

    /// <summary>
    /// Resolves a .mat file's name to its corresponding internal lookupKey.
    /// Tries: direct match → normalized match → original-name dictionary → fuzzy match.
    /// Returns null if no match is found (caller should use index-based fallback).
    /// </summary>
    private static string ResolveMaterialLookupKey(
        string matFileName, string matName,
        HashSet<string> expectedMatNames,
        Dictionary<string, string> originalNameToNewName)
    {
        // 1. Direct match on our internal names (baseName_Mat0, etc.)
        if (expectedMatNames.Contains(matFileName))
            return matFileName;
        if (expectedMatNames.Contains(matName))
            return matName;

        // 2. Normalized match — Unity replaces hyphens with underscores in .mat filenames
        //    so "MyModel-Mat0" becomes "MyModel_Mat0.mat" on disk
        string normFileName = NormalizeName(matFileName);
        string normMatName = NormalizeName(matName);
        foreach (string expected in expectedMatNames)
        {
            string expNorm = NormalizeName(expected);
            if (expNorm == normFileName || expNorm == normMatName)
                return expected;
        }

        // 3. Original GLB material name → map to our internal name
        if (originalNameToNewName.TryGetValue(matFileName, out var mapped1))
            return mapped1;
        if (originalNameToNewName.TryGetValue(matName, out var mapped2))
            return mapped2;

        // 4 & 5. Normalized + fuzzy match on original names (single pass)
        //    First try exact normalized match, then substring containment.
        //    Require minimum 3 chars for fuzzy to avoid false positives on short names.
        string fuzzyFallback = null;
        foreach (var kvp in originalNameToNewName)
        {
            string origNorm = NormalizeName(kvp.Key);
            if (string.IsNullOrEmpty(origNorm)) continue;

            // Exact normalized match (step 4)
            if (origNorm == normFileName || origNorm == normMatName)
                return kvp.Value;

            // Fuzzy substring match (step 5) — remember first match as fallback
            if (fuzzyFallback == null && origNorm.Length >= 3)
            {
                if ((normFileName.Length >= 3 &&
                    (normFileName.Contains(origNorm) || origNorm.Contains(normFileName))) ||
                    (normMatName.Length >= 3 &&
                    (normMatName.Contains(origNorm) || origNorm.Contains(normMatName))))
                {
                    fuzzyFallback = kvp.Value;
                }
            }
        }
        if (fuzzyFallback != null)
            return fuzzyFallback;

        // 6. Fuzzy match on expected names (normalized substring)
        foreach (string expected in expectedMatNames)
        {
            string expNorm = NormalizeName(expected);
            if (expNorm.Length < 3) continue;
            if (normFileName.Length >= 3 &&
                (normFileName.Contains(expNorm) || expNorm.Contains(normFileName)))
                return expected;
            if (normMatName.Length >= 3 &&
                (normMatName.Contains(expNorm) || expNorm.Contains(normMatName)))
                return expected;
        }

        return null;
    }

    /// <summary>
    /// Normalizes a material/file name for comparison.
    /// Unity sanitizes .mat filenames by replacing hyphens and spaces with underscores.
    /// </summary>
    private static string NormalizeName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        return name.Replace('-', '_').Replace(' ', '_').ToLowerInvariant();
    }

    // ================================================================
    //  MATERIAL PROPERTY APPLICATION
    // ================================================================

    /// <summary>
    /// Applies all saved properties (shader, colors, scalars, textures) to an
    /// externalized .mat asset. Called once per material found by Step 6.
    /// Returns true if any property was actually set.
    /// </summary>
    private bool ApplyMaterialProperties(
        Material mat, string lookupKey, Shader targetShader, bool isURP,
        Dictionary<string, Dictionary<string, string>> perMaterialTextures,
        Dictionary<string, Color> perMaterialBaseColor,
        Dictionary<string, float> perMaterialMetallic,
        Dictionary<string, float> perMaterialSmoothness,
        Dictionary<string, float> perMaterialBumpScale,
        Dictionary<string, int> perMaterialSurfaceType,
        Dictionary<string, float> perMaterialAlphaCutoff,
        Dictionary<string, Color> perMaterialEmission)
    {
        // Look up textures for this specific material
        perMaterialTextures.TryGetValue(lookupKey, out var matTextures);

        // Ensure the material uses the correct shader
        if (mat.shader != targetShader)
            mat.shader = targetShader;

        bool assigned = false;

        // Restore base color
        if (perMaterialBaseColor.TryGetValue(lookupKey, out var savedBaseColor))
        {
            if (isURP)
                mat.SetColor("_BaseColor", savedBaseColor);
            else
                mat.color = savedBaseColor;
            assigned = true;
        }

        // Restore metallic value
        if (perMaterialMetallic.TryGetValue(lookupKey, out var savedMetallic))
        {
            mat.SetFloat("_Metallic", savedMetallic);
            assigned = true;
        }

        // Restore smoothness value
        if (perMaterialSmoothness.TryGetValue(lookupKey, out var savedSmoothness))
        {
            if (isURP)
                mat.SetFloat("_Smoothness", savedSmoothness);
            else
                mat.SetFloat("_Glossiness", savedSmoothness);
            assigned = true;
        }

        // Restore normal map scale (bump strength)
        if (perMaterialBumpScale.TryGetValue(lookupKey, out var savedBumpScale))
        {
            mat.SetFloat("_BumpScale", savedBumpScale);
            assigned = true;
        }

        // Restore surface type (opaque / transparent)
        if (perMaterialSurfaceType.TryGetValue(lookupKey, out var savedSurface))
        {
            if (savedSurface == 1) // Transparent
            {
                if (isURP)
                {
                    mat.SetFloat("_Surface", 1f);
                    mat.SetFloat("_Blend", 0f); // Alpha blend
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                }
                else
                {
                    mat.SetFloat("_Mode", 3f); // Standard shader Transparent mode
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                assigned = true;
                LogVerbose($"    Restored transparent surface type on {mat.name}");
            }
        }

        // Restore alpha cutoff
        if (perMaterialAlphaCutoff.TryGetValue(lookupKey, out var savedCutoff))
        {
            mat.SetFloat("_Cutoff", savedCutoff);
            if (isURP)
                mat.SetFloat("_AlphaClip", 1f);
            mat.EnableKeyword("_ALPHATEST_ON");
            assigned = true;
        }

        // Assign textures if this material has any
        if (matTextures != null)
        {
            foreach (var kvp in matTextures)
            {
                string suffix = kvp.Key;
                string absTexPath = kvp.Value;
                if (!absTexPath.StartsWith(Application.dataPath)) continue;

                string texAssetPath = ("Assets" + absTexPath.Substring(Application.dataPath.Length)).Replace('\\', '/');
                var texAsset = AssetDatabase.LoadAssetAtPath<Texture2D>(texAssetPath);
                if (texAsset == null)
                {
                    LogVerbose($"    Warning: Could not load texture at {texAssetPath}");
                    continue;
                }

                if (IsAlbedoProperty(suffix))
                {
                    if (isURP) mat.SetTexture("_BaseMap", texAsset);
                    else mat.mainTexture = texAsset;
                    assigned = true;
                    LogVerbose($"    Assigned base map to {mat.name}: {texAsset.name}");
                }
                else if (IsNormalProperty(suffix))
                {
                    // Ensure Unity treats this texture as a normal map
                    var texImporter = AssetImporter.GetAtPath(texAssetPath) as TextureImporter;
                    if (texImporter != null && texImporter.textureType != TextureImporterType.NormalMap)
                    {
                        texImporter.textureType = TextureImporterType.NormalMap;
                        texImporter.SaveAndReimport();
                        texAsset = AssetDatabase.LoadAssetAtPath<Texture2D>(texAssetPath);
                    }

                    mat.SetTexture("_BumpMap", texAsset);
                    mat.EnableKeyword("_NORMALMAP");
                    assigned = true;
                    LogVerbose($"    Assigned normal map to {mat.name}: {texAsset.name}");
                }
                else if (IsMetallicProperty(suffix))
                {
                    mat.SetTexture("_MetallicGlossMap", texAsset);
                    mat.EnableKeyword("_METALLICGLOSSMAP");
                    assigned = true;
                    LogVerbose($"    Assigned metallic map to {mat.name}: {texAsset.name}");
                }
                else if (IsOcclusionProperty(suffix))
                {
                    mat.SetTexture("_OcclusionMap", texAsset);
                    assigned = true;
                    LogVerbose($"    Assigned occlusion map to {mat.name}: {texAsset.name}");
                }
                else if (IsEmissionProperty(suffix))
                {
                    mat.SetTexture("_EmissionMap", texAsset);
                    mat.EnableKeyword("_EMISSION");
                    assigned = true;
                    LogVerbose($"    Assigned emission map to {mat.name}: {texAsset.name}");
                }
                else if (IsHeightProperty(suffix))
                {
                    mat.SetTexture("_ParallaxMap", texAsset);
                    mat.EnableKeyword("_PARALLAXMAP");
                    assigned = true;
                    LogVerbose($"    Assigned height map to {mat.name}: {texAsset.name}");
                }
                else if (IsDetailProperty(suffix))
                {
                    mat.SetTexture("_DetailAlbedoMap", texAsset);
                    mat.EnableKeyword("_DETAIL_MULX2");
                    assigned = true;
                    LogVerbose($"    Assigned detail map to {mat.name}: {texAsset.name}");
                }
            }
        }

        // Restore emission color that was captured in Step 3
        if (perMaterialEmission.TryGetValue(lookupKey, out var savedEmission))
        {
            mat.SetColor("_EmissionColor", savedEmission);
            mat.EnableKeyword("_EMISSION");
            if (isURP)
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            else
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            assigned = true;
            LogVerbose($"    Restored emission color on {mat.name}: {savedEmission}");
        }

        if (assigned)
            EditorUtility.SetDirty(mat);

        return assigned;
    }

    // ================================================================
    //  LOD GENERATION
    // ================================================================

    /// <summary>
    /// Creates LOD meshes and a LODGroup prefab from an imported FBX.
    /// Uses simple triangle decimation (every Nth triangle kept) per LOD level.
    /// LOD0 = original, LOD1 ≈ 50%, LOD2 ≈ 25%, LOD3 ≈ 12%.
    /// </summary>
    private void GenerateLODs(string fbxAssetPath, string baseName, int levels)
    {
        var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxAssetPath);
        if (fbxAsset == null) { Log("Warning: Could not load FBX for LOD generation"); return; }

        string dir = Path.GetDirectoryName(fbxAssetPath).Replace('\\', '/');
        string prefabPath = dir + "/" + baseName + "_LOD.prefab";
        // Avoid overwrite
        if (AssetDatabase.LoadAssetAtPath<Object>(prefabPath) != null)
        {
            int pi = 1;
            while (AssetDatabase.LoadAssetAtPath<Object>(dir + "/" + baseName + "_LOD_" + pi + ".prefab") != null) pi++;
            prefabPath = dir + "/" + baseName + "_LOD_" + pi + ".prefab";
        }

        // Instantiate a working copy
        var root = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
        if (root == null) { Log("Warning: Could not instantiate FBX for LOD generation"); return; }

        // Collect all renderers from the original
        var originalRenderers = root.GetComponentsInChildren<Renderer>();
        if (originalRenderers.Length == 0)
        {
            DestroyImmediate(root);
            Log("Warning: No renderers found for LOD generation");
            return;
        }

        // Create LOD parent
        var lodParent = new GameObject(baseName + "_LOD");
        var lodGroup = lodParent.AddComponent<LODGroup>();

        // Screen transition percentages per level (LOD0=100%, LOD1≈50%, LOD2≈25%, LOD3≈12%)
        float[] screenPercentages = { 0.5f, 0.25f, 0.12f, 0.01f };

        var lods = new LOD[levels];

        for (int lod = 0; lod < levels; lod++)
        {
            float quality = lod == 0 ? 1.0f : 1.0f / Mathf.Pow(2, lod);
            var lodObj = new GameObject($"LOD{lod}");
            lodObj.transform.SetParent(lodParent.transform, false);

            var lodRenderers = new List<Renderer>();

            foreach (var srcRenderer in originalRenderers)
            {
                MeshFilter srcMF = srcRenderer.GetComponent<MeshFilter>();
                SkinnedMeshRenderer srcSMR = srcRenderer as SkinnedMeshRenderer;
                Mesh srcMesh = srcMF != null ? srcMF.sharedMesh : (srcSMR != null ? srcSMR.sharedMesh : null);

                if (srcMesh == null) continue;

                // Create the LOD child object
                var childObj = new GameObject(srcRenderer.gameObject.name);
                childObj.transform.SetParent(lodObj.transform, false);
                childObj.transform.localPosition = srcRenderer.transform.localPosition;
                childObj.transform.localRotation = srcRenderer.transform.localRotation;
                childObj.transform.localScale = srcRenderer.transform.localScale;

                Mesh lodMesh = lod == 0 ? srcMesh : DecimateMesh(srcMesh, quality, baseName, lod, dir);

                if (srcSMR != null)
                {
                    var smr = childObj.AddComponent<SkinnedMeshRenderer>();
                    smr.sharedMesh = lodMesh;
                    smr.sharedMaterials = srcRenderer.sharedMaterials;
                    lodRenderers.Add(smr);
                }
                else
                {
                    var mf = childObj.AddComponent<MeshFilter>();
                    mf.sharedMesh = lodMesh;
                    var mr = childObj.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = srcRenderer.sharedMaterials;
                    lodRenderers.Add(mr);
                }
            }

            float screenPct = lod < screenPercentages.Length ? screenPercentages[lod] : 0.01f;
            lods[lod] = new LOD(screenPct, lodRenderers.ToArray());

            int lodTris = 0;
            foreach (var r in lodRenderers)
            {
                Mesh m = null;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null) m = mf.sharedMesh;
                else if (r is SkinnedMeshRenderer smr) m = smr.sharedMesh;
                if (m != null)
                    for (int si = 0; si < m.subMeshCount; si++)
                        lodTris += (int)m.GetIndexCount(si) / 3;
            }
            Log($"  LOD{lod}: {lodTris:N0} triangles ({quality * 100:F0}% quality, screen ≥{screenPct * 100:F0}%)");
        }

        lodGroup.SetLODs(lods);
        lodGroup.RecalculateBounds();

        // Save as prefab
        var savedPrefab = PrefabUtility.SaveAsPrefabAsset(lodParent, prefabPath);
        DestroyImmediate(lodParent);
        DestroyImmediate(root);

        if (savedPrefab != null)
        {
            Log($"LOD prefab created: {prefabPath} ({levels} levels)");
            statusMessage += $"\nLOD Prefab: {Path.GetFileName(prefabPath)} ({levels} levels)";
        }
    }

    /// <summary>
    /// Creates a decimated copy of a mesh by uniformly removing triangles.
    /// Quality 0.5 keeps ~50% of triangles, 0.25 keeps ~25%, etc.
    /// Strips unreferenced vertices to avoid wasting VRAM on LOD meshes.
    /// Saves the decimated mesh as an asset in the output directory.
    /// </summary>
    private Mesh DecimateMesh(Mesh source, float quality, string baseName, int lodLevel, string dir)
    {
        // --- Phase 1: Collect kept triangles and identify used vertices ---
        var srcVerts = source.vertices;
        var srcNormals = source.normals;
        var srcTangents = source.tangents;
        var srcUV = source.uv;
        var srcUV2 = source.uv2;
        var srcColors = source.colors;
        int srcVertCount = srcVerts.Length;

        // Track which vertices are referenced by kept triangles
        var usedVerts = new HashSet<int>();
        var keptTrisPerSub = new List<List<int>>();

        for (int sub = 0; sub < source.subMeshCount; sub++)
        {
            int[] srcTris = source.GetTriangles(sub);
            int triCount = srcTris.Length / 3;
            int keepCount = Mathf.Max(1, Mathf.RoundToInt(triCount * quality));

            // Uniform stride selection — keeps evenly distributed triangles
            var keptTris = new List<int>();
            float step = (float)triCount / keepCount;
            for (int i = 0; i < keepCount; i++)
            {
                int triIdx = Mathf.Min(Mathf.FloorToInt(i * step), triCount - 1);
                int i0 = srcTris[triIdx * 3];
                int i1 = srcTris[triIdx * 3 + 1];
                int i2 = srcTris[triIdx * 3 + 2];
                keptTris.Add(i0);
                keptTris.Add(i1);
                keptTris.Add(i2);
                usedVerts.Add(i0);
                usedVerts.Add(i1);
                usedVerts.Add(i2);
            }
            keptTrisPerSub.Add(keptTris);
        }

        // --- Phase 2: Build compacted vertex arrays (only used vertices) ---
        // Map old vertex index → new compacted index
        var oldToNew = new int[srcVertCount];
        for (int i = 0; i < srcVertCount; i++) oldToNew[i] = -1;

        int newIdx = 0;
        var newVerts = new Vector3[usedVerts.Count];
        Vector3[] newNormals = srcNormals != null && srcNormals.Length == srcVertCount ? new Vector3[usedVerts.Count] : null;
        Vector4[] newTangents = srcTangents != null && srcTangents.Length == srcVertCount ? new Vector4[usedVerts.Count] : null;
        Vector2[] newUV = srcUV != null && srcUV.Length == srcVertCount ? new Vector2[usedVerts.Count] : null;
        Vector2[] newUV2 = srcUV2 != null && srcUV2.Length == srcVertCount ? new Vector2[usedVerts.Count] : null;
        Color[] newColors = srcColors != null && srcColors.Length == srcVertCount ? new Color[usedVerts.Count] : null;

        // Iterate in order so compacted mesh maintains consistent vertex ordering
        for (int i = 0; i < srcVertCount; i++)
        {
            if (!usedVerts.Contains(i)) continue;
            oldToNew[i] = newIdx;
            newVerts[newIdx] = srcVerts[i];
            if (newNormals != null) newNormals[newIdx] = srcNormals[i];
            if (newTangents != null) newTangents[newIdx] = srcTangents[i];
            if (newUV != null) newUV[newIdx] = srcUV[i];
            if (newUV2 != null) newUV2[newIdx] = srcUV2[i];
            if (newColors != null) newColors[newIdx] = srcColors[i];
            newIdx++;
        }

        // --- Phase 3: Build the decimated mesh ---
        var decimated = new Mesh();
        decimated.name = $"{source.name}_LOD{lodLevel}";
        decimated.vertices = newVerts;
        if (newNormals != null) decimated.normals = newNormals;
        if (newTangents != null) decimated.tangents = newTangents;
        if (newUV != null) decimated.uv = newUV;
        if (newUV2 != null) decimated.uv2 = newUV2;
        if (newColors != null) decimated.colors = newColors;
        decimated.bindposes = source.bindposes;

        // Copy bone weights for skinned meshes (modern API — boneWeights is obsolete in Unity 6)
        var bonesPerVertex = source.GetBonesPerVertex();
        if (bonesPerVertex.Length > 0)
        {
            var allBoneWeights = source.GetAllBoneWeights();
            // Compact bone weights: only include weights for used vertices
            var newBonesPerVertex = new NativeArray<byte>(usedVerts.Count, Unity.Collections.Allocator.Temp);
            var newWeightsList = new List<BoneWeight1>();
            int weightOffset = 0;
            for (int i = 0; i < srcVertCount; i++)
            {
                byte boneCount = bonesPerVertex[i];
                if (usedVerts.Contains(i))
                {
                    newBonesPerVertex[oldToNew[i]] = boneCount;
                    for (int w = 0; w < boneCount; w++)
                        newWeightsList.Add(allBoneWeights[weightOffset + w]);
                }
                weightOffset += boneCount;
            }
            var newWeights = new NativeArray<BoneWeight1>(newWeightsList.Count, Unity.Collections.Allocator.Temp);
            for (int w = 0; w < newWeightsList.Count; w++)
                newWeights[w] = newWeightsList[w];
            decimated.SetBoneWeights(newBonesPerVertex, newWeights);
            newBonesPerVertex.Dispose();
            newWeights.Dispose();
        }

        // Remap triangle indices to compacted vertex array
        decimated.subMeshCount = source.subMeshCount;
        for (int sub = 0; sub < source.subMeshCount; sub++)
        {
            var tris = keptTrisPerSub[sub];
            for (int t = 0; t < tris.Count; t++)
                tris[t] = oldToNew[tris[t]];
            decimated.SetTriangles(tris, sub);
        }

        decimated.RecalculateBounds();

        // Save decimated mesh as asset
        string meshAssetPath = dir + "/" + baseName + $"_LOD{lodLevel}_mesh.asset";
        AssetDatabase.CreateAsset(decimated, meshAssetPath);
        return AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);
    }

    // ================================================================
    //  ANIMATION EXTRACTION
    // ================================================================

    /// <summary>
    /// Extracts animation clips from the exported FBX and saves them as
    /// standalone .anim assets alongside it. Scans FBX sub-assets for
    /// embedded AnimationClips (the FBX exporter preserves animations
    /// from the GLB source). Uses CopySerialized to duplicate clips.
    /// </summary>
    private int ExtractAnimations(GltfImport gltfImport, string fbxAssetPath, string baseName)
    {
        // Scan the FBX for embedded animation clips
        var subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxAssetPath);
        var sourceClips = new List<AnimationClip>();
        foreach (var sub in subAssets)
        {
            if (sub is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                sourceClips.Add(clip);
        }

        if (sourceClips.Count == 0)
        {
            // Also check GLTFast animation count for logging
            int gltfAnimCount = 0;
            try { gltfAnimCount = gltfImport?.GetSourceRoot()?.Animations?.Count ?? 0; } catch { }
            if (gltfAnimCount > 0)
                Log($"GLB reports {gltfAnimCount} animation(s), but none survived FBX export — animations may use unsupported features");
            else
                LogVerbose("No animations found in GLB or FBX");
            return 0;
        }

        string dir = Path.GetDirectoryName(fbxAssetPath).Replace('\\', '/');
        int saved = 0;

        foreach (var sourceClip in sourceClips)
        {
            string clipName = sourceClip.name;
            if (string.IsNullOrEmpty(clipName))
                clipName = $"Anim_{saved}";

            string safeClipName = SanitizeFilename(clipName);
            string animPath = $"{dir}/{baseName}@{safeClipName}.anim";

            // Avoid overwrite
            if (AssetDatabase.LoadAssetAtPath<Object>(animPath) != null)
            {
                int ai = 1;
                while (AssetDatabase.LoadAssetAtPath<Object>($"{dir}/{baseName}@{safeClipName}_{ai}.anim") != null) ai++;
                animPath = $"{dir}/{baseName}@{safeClipName}_{ai}.anim";
            }

            var newClip = new AnimationClip();
            newClip.name = safeClipName;
            EditorUtility.CopySerialized(sourceClip, newClip);
            newClip.name = safeClipName; // reassign after CopySerialized wipes it
            AssetDatabase.CreateAsset(newClip, animPath);
            saved++;
            Log($"  Animation extracted: {safeClipName} ({sourceClip.length:F2}s, {sourceClip.frameRate}fps)");
        }

        if (saved > 0)
        {
            AssetDatabase.SaveAssets();
            Log($"Extracted {saved} animation clip(s)");
        }

        return saved;
    }

    // ================================================================
    //  MESH OPTIMIZATION
    // ================================================================

    /// <summary>
    /// Runs MeshUtility.Optimize() on all meshes in the imported FBX.
    /// Reorders vertices and triangles for better GPU vertex cache performance.
    /// Zero visual change, free performance improvement.
    /// </summary>
    private int OptimizeMeshes(string fbxAssetPath)
    {
        var subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxAssetPath);
        int count = 0;

        foreach (var sub in subAssets)
        {
            if (sub is Mesh mesh)
            {
                UnityEditor.MeshUtility.Optimize(mesh);
                count++;
            }
        }

        if (count > 0)
            AssetDatabase.SaveAssets();

        return count;
    }

    // ================================================================
    //  PREVIEW THUMBNAIL
    // ================================================================

    /// <summary>
    /// Generates a preview thumbnail of the GLB file by loading it,
    /// instantiating the model, and rendering it with PreviewRenderUtility.
    /// Called asynchronously via EditorApplication.delayCall.
    /// </summary>
    private async void GeneratePreviewThumbnail()
    {
        if (string.IsNullOrEmpty(inputPath) || !File.Exists(inputPath))
            return;

        string targetPath = inputPath; // capture for async

        // Clean up old preview
        if (previewTexture != null)
        {
            DestroyImmediate(previewTexture);
            previewTexture = null;
        }

        GameObject previewRoot = null;
        GltfImport previewGltf = null;
        PreviewRenderUtility previewUtil = null;
        bool previewOpen = false;

        try
        {
            // Load GLB
            var deferAgent = new UninterruptedDeferAgent();
            previewGltf = new GltfImport(deferAgent: deferAgent);
            string fileUri = new System.Uri(targetPath).AbsoluteUri;
            bool success = await previewGltf.Load(fileUri);
            if (!success) return;

            // Check if the input path changed while loading
            if (inputPath != targetPath) return;

            // Instantiate
            previewRoot = new GameObject("__PreviewRoot__");
            previewRoot.hideFlags = HideFlags.HideAndDontSave;
            var instantiator = new GameObjectInstantiator(previewGltf, previewRoot.transform);
            success = await previewGltf.InstantiateMainSceneAsync(instantiator);
            if (!success) { DestroyImmediate(previewRoot); return; }
            if (inputPath != targetPath) { DestroyImmediate(previewRoot); return; }

            // Compute bounds of the model
            Bounds bounds = new Bounds(previewRoot.transform.position, Vector3.zero);
            foreach (var renderer in previewRoot.GetComponentsInChildren<Renderer>())
                bounds.Encapsulate(renderer.bounds);

            // Set up PreviewRenderUtility
            int previewSize = 256;
            previewUtil = new PreviewRenderUtility();
            previewUtil.camera.fieldOfView = 30f;
            previewUtil.camera.nearClipPlane = 0.01f;
            previewUtil.camera.farClipPlane = bounds.size.magnitude * 10f;
            previewUtil.camera.clearFlags = CameraClearFlags.SolidColor;
            previewUtil.camera.backgroundColor = new Color(0.15f, 0.15f, 0.15f, 1f);

            // Position camera to frame the model
            float maxDim = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (maxDim < 0.001f) maxDim = 1f; // fallback for empty or tiny models
            float dist = maxDim / (2f * Mathf.Tan(previewUtil.camera.fieldOfView * 0.5f * Mathf.Deg2Rad));
            previewUtil.camera.transform.position = bounds.center + new Vector3(0.3f, 0.3f, 1f).normalized * dist * 1.2f;
            previewUtil.camera.transform.LookAt(bounds.center);

            // Add lights
            previewUtil.lights[0].intensity = 1.0f;
            previewUtil.lights[0].transform.rotation = Quaternion.Euler(30f, 30f, 0f);

            // Move preview objects into the preview scene
            previewUtil.AddSingleGO(previewRoot);

            // Render — previewOpen flag lets the finally block know if
            // BeginPreview was called but EndStaticPreview was never reached.
            previewUtil.BeginPreview(new Rect(0, 0, previewSize, previewSize), GUIStyle.none);
            previewOpen = true;
            previewUtil.camera.Render();
            var previewTex = previewUtil.EndStaticPreview();
            previewOpen = false; // EndStaticPreview closes the preview context

            if (previewTex != null)
            {
                previewTexture = previewTex;
            }

            Repaint();
        }
        catch (System.Exception ex)
        {
            LogVerbose($"Preview generation failed: {ex.Message}");
        }
        finally
        {
            if (previewRoot != null)
                DestroyImmediate(previewRoot);
            if (previewUtil != null)
            {
                // If an exception occurred between BeginPreview and EndStaticPreview,
                // the preview context is still open — close it before Cleanup.
                if (previewOpen)
                {
                    try { previewUtil.EndPreview(); } catch { /* safety fallback */ }
                }
                previewUtil.Cleanup();
            }
            previewGltf?.Dispose();
        }
    }

    // ================================================================
    //  TEXTURE UTILITIES
    // ================================================================

    /// <summary>
    /// Saves a Texture2D to a file. Handles read-protected GPU textures
    /// by blitting to a temporary RenderTexture first.
    /// Uses linear color space for the blit to avoid gamma correction mangling
    /// non-sRGB textures (normal maps, metallic maps, etc.).
    /// Supports PNG (0), TGA (1), EXR (2), and JPEG (3) output formats.
    /// </summary>
    private bool SaveTexture2D(Texture2D source, string path, int maxSize = 0, int format = 0)
    {
        Texture2D readable = null;
        RenderTexture rt = null;

        try
        {
            // Determine output dimensions (resize if needed)
            int outW = source.width;
            int outH = source.height;
            bool needsResize = maxSize > 0 && (outW > maxSize || outH > maxSize);
            if (needsResize)
            {
                float aspect = (float)outW / outH;
                if (outW >= outH) { outW = maxSize; outH = Mathf.Max(1, Mathf.RoundToInt(maxSize / aspect)); }
                else { outH = maxSize; outW = Mathf.Max(1, Mathf.RoundToInt(maxSize * aspect)); }
            }

            // Always blit through RenderTexture — handles both GPU-only textures and resizing
            bool needsBlit = !source.isReadable || needsResize;
            if (needsBlit)
            {
                // Use Linear readwrite to prevent gamma correction on non-sRGB data
                // (normal maps, metallic/roughness, occlusion). sRGB textures (albedo)
                // are unaffected because the blit reads and writes raw data either way.
                // Use ARGBFloat for EXR to preserve HDR data; ARGB32 for PNG/TGA.
                RenderTextureFormat rtFormat = format == 2 ? RenderTextureFormat.ARGBFloat : RenderTextureFormat.ARGB32;
                rt = RenderTexture.GetTemporary(
                    outW, outH, 0, rtFormat,
                    RenderTextureReadWrite.Linear);
                Graphics.Blit(source, rt);

                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;

                // Use RGBAFloat for EXR to preserve HDR data; RGBA32 for PNG/TGA
                TextureFormat readFormat = format == 2 ? TextureFormat.RGBAFloat : TextureFormat.RGBA32;
                readable = new Texture2D(outW, outH, readFormat, false, true);
                readable.ReadPixels(new Rect(0, 0, outW, outH), 0, 0);
                readable.Apply();

                RenderTexture.active = prev;
            }
            else
            {
                readable = source;
            }

            byte[] texData;
            switch (format)
            {
                case 1: // TGA
                    texData = readable.EncodeToTGA();
                    break;
                case 2: // EXR
                    texData = readable.EncodeToEXR(Texture2D.EXRFlags.CompressZIP);
                    break;
                case 3: // JPEG (quality 92 — high quality, good compression)
                    texData = readable.EncodeToJPG(92);
                    break;
                default: // PNG
                    texData = readable.EncodeToPNG();
                    break;
            }
            if (texData == null || texData.Length == 0)
                return false;

            File.WriteAllBytes(path, texData);

            if (needsResize)
                LogVerbose($"  Resized texture {source.name}: {source.width}x{source.height} → {outW}x{outH}");

            return true;
        }
        catch (System.Exception ex)
        {
            Log($"  Warning: Could not save texture {source.name}: {ex.Message}");
            return false;
        }
        finally
        {
            if (readable != null && readable != source)
                DestroyImmediate(readable);
            if (rt != null)
                RenderTexture.ReleaseTemporary(rt);
        }
    }

    // === Texture naming helpers ===

    private static string GetCleanTextureSuffix(string shaderPropertyName)
    {
        if (IsAlbedoProperty(shaderPropertyName)) return "BaseMap";
        if (IsNormalProperty(shaderPropertyName)) return "Normal";
        if (IsMetallicProperty(shaderPropertyName)) return "Metallic";
        if (IsOcclusionProperty(shaderPropertyName)) return "Occlusion";
        if (IsEmissionProperty(shaderPropertyName)) return "Emission";
        if (IsHeightProperty(shaderPropertyName)) return "Height";
        if (IsDetailProperty(shaderPropertyName)) return "Detail";

        string clean = shaderPropertyName.TrimStart('_');
        return string.IsNullOrEmpty(clean) ? "Texture" : clean;
    }

    // === Texture property identification helpers ===
    // Use OrdinalIgnoreCase to avoid allocating lowercase string copies.

    private static bool ContainsCI(string source, string value)
        => source.IndexOf(value, System.StringComparison.OrdinalIgnoreCase) >= 0;

    private static bool IsAlbedoProperty(string p)
        => ContainsCI(p, "basecolor") || ContainsCI(p, "basemap") || ContainsCI(p, "maintex") || ContainsCI(p, "albedo");

    private static bool IsNormalProperty(string p)
        => ContainsCI(p, "normal") || ContainsCI(p, "bump");

    private static bool IsMetallicProperty(string p)
        => ContainsCI(p, "metallic") || ContainsCI(p, "roughness");

    private static bool IsOcclusionProperty(string p)
        => ContainsCI(p, "occlusion") || ContainsCI(p, "ao");

    private static bool IsEmissionProperty(string p)
        => ContainsCI(p, "emiss");

    private static bool IsHeightProperty(string p)
        => ContainsCI(p, "height") || ContainsCI(p, "parallax") || ContainsCI(p, "displacement");

    private static bool IsDetailProperty(string p)
        => ContainsCI(p, "detail");

    private static string SanitizeFilename(string name)
    {
        foreach (char c in InvalidFileNameChars)
            name = name.Replace(c, '_');
        return name;
    }

    private static string FormatDuration(double seconds)
    {
        if (seconds < 1.0) return $"{seconds * 1000:F0}ms";
        if (seconds < 60.0) return $"{seconds:F1}s";
        int mins = (int)(seconds / 60);
        double secs = seconds - mins * 60;
        return $"{mins}m {secs:F1}s";
    }

    private static string FormatFileSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024f:F1} KB";
        return $"{bytes / (1024f * 1024f):F2} MB";
    }

    private void Log(string message)
    {
        log.Add(message);
        logScrollPos.y = float.MaxValue; // auto-scroll to latest entry
        string prefix = conversionMode == 1 ? "[FBX\u2192GLB] " : "[GLB\u2192FBX] ";
        Debug.Log(prefix + message);
        Repaint();
    }

    /// <summary>
    /// Logs a message only when verbose logging is enabled.
    /// Used for detailed material-matching diagnostics.
    /// </summary>
    private void LogVerbose(string message)
    {
        if (!verboseLog) return;
        log.Add(message);
        logScrollPos.y = float.MaxValue; // auto-scroll to latest entry
        string prefix = conversionMode == 1 ? "[FBX\u2192GLB] " : "[GLB\u2192FBX] ";
        Debug.Log(prefix + message);
        Repaint();
    }

    // ================================================================
    //  HISTORY
    // ================================================================

    private void LoadHistory()
    {
        conversionHistory.Clear();
        string json = EditorPrefs.GetString(HISTORY_PREF_KEY, "");
        if (!string.IsNullOrEmpty(json))
        {
            // Pipe-delimited storage (pipes chosen to avoid conflicts with path separators)
            string[] entries = json.Split('|');
            foreach (string entry in entries)
            {
                if (!string.IsNullOrEmpty(entry))
                    conversionHistory.Add(entry);
            }
        }
    }

    private void SaveHistory()
    {
        string json = string.Join("|", conversionHistory);
        EditorPrefs.SetString(HISTORY_PREF_KEY, json);
    }

    private void AddToHistory(string assetPath)
    {
        // Remove duplicate if already in history
        conversionHistory.Remove(assetPath);
        conversionHistory.Add(assetPath);
        // Trim to max
        while (conversionHistory.Count > MAX_HISTORY)
            conversionHistory.RemoveAt(0);
        SaveHistory();
    }
}

} // namespace CodyTools.GLBFBXConverter
#endif
