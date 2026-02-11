// GLB ↔ FBX Converter — Dependency Setup v1.7
// Copyright (c) 2025 Cody. All rights reserved.
// Licensed under the MIT License. See LICENSE.md in the package root for details.

#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace CodyTools.GLBFBXConverter
{

/// <summary>
/// Dependency checker and setup wizard for the GLB to FBX Converter.
/// Detects whether required packages (GLTFast, FBX Exporter) are installed,
/// prompts the user to install them if missing, and manages scripting defines.
///
/// Required packages:
///   - com.unity.cloud.gltfast  (GLTFast — loads .glb/.gltf files)
///   - com.unity.formats.fbx    (FBX Exporter — exports .fbx files)
/// </summary>
[InitializeOnLoad]
public class GLBtoFBXSetup : EditorWindow
{
    // Package identifiers
    private const string GLTFAST_PACKAGE = "com.unity.cloud.gltfast";
    private const string FBX_PACKAGE = "com.unity.formats.fbx";

    // Git repository URLs (for manual installation)
    private const string GLTFAST_GIT_URL = "https://github.com/Unity-Technologies/com.unity.cloud.gltfast.git";
    private const string FBX_GIT_URL = "https://github.com/Unity-Technologies/com.unity.formats.fbx.git";

    // Scripting define symbols
    private const string GLTFAST_DEFINE = "HAS_GLTFAST";
    private const string FBX_DEFINE = "HAS_FBX_EXPORTER";

    // Installation state
    private static AddRequest currentAddRequest;
    public static string InstallingPackage { get; private set; } = "";
    private static System.Collections.Generic.Queue<string> installQueue = new System.Collections.Generic.Queue<string>();

    // Cached manifest state — avoids reading manifest.json from disk every OnGUI frame
    private static bool s_cachedHasGltfast;
    private static bool s_cachedHasFbx;
    private static double s_manifestCacheTime;
    private const double MANIFEST_CACHE_DURATION = 2.0; // seconds

    // UI state
    private string statusMessage = "";

    // Cached GUIStyles
    private static GUIStyle s_iconInstalledStyle;
    private static GUIStyle s_iconMissingStyle;
    private static GUIStyle s_defineInstalledStyle;
    private static GUIStyle s_defineMissingStyle;

    private static GUIStyle IconInstalledStyle => s_iconInstalledStyle ??= new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = new Color(0.2f, 0.8f, 0.2f) }, fontSize = 16 };
    private static GUIStyle IconMissingStyle => s_iconMissingStyle ??= new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = new Color(0.9f, 0.2f, 0.2f) }, fontSize = 16 };
    private static GUIStyle DefineInstalledStyle => s_defineInstalledStyle ??= new GUIStyle(EditorStyles.label) { normal = { textColor = new Color(0.2f, 0.8f, 0.2f) } };
    private static GUIStyle DefineMissingStyle => s_defineMissingStyle ??= new GUIStyle(EditorStyles.label) { normal = { textColor = new Color(0.9f, 0.2f, 0.2f) } };

    // Static constructor — runs on domain reload (compile, play mode, etc.)
    static GLBtoFBXSetup()
    {
        // Delay check slightly so Unity is fully initialized
        EditorApplication.delayCall += () =>
        {
            RefreshManifestCache();
            CheckPackagesAndDefines();
        };
    }

    /// <summary>
    /// Menu item entry point. Opens the converter if ready, or the setup wizard if not.
    /// </summary>
    [MenuItem("Tools/GLB \u2194 FBX Converter")]
    public static void OpenConverter()
    {
        // Check packages synchronously via manifest.json (fast)
        bool hasGltfast = IsPackageInManifest(GLTFAST_PACKAGE);
        bool hasFbx = IsPackageInManifest(FBX_PACKAGE);

        if (hasGltfast && hasFbx && HasDefine(GLTFAST_DEFINE) && HasDefine(FBX_DEFINE))
        {
            // Both packages installed and defines set — open the converter
            // Use reflection to avoid compile dependency
            var converterType = System.Type.GetType("CodyTools.GLBFBXConverter.GLBtoFBXConverter, CodyTools.GLBFBXConverter.Editor");
            if (converterType == null)
                converterType = System.Type.GetType("CodyTools.GLBFBXConverter.GLBtoFBXConverter");

            if (converterType != null)
            {
                EditorWindow.GetWindow(converterType, false, "GLB \u2194 FBX Converter");
            }
            else
            {
                // Defines might have just been added — need recompile
                Debug.Log("[GLB→FBX Setup] Packages detected. Triggering recompile...");
                AssetDatabase.Refresh();
                EditorUtility.DisplayDialog("GLB \u2194 FBX Converter",
                    "Required packages are installed! Unity is recompiling.\n\n" +
                    "Please try opening the converter again after the compile finishes.",
                    "OK");
            }
        }
        else
        {
            // Missing packages — show setup wizard
            var window = GetWindow<GLBtoFBXSetup>("GLB \u2194 FBX Setup");
            window.minSize = new Vector2(500, 480);
        }
    }

    // === PACKAGE DETECTION ===

    /// <summary>
    /// Checks manifest.json directly for a package (fast, synchronous).
    /// Use this for one-off checks (e.g. button clicks, install callbacks).
    /// For per-frame OnGUI checks, use IsPackageInstalledCached instead.
    /// </summary>
    public static bool IsPackageInManifest(string packageId)
    {
        string manifestPath = Path.Combine(Application.dataPath, "..", "Packages", "manifest.json");
        if (!File.Exists(manifestPath)) return false;

        string content = File.ReadAllText(manifestPath);
        return content.Contains($"\"{packageId}\"");
    }

    /// <summary>
    /// Refreshes the cached manifest state. Called after installs and on domain reload.
    /// </summary>
    public static void RefreshManifestCache()
    {
        s_cachedHasGltfast = IsPackageInManifest(GLTFAST_PACKAGE);
        s_cachedHasFbx = IsPackageInManifest(FBX_PACKAGE);
        s_manifestCacheTime = EditorApplication.timeSinceStartup;
    }

    /// <summary>
    /// Returns cached package status. Only reads disk every MANIFEST_CACHE_DURATION seconds.
    /// Safe to call every OnGUI frame without performance penalty.
    /// </summary>
    public static bool IsPackageInstalledCached(string packageId)
    {
        if (EditorApplication.timeSinceStartup - s_manifestCacheTime > MANIFEST_CACHE_DURATION)
            RefreshManifestCache();

        if (packageId == GLTFAST_PACKAGE) return s_cachedHasGltfast;
        if (packageId == FBX_PACKAGE) return s_cachedHasFbx;

        // Fallback for unknown packages (shouldn't happen in normal use)
        return IsPackageInManifest(packageId);
    }

    /// <summary>
    /// Gets the current NamedBuildTarget based on the selected build target group.
    /// </summary>
    private static NamedBuildTarget GetCurrentNamedBuildTarget()
    {
        var targetGroup = EditorUserBuildSettings.selectedBuildTargetGroup;
        if (targetGroup == BuildTargetGroup.Unknown)
            targetGroup = BuildTargetGroup.Standalone;

        return NamedBuildTarget.FromBuildTargetGroup(targetGroup);
    }

    /// <summary>
    /// Checks if a scripting define symbol is set for the current build target.
    /// </summary>
    private static bool HasDefine(string define)
    {
        var namedTarget = GetCurrentNamedBuildTarget();
        string defines = PlayerSettings.GetScriptingDefineSymbols(namedTarget);
        return defines.Split(';').Contains(define);
    }

    /// <summary>
    /// Adds a scripting define symbol if not already present.
    /// </summary>
    private static void AddDefine(string define)
    {
        var namedTarget = GetCurrentNamedBuildTarget();
        string defines = PlayerSettings.GetScriptingDefineSymbols(namedTarget);
        var defineList = defines.Split(';').Where(d => !string.IsNullOrEmpty(d)).ToList();

        if (!defineList.Contains(define))
        {
            defineList.Add(define);
            PlayerSettings.SetScriptingDefineSymbols(namedTarget, string.Join(";", defineList));
            Debug.Log($"[GLB→FBX Setup] Added scripting define: {define}");
        }
    }

    /// <summary>
    /// Removes a scripting define symbol.
    /// </summary>
    private static void RemoveDefine(string define)
    {
        var namedTarget = GetCurrentNamedBuildTarget();
        string defines = PlayerSettings.GetScriptingDefineSymbols(namedTarget);
        var defineList = defines.Split(';').Where(d => !string.IsNullOrEmpty(d) && d != define).ToList();
        PlayerSettings.SetScriptingDefineSymbols(namedTarget, string.Join(";", defineList));
    }

    /// <summary>
    /// Checks installed packages and syncs scripting defines.
    /// Called on domain reload via [InitializeOnLoad].
    /// </summary>
    private static void CheckPackagesAndDefines()
    {
        bool hasGltfast = IsPackageInManifest(GLTFAST_PACKAGE);
        bool hasFbx = IsPackageInManifest(FBX_PACKAGE);

        // Sync defines with actual package state
        bool definesChanged = false;

        if (hasGltfast && !HasDefine(GLTFAST_DEFINE))
        {
            AddDefine(GLTFAST_DEFINE);
            definesChanged = true;
        }
        else if (!hasGltfast && HasDefine(GLTFAST_DEFINE))
        {
            RemoveDefine(GLTFAST_DEFINE);
            definesChanged = true;
        }

        if (hasFbx && !HasDefine(FBX_DEFINE))
        {
            AddDefine(FBX_DEFINE);
            definesChanged = true;
        }
        else if (!hasFbx && HasDefine(FBX_DEFINE))
        {
            RemoveDefine(FBX_DEFINE);
            definesChanged = true;
        }

        if (definesChanged)
        {
            Debug.Log("[GLB→FBX Setup] Scripting defines updated. Unity will recompile.");
        }
    }

    // === PACKAGE INSTALLATION ===

    public static void InstallPackage(string packageId)
    {
        InstallingPackage = packageId;
        currentAddRequest = Client.Add(packageId);
        EditorApplication.update += OnInstallProgress;
    }

    private static void OnInstallProgress()
    {
        if (currentAddRequest == null || !currentAddRequest.IsCompleted)
            return;

        EditorApplication.update -= OnInstallProgress;

        if (currentAddRequest.Status == StatusCode.Success)
        {
            Debug.Log($"[GLB→FBX Setup] Successfully installed: {currentAddRequest.Result.displayName} v{currentAddRequest.Result.version}");

            // Invalidate cache immediately so UI reflects the change
            RefreshManifestCache();

            // Re-check and update defines
            CheckPackagesAndDefines();
        }
        else
        {
            Debug.LogError($"[GLB→FBX Setup] Failed to install {InstallingPackage}: {currentAddRequest.Error?.message}");
        }

        InstallingPackage = "";
        currentAddRequest = null;

        // Install next queued package if any
        InstallNextInQueue();
    }

    private static void InstallNextInQueue()
    {
        if (installQueue.Count == 0 || !string.IsNullOrEmpty(InstallingPackage))
            return;

        string nextPackage = installQueue.Dequeue();
        // Skip if already installed by the time we get to it
        if (IsPackageInManifest(nextPackage))
        {
            InstallNextInQueue();
            return;
        }
        InstallPackage(nextPackage);
    }

    // === EDITOR WINDOW GUI ===

    private void OnGUI()
    {
        // Refresh package state (cached — avoids reading manifest.json every frame)
        bool hasGltfast = IsPackageInstalledCached(GLTFAST_PACKAGE);
        bool hasFbx = IsPackageInstalledCached(FBX_PACKAGE);
        bool allReady = hasGltfast && hasFbx;
        bool isInstalling = !string.IsNullOrEmpty(InstallingPackage);

        GUILayout.Space(10);
        EditorGUILayout.LabelField("GLB \u2194 FBX Converter \u2014 Setup", EditorStyles.boldLabel);
        GUILayout.Space(5);

        if (allReady)
        {
            EditorGUILayout.HelpBox(
                "All required packages are installed!\n\n" +
                "If the converter doesn't open, Unity may need to recompile.\n" +
                "Click the button below to open the converter.",
                MessageType.Info);
        }
        else
        {
            EditorGUILayout.HelpBox(
                "The GLB \u2194 FBX Converter requires the following Unity packages.\n" +
                "Click \"Install\" to add any missing packages automatically.",
                MessageType.Warning);
        }

        GUILayout.Space(15);

        // --- GLTFast ---
        DrawPackageRow(
            "GLTFast (glTF/GLB Loader)",
            GLTFAST_PACKAGE,
            "Loads .glb and .gltf 3D model files",
            GLTFAST_GIT_URL,
            hasGltfast,
            isInstalling
        );

        GUILayout.Space(10);

        // --- FBX Exporter ---
        DrawPackageRow(
            "FBX Exporter",
            FBX_PACKAGE,
            "Exports GameObjects to .fbx format",
            FBX_GIT_URL,
            hasFbx,
            isInstalling
        );

        GUILayout.Space(20);

        // --- Install All button ---
        if (!allReady)
        {
            EditorGUI.BeginDisabledGroup(isInstalling);
            if (GUILayout.Button("Install All Missing Packages", GUILayout.Height(35)))
            {
                // Clear queue first to prevent duplicates if button is clicked rapidly
                installQueue.Clear();
                if (!hasGltfast)
                    installQueue.Enqueue(GLTFAST_PACKAGE);
                if (!hasFbx)
                    installQueue.Enqueue(FBX_PACKAGE);
                InstallNextInQueue();
            }
            EditorGUI.EndDisabledGroup();

            if (isInstalling)
            {
                GUILayout.Space(5);
                EditorGUILayout.HelpBox(
                    $"Installing {InstallingPackage}...\nPlease wait.",
                    MessageType.None);
            }
        }
        else
        {
            // Both installed — show Open Converter button
            GUILayout.Space(5);
            if (GUILayout.Button("Open GLB \u2194 FBX Converter", GUILayout.Height(35)))
            {
                // Ensure defines are set
                CheckPackagesAndDefines();

                // Try opening converter
                var converterType = System.Type.GetType("CodyTools.GLBFBXConverter.GLBtoFBXConverter, CodyTools.GLBFBXConverter.Editor");
                if (converterType == null)
                    converterType = System.Type.GetType("CodyTools.GLBFBXConverter.GLBtoFBXConverter");

                if (converterType != null)
                {
                    EditorWindow.GetWindow(converterType, false, "GLB \u2194 FBX Converter");
                    Close();
                }
                else
                {
                    EditorUtility.DisplayDialog("Recompile Required",
                        "Unity needs to recompile scripts after adding the packages.\n\n" +
                        "Please wait for the compile to finish, then try again via:\n" +
                        "Tools \u2192 GLB \u2194 FBX Converter",
                        "OK");
                }
            }
        }

        GUILayout.Space(15);

        // --- Scripting Defines Status ---
        EditorGUILayout.LabelField("Scripting Defines", EditorStyles.boldLabel);
        DrawDefineRow(GLTFAST_DEFINE, HasDefine(GLTFAST_DEFINE));
        DrawDefineRow(FBX_DEFINE, HasDefine(FBX_DEFINE));

        GUILayout.Space(10);

        if (GUILayout.Button("Refresh Status", GUILayout.Width(120)))
        {
            CheckPackagesAndDefines();
            Repaint();
        }

        // --- Status message (copy confirmation, etc.) ---
        if (!string.IsNullOrEmpty(statusMessage))
        {
            GUILayout.Space(5);
            EditorGUILayout.HelpBox(statusMessage, MessageType.None);
        }

        // --- Manual install help ---
        if (!allReady)
        {
            GUILayout.Space(10);
            EditorGUILayout.LabelField("Manual Installation", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "If automatic install fails, you can install packages manually:\n\n" +
                "1. Copy the Git URL using the Copy button above\n" +
                "2. Open Window \u2192 Package Manager\n" +
                "3. Click the + button \u2192 \"Add package from git URL...\"\n" +
                "4. Paste the URL and click Add",
                MessageType.Info);
        }
    }

    private void DrawPackageRow(string displayName, string packageId, string description, string gitUrl, bool installed, bool isInstalling)
    {
        EditorGUILayout.BeginVertical("box");

        // --- Top row: icon, info, install button ---
        EditorGUILayout.BeginHorizontal();

        // Status icon
        GUILayout.Label(installed ? "\u2714" : "\u2718",
            installed ? IconInstalledStyle : IconMissingStyle, GUILayout.Width(20));

        // Package info
        EditorGUILayout.BeginVertical();
        EditorGUILayout.LabelField(displayName, EditorStyles.boldLabel);
        EditorGUILayout.LabelField(description, EditorStyles.miniLabel);
        EditorGUILayout.LabelField(packageId, EditorStyles.miniLabel);
        EditorGUILayout.EndVertical();

        // Install button (only if not installed)
        if (!installed)
        {
            EditorGUI.BeginDisabledGroup(isInstalling);
            if (GUILayout.Button("Install", GUILayout.Width(70), GUILayout.Height(40)))
            {
                InstallPackage(packageId);
            }
            EditorGUI.EndDisabledGroup();
        }
        else
        {
            GUILayout.Label("Installed", EditorStyles.centeredGreyMiniLabel, GUILayout.Width(70));
        }

        EditorGUILayout.EndHorizontal();

        // --- Git URL row ---
        GUILayout.Space(2);
        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(24); // indent to align with text above

        EditorGUILayout.LabelField("Git:", GUILayout.Width(25));

        // Selectable text field so users can manually select/copy
        EditorGUILayout.SelectableLabel(gitUrl, EditorStyles.miniTextField, GUILayout.Height(16));

        // Copy button
        if (GUILayout.Button("Copy", GUILayout.Width(45), GUILayout.Height(16)))
        {
            EditorGUIUtility.systemCopyBuffer = gitUrl;
            Debug.Log($"[GLB→FBX Setup] Copied to clipboard: {gitUrl}");
            statusMessage = $"Copied: {gitUrl}";
        }

        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private void DrawDefineRow(string define, bool isSet)
    {
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label(isSet ? "\u2714" : "\u2718",
            isSet ? DefineInstalledStyle : DefineMissingStyle, GUILayout.Width(20));
        EditorGUILayout.LabelField(define, EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();
    }

    // Repaint while installing
    private void Update()
    {
        if (!string.IsNullOrEmpty(InstallingPackage))
            Repaint();
    }
}

} // namespace CodyTools.GLBFBXConverter
#endif
