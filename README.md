# GLB ↔ FBX Converter

[![Unity 6+](https://img.shields.io/badge/Unity-6000.0%2B-blue.svg)](https://unity.com)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE.md)
[![Version](https://img.shields.io/badge/Version-1.7.0-orange.svg)](CHANGELOG.md)

A powerful, bidirectional **GLB/glTF ↔ FBX** converter for the Unity Editor. Convert 3D models between formats with full texture extraction, material preservation, batch processing, LOD generation, and more.

![GLB to FBX Converter Window](Documentation~/images/converter-window.png)

---

## Features

### Conversion
- **GLB/glTF → FBX** — Full mesh, material, and texture preservation
- **FBX → GLB** — Reverse conversion via GLTFast export API
- **Batch processing** — Convert entire folders of models at once
- **Drag-and-drop** — Drop files directly onto the editor window

### Textures
- **Automatic extraction** — Embedded textures saved as individual files
- **4 output formats** — PNG, TGA, EXR (HDR), and JPEG
- **Texture resizing** — Downscale to 2048, 1024, 512, or 256px
- **Smart format handling** — Normal/metallic maps forced to PNG for precision

### Materials
- **4 shader presets** — Auto-detect, URP Lit, Standard, Unlit
- **6-tier name matching** — Robust texture-to-material resolution
- **Property preservation** — Metallic, smoothness, emission, bump scale, alpha cutoff, surface type

### Model Processing
- **LOD generation** — 1–4 automatic LOD levels with mesh decimation
- **Mesh optimization** — Vertex/triangle reordering for GPU efficiency
- **Animation extraction** — Embedded animations exported as .anim clips
- **Prefab creation** — Auto-generate prefabs with AnimatorController

### Workflow
- **Preview thumbnails** — 3D rendered previews for GLB files
- **Conversion history** — Quick access to last 10 conversions
- **Subfolder organization** — Each conversion in its own folder
- **Statistics** — Mesh count, materials, vertices, triangles, file sizes
- **Verbose logging** — Detailed output for debugging

---

## Installation

### Option 1: Unity Asset Store (Recommended)

1. Open the [GLB ↔ FBX Converter](https://assetstore.unity.com/) page on the Unity Asset Store
2. Click **Add to My Assets**, then **Open in Unity**
3. In the Package Manager, click **Import**

### Option 2: Git URL (Package Manager)

1. In Unity, go to **Window > Package Manager**
2. Click the **+** button → **Add package from git URL...**
3. Paste:
   ```
   https://github.com/<your-username>/glb-fbx-converter.git?path=com.codytools.glb-fbx-converter
   ```
4. Click **Add**

### Option 3: Manual Download

1. Download or clone the repository
2. Copy the `com.codytools.glb-fbx-converter` folder into your project's `Packages/` directory
3. Unity will detect and import the package automatically

### Dependencies

The following packages are **required** and will be installed automatically:

| Package | Minimum Version | Purpose |
|---------|----------------|---------|
| [Unity glTFast](https://docs.unity3d.com/Packages/com.unity.cloud.gltfast@6.0/manual/index.html) | 6.0.0 | GLB/glTF loading and export |
| [Unity FBX Exporter](https://docs.unity3d.com/Packages/com.unity.formats.fbx@5.0/manual/index.html) | 5.0.0 | FBX file export |

If the dependencies aren't present, the **Setup Wizard** opens automatically and offers one-click installation.

---

## Quick Start

1. Open the converter: **Tools > GLB ↔ FBX Converter**
2. Drag a `.glb` file onto the window (or click **Browse** to select one)
3. Click **Convert to FBX** — done!

Your FBX file, extracted textures, and (optionally) a prefab will appear in the output folder.

---

## Usage Guide

### GLB → FBX Conversion

1. **Select input file** — Browse or drag-and-drop a `.glb` or `.gltf` file
2. **Set export name** — Auto-filled from the filename, or type a custom name
3. **Choose output folder** — Defaults to `Assets/FBX/`
4. **Configure options** (expand the Options section):
   - **Material Preset**: Auto-detect, URP Lit, Standard, or Unlit
   - **Texture Format**: PNG, TGA, EXR, or JPEG
   - **Texture Resize**: Original, 2048, 1024, 512, or 256
   - **Generate LODs**: Enable and set 1–4 LOD levels
   - **Optimize Mesh**: Reorder vertices/triangles for GPU
   - **Extract Animations**: Save embedded anims as .anim clips
   - **Create Prefab**: Auto-generate a prefab with Animator
   - **Subfolder Per File**: Organize each conversion in its own folder
5. **Click Convert** — Progress bar shows each step

### FBX → GLB Conversion

1. Toggle to **FBX → GLB** mode using the toolbar at the top
2. Select an `.fbx` file
3. Click **Convert to GLB**
4. Output appears alongside the source FBX

### Batch Conversion

1. **Drag multiple files** onto the drop zone, or click **Add Folder** to queue an entire directory
2. The batch queue shows all pending files
3. Click **Convert All** — each file is processed sequentially with progress tracking
4. Results appear in the conversion history

---

## Options Reference

| Option | Default | Description |
|--------|---------|-------------|
| Material Preset | Auto-detect | Shader to apply: Auto, URP Lit, Standard, Unlit |
| Texture Format | PNG | Output format for extracted textures |
| Texture Resize | Original | Maximum texture dimension (0 = no resize) |
| Scale Override | 1.0 | Multiply model scale during conversion |
| Generate LODs | Off | Create automatic LOD levels |
| LOD Levels | 2 | Number of LOD levels (1–4) |
| Optimize Mesh | Off | GPU-friendly vertex/triangle reordering |
| Extract Animations | Off | Export embedded animations as .anim clips |
| Create Prefab | Off | Auto-generate prefab with AnimatorController |
| Subfolder Per File | Off | Place each conversion in a named subfolder |
| Use Import Name | On | Auto-fill export name from input filename |
| Verbose Log | Off | Show detailed conversion log |

---

## Requirements

- **Unity 6** (6000.0 or later)
- **Universal Render Pipeline** recommended (works with Built-in and HDRP too)

---

## Troubleshooting

### The converter window won't open
The Setup Wizard should appear automatically. If not, go to **Tools > GLB ↔ FBX Converter** — it will check for missing dependencies and offer to install them.

### "HAS_GLTFAST not defined" error
This means the glTFast package isn't detected. The assembly definition's `versionDefines` handle this automatically. Try reimporting the package or restarting Unity.

### Textures look wrong after conversion
- **Normal maps appear flat**: Ensure you're using PNG or TGA format (JPEG degrades normal maps)
- **Colors look off**: Check the Material Preset — Auto-detect works for most models
- **Missing textures**: Enable Verbose Log to see which textures were extracted and where

### FBX → GLB fails
Reverse conversion uses the GLTFast export API via reflection. Ensure `com.unity.cloud.gltfast` version 6.0.0 or later is installed.

### Batch conversion stalls
Check the Unity Console for errors. Large files may take time — the progress bar shows per-texture updates.

---

## FAQ

**Q: Can I use this at runtime (in builds)?**
A: No, this is an editor-only tool. It runs in the Unity Editor, not in built applications.

**Q: Does it support Draco-compressed GLB files?**
A: Yes, if you have the `com.unity.cloud.draco` package installed. GLTFast handles decompression automatically.

**Q: What about KTX textures?**
A: Same as Draco — install `com.unity.cloud.ktx` and GLTFast handles the rest.

**Q: Can I convert multiple files to different output folders?**
A: Currently batch conversion uses a single output folder. Enable "Subfolder Per File" to keep each conversion organized.

**Q: Does it preserve blend shapes / morph targets?**
A: Yes, SkinnedMeshRenderer data including blend shapes is preserved through the FBX export.

---

## License

This project is licensed under the [MIT License](LICENSE.md).

See [Third Party Notices](Third%20Party%20Notices.md) for dependency licenses.
