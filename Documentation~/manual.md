# GLB ↔ FBX Converter — User Manual

## Table of Contents

1. [Overview](#overview)
2. [Installation](#installation)
3. [Getting Started](#getting-started)
4. [GLB to FBX Conversion](#glb-to-fbx-conversion)
5. [FBX to GLB Conversion](#fbx-to-glb-conversion)
6. [Batch Processing](#batch-processing)
7. [Texture Options](#texture-options)
8. [Material Presets](#material-presets)
9. [LOD Generation](#lod-generation)
10. [Animation Extraction](#animation-extraction)
11. [Prefab Creation](#prefab-creation)
12. [Conversion History](#conversion-history)
13. [Dependency Management](#dependency-management)
14. [Architecture Overview](#architecture-overview)
15. [Troubleshooting](#troubleshooting)

---

## Overview

The GLB ↔ FBX Converter is a Unity Editor tool that provides bidirectional conversion between GLB/glTF and FBX 3D model formats. It is designed for game developers and 3D artists who need to bring web-standard 3D models (GLB/glTF) into Unity's preferred FBX pipeline, or export Unity FBX assets back to the GLB format.

### Key Capabilities

- **Format conversion**: GLB/glTF → FBX and FBX → GLB
- **Texture management**: Extract, convert, resize embedded textures
- **Material fidelity**: Preserve PBR material properties across format conversion
- **Batch workflow**: Process entire folders with drag-and-drop
- **Model enhancement**: LOD generation, mesh optimization, animation extraction
- **Asset pipeline**: Prefab creation with AnimatorController

---

## Installation

### Package Manager (Git URL)

1. Open **Window > Package Manager** in Unity
2. Click **+** → **Add package from git URL...**
3. Enter the repository URL with the package path
4. Click **Add** — Unity downloads and imports the package

### Manual Installation

1. Copy the `com.codytools.glb-fbx-converter` folder into `YourProject/Packages/`
2. Unity automatically detects the package on next import

### Automatic Dependency Setup

When the package loads for the first time, **GLBtoFBXSetup** runs automatically:

1. It checks whether `com.unity.cloud.gltfast` and `com.unity.formats.fbx` are installed
2. If either is missing, the **Setup Wizard** window opens
3. Click the install buttons to add the missing packages
4. Once both are installed, scripting defines (`HAS_GLTFAST`, `HAS_FBX_EXPORTER`) are configured
5. The main converter window becomes available

---

## Getting Started

### Opening the Converter

Go to **Tools > GLB ↔ FBX Converter** in the Unity menu bar.

The window has several sections:

- **Toolbar**: Switch between GLB → FBX and FBX → GLB modes
- **Import Section**: File selection with browse button and drag-and-drop
- **Export Section**: Output name and folder configuration
- **Options**: Conversion settings (textures, materials, LODs, etc.)
- **Convert Button**: Starts the conversion
- **Log**: Real-time conversion output
- **History**: Recent conversions with quick re-convert

### Basic Workflow

1. Select or drag a 3D model file
2. Verify the export name and output folder
3. (Optional) Expand Options to configure settings
4. Click Convert
5. Find your converted assets in the output folder

---

## GLB to FBX Conversion

This is the primary workflow — converting web-standard GLB/glTF models into Unity-native FBX files.

### What Gets Converted

| Source (GLB/glTF) | Output (FBX + Assets) |
|---|---|
| Mesh geometry | FBX mesh data |
| Materials | Unity material assets (.mat) |
| Embedded textures | Individual image files |
| Skeleton/bones | FBX bone hierarchy |
| Blend shapes | FBX blend shapes |
| Animations | .anim clip files (optional) |

### Conversion Steps (Internal)

1. **Load GLB** — GLTFast parses the file and instantiates the scene
2. **Extract textures** — Each embedded texture is saved as a file in the chosen format
3. **Capture material properties** — PBR values (metallic, smoothness, emission, etc.) are recorded
4. **Export FBX** — Unity's FBX Exporter writes the mesh and hierarchy
5. **Reimport and configure** — FBX is reimported, materials are externalized
6. **Apply materials** — Textures are assigned and properties restored via 6-tier name matching
7. **Post-processing** — LOD generation, mesh optimization, animation extraction, prefab creation

---

## FBX to GLB Conversion

Reverse conversion uses the GLTFast export API accessed via reflection.

### How It Works

1. The FBX file is loaded and instantiated in the scene
2. Material and texture data is gathered from the instantiated object
3. GLTFast's `GameObjectExport` API is invoked via reflection (since the export assembly is not auto-referenced)
4. The GLB file is written to disk alongside the source FBX

### Limitations

- Requires `com.unity.cloud.gltfast` v6.0.0+ with the Export module
- Some complex material setups may not translate perfectly to glTF PBR
- Custom shaders may lose non-standard properties

---

## Batch Processing

### Adding Files

- **Drag-and-drop**: Drag multiple files from Explorer/Finder onto the converter window
- **Add Folder**: Click the "Add Folder" button to queue all matching files in a directory
- **Browse**: Select individual files one at a time

### Queue Management

- Files appear in the batch list with their filenames
- Remove individual items or clear the entire queue
- Each file is processed sequentially with per-file progress

### Batch Output

- All files use the same output folder and options
- Enable **Subfolder Per File** to keep each conversion organized
- Duplicate filenames are auto-incremented (e.g., `model_1.fbx`, `model_2.fbx`)

---

## Texture Options

### Output Formats

| Format | Best For | Notes |
|--------|----------|-------|
| **PNG** | General use | Lossless, widely supported |
| **TGA** | Legacy pipelines | Lossless, larger files |
| **EXR** | HDR content | High dynamic range, float precision |
| **JPEG** | File size reduction | Lossy compression, smaller files |

### Smart Format Overrides

When JPEG is selected, the converter automatically forces certain texture types to PNG:

- **Normal maps** → PNG (JPEG artifacts destroy directional data)
- **Metallic maps** → PNG (precision matters for PBR)

### Texture Resizing

Downscale textures during extraction:

- **Original**: No resizing
- **2048px**: Max 2048 on longest edge
- **1024px**: Max 1024
- **512px**: Max 512
- **256px**: Max 256

Aspect ratio is preserved. Only textures larger than the cap are resized.

---

## Material Presets

| Preset | Shader | Use Case |
|--------|--------|----------|
| **Auto-detect** | Matches source | Best for most models |
| **URP Lit** | `Universal Render Pipeline/Lit` | URP projects |
| **Standard** | `Standard` | Built-in render pipeline |
| **Unlit** | `Universal Render Pipeline/Unlit` | No lighting needed |

### Material Property Preservation

The converter preserves these PBR properties across the FBX round-trip:

- Base color / albedo (texture + tint)
- Metallic (texture + value)
- Smoothness value
- Normal map (texture + bump scale)
- Occlusion map
- Emission (texture + color)
- Alpha cutoff
- Surface type (opaque / transparent)

### 6-Tier Name Matching

When reconnecting textures to materials after FBX export, the converter uses a robust matching strategy:

1. Direct name match
2. Normalized name match (stripped suffixes)
3. Original-to-new name map
4. Normalized original names
5. Fuzzy substring match
6. Fuzzy expected name match

---

## LOD Generation

Enable LOD generation to automatically create lower-detail versions of your models.

### Settings

- **LOD Levels**: 1–4 levels of detail
- Each level reduces triangle count progressively
- A `LODGroup` component is added to the root object

### How It Works

1. The original mesh is duplicated for each LOD level
2. Triangle decimation reduces complexity (approximately 50% per level)
3. Bone weights are preserved for skinned meshes
4. Each LOD level is placed in a child object (`LOD0`, `LOD1`, etc.)
5. The LODGroup defines screen-percentage thresholds

---

## Animation Extraction

When enabled, embedded animations in GLB files are exported as individual `.anim` clip assets.

### Output

- Each animation becomes a separate `.anim` file
- An `AnimatorController` is auto-generated with standard parameters:
  - `IsWalking` (bool)
  - `IsRunning` (bool)
  - `IsFighting` (bool)
  - `IsKnockedOut` (bool)
  - `TriggerJump` (trigger)
  - `TriggerAttack` (trigger)
  - `TriggerDeath` (trigger)

---

## Prefab Creation

When enabled, a prefab is automatically created from the converted model.

The prefab includes:
- The FBX model reference
- Configured materials with textures applied
- LODGroup (if LOD generation was enabled)
- Animator with the auto-generated controller (if animations were extracted)

---

## Conversion History

The bottom of the converter window shows your last 10 conversions. Each entry shows the asset path and can be clicked to:

- Select the asset in the Project window
- Re-open it for another conversion

History persists across Unity sessions via EditorPrefs.

---

## Dependency Management

### GLBtoFBXSetup

The `GLBtoFBXSetup` class handles all dependency management:

- Runs automatically on editor startup via `[InitializeOnLoad]`
- Detects whether required packages are installed
- Opens the Setup Wizard if dependencies are missing
- Manages scripting define symbols (`HAS_GLTFAST`, `HAS_FBX_EXPORTER`)
- Supports installation via Unity Package Manager or Git URL

### Assembly Definition

The package uses `versionDefines` in its assembly definition to automatically enable compilation guards when dependencies are present. This is the recommended Unity approach and eliminates manual scripting define management for this assembly.

---

## Architecture Overview

### File Structure

```
com.codytools.glb-fbx-converter/
├── package.json                              # UPM package manifest
├── Editor/
│   ├── CodyTools.GLBFBXConverter.Editor.asmdef  # Assembly definition
│   ├── GLBtoFBXConverter.cs                  # Main converter (EditorWindow)
│   └── GLBtoFBXSetup.cs                     # Dependency setup wizard
├── Documentation~/
│   └── manual.md                             # This file
├── README.md
├── LICENSE.md
├── CHANGELOG.md
└── Third Party Notices.md
```

### Key Classes

- **`GLBtoFBXConverter`**: Main `EditorWindow` containing all conversion logic, UI, batch processing, and post-processing
- **`GLBtoFBXSetup`**: `EditorWindow` with `[InitializeOnLoad]` for dependency detection and package installation

### Namespace

All classes are in the `CodyTools.GLBFBXConverter` namespace.

---

## Troubleshooting

### Package won't compile

- Ensure Unity 6 (6000.0+) is installed
- Check that `com.unity.cloud.gltfast` (6.0.0+) and `com.unity.formats.fbx` (5.0.0+) are in your project
- Look at the Console for specific compilation errors

### Setup Wizard keeps appearing

The wizard appears when it cannot detect one or both required packages. Install them using the buttons in the wizard, then restart Unity if needed.

### Conversion produces empty/broken FBX

- Enable **Verbose Log** to see detailed output
- Check if the source GLB loads correctly in other viewers
- Ensure the model contains valid mesh data

### Materials look wrong

1. Try a different Material Preset
2. Check if textures were extracted (look in the output folder)
3. Verify the shader exists in your project (URP Lit requires URP)

### Performance with large files

- Large models (100K+ triangles) may take several seconds
- Texture extraction and resizing adds processing time proportional to texture count and size
- Batch conversions process files sequentially — expect linear time scaling
