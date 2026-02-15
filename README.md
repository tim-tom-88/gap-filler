# Gap Filler

Gap Filler is a Cities: Skylines II mod for drawing custom polygon-based filler meshes to close awkward terrain/building gaps.

## Project status

This project was created with the help of AI during the early stages of development, then iterated manually in code.

Current focus is stable geometry/runtime rendering. UI/UX and texture integration are still evolving.

## What it does today

- Draws polygon points in-world and closes loops with snap radius logic.
- Builds runtime mesh geometry (walls, top cap, optional bottom cap).
- Lets you adjust height and material selections per shape.
- Saves shape data through a persistence bridge for reload/update flows.

## Texture management (current)

Gap Filler currently resolves textures in this order:

1. Local mod textures from PNG files in the mod directory:
   - `Textures/<materialId>.png`
   - `textures/<materialId>.png`
   - `Assets/Textures/<materialId>.png`
2. If not found locally, tries matching already loaded game textures/materials at runtime.
3. If no suitable texture is found, falls back to flat/tinted mesh-safe materials.

### Material IDs used by the tool

Configured IDs live in `Core/GapFillerMaterialCatalog.cs` (for example `concrete_01`, `brick_01`, `asphalt_01`).

To manage custom local textures right now:

1. Pick or add a material ID in `Core/GapFillerMaterialCatalog.cs`.
2. Place a PNG with the exact same name in one of the folders above.
3. Rebuild and test in-game.

## Texture direction (planned)

The preferred long-term direction is to stop depending on manually managed local texture PNGs and pull from native game textures/material libraries directly.

Planned steps:

1. Replace heuristic texture matching with verified CS2 material/template queries.
2. Bind wall/top/bottom selectors to real game content IDs.
3. Keep local texture overrides optional (debug/dev only).

## UI direction

The current panel is functional but will be redesigned. Future UI work aims to:

1. Improve workflow clarity while drawing/editing shapes.
2. Streamline material/height controls.
3. Improve preview responsiveness and error feedback.

## Roadmap

Future versions are planned to move Gap Filler beyond the current use cases and support area-specific workflows, including:

- Gardens
- Parks
- Other placeable/detail-heavy areas

## Development

### Prerequisites

- Cities: Skylines II modding toolchain configured (`CSII_TOOLPATH` env var available).
- .NET SDK compatible with the CS2 mod template/tooling.
- Node.js 18+ (UI build pipeline).

### Build

1. Install UI dependencies:
   - `cd UI`
   - `npm install`
2. Build UI bundle:
   - `npm run build`
3. Build mod:
   - `dotnet build "Gap Filler.sln"`

Note: the C# project includes a post-build UI build target (`npm run build` in `UI/`).

### UI preview

From `UI/`:

- `npm run preview:build`
- `npm run preview:watch`

Preview page entry point: `UI/preview/index.html`.
