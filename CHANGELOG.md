# Changelog

All notable changes to the GLB ↔ FBX Converter are documented here.

This project follows [Semantic Versioning](https://semver.org/).

## [1.7.0] - 2025-02-11

### Added
- **FBX → GLB reverse conversion** — bidirectional workflow via reflection-based GLTFast export API
- **JPEG texture output** — new texture format option alongside PNG, TGA, and EXR
  - Normal maps and metallic maps automatically forced to PNG to preserve precision
- **Per-texture progress callbacks** — progress bar updates per texture during extraction
- **Conversion mode toggle** — switch between GLB → FBX and FBX → GLB in the toolbar

## [1.6.0] - 2025-01-28

### Added
- **Visual overhaul** — colored section cards with accent bars, styled header, themed buttons
- **Texture resize options** — downscale textures to 2048, 1024, 512, or 256px during conversion
- **Subfolder-per-file organization** — output each conversion into its own named subfolder
- **Conversion statistics** — mesh count, material count, vertex/triangle counts, file sizes
- **Verbose logging mode** — toggle detailed log output for debugging
- **Duplicate filename safety** — auto-increments output name if file already exists

## [1.5.0] - 2025-01-15

### Added
- **Preview thumbnails** — GLB files show a 3D rendered thumbnail; FBX files use AssetPreview
- **Conversion history** — last 10 conversions tracked with one-click re-conversion
- **Import name toggle** — auto-fill export name from the input filename

## [1.4.0] - 2025-01-05

### Added
- **Animation extraction** — extract embedded animations as separate .anim clip assets
- **Prefab generation** — automatically create a prefab from the converted FBX model
- **Auto-generated AnimatorController** — standard parameters (IsWalking, IsRunning, etc.)

## [1.3.0] - 2024-12-20

### Added
- **LOD generation** — automatic LOD levels (1–4) with mesh decimation and LODGroup setup
- **Mesh optimization** — vertex and triangle reordering for GPU efficiency

## [1.2.0] - 2024-12-10

### Added
- **Material presets** — Auto-detect, URP Lit, Standard, and Unlit shader options
- **6-tier material name matching** — robust texture-to-material resolution across naming conventions
- **Emission color preservation** — emissive properties survive the FBX round-trip
- **Scalar property preservation** — metallic, smoothness, bump scale, alpha cutoff, surface type

## [1.1.0] - 2024-12-01

### Added
- **Batch conversion** — convert multiple files via drag-and-drop or folder selection
- **Drag-and-drop support** — drop GLB/glTF files directly onto the editor window
- **Queue management** — add, remove, clear batch items
- **Output folder picker** — choose where converted files are saved

## [1.0.0] - 2024-11-20

### Added
- Initial release
- **GLB → FBX conversion** with full mesh and material preservation
- **Texture extraction** — saves embedded textures as PNG files alongside the FBX
- **Scale override** — adjust model scale during conversion
- **Automatic dependency management** — GLBtoFBXSetup detects and installs required packages
- **Scripting define management** — HAS_GLTFAST and HAS_FBX_EXPORTER auto-configured
- Accessible via `Tools > GLB ↔ FBX Converter` menu
