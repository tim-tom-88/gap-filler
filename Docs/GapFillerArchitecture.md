# Gap Filler Architecture and Implementation Plan

## 1) Architecture Outline

### `Tool` layer
- `Tool/GapFillerToolController.cs`
- Responsibility: point placement, undo/cancel, close-loop snapping, preview updates, finalization.
- Inputs: cursor terrain sample from `IGapFillerToolAdapter`, panel settings from `GapFillerPanelController`.
- Outputs: preview polyline/mesh and finalized shape placement via `IGapFillerPlacementAdapter`.

### `UI` layer
- `UI/GapFillerPanelController.cs`
- Responsibility: height and material selection workflow, cap-bottom toggle, apply/cancel/edit-last actions.
- Uses adapter `IGapFillerPanelAdapter` to isolate real CS2 UI binding calls.
- Uses `IGapFillerMaterialCatalog` for material IDs from game content.

### `Geometry` layer
- `Geometry/PolygonValidation.cs`: min-point/area checks, short-edge rejection, self-intersection detection, winding helpers.
- `Geometry/EarClipTriangulator.cs`: safe ear-clipping triangulation.
- `Geometry/GapFillerMeshBuilder.cs`: wall extrusion, top/bottom cap generation, UV mapping, normals.
- `Geometry/GapFillerMeshData.cs`: final mesh buffers.

### `Persistence` layer
- `Persistence/GapFillerBlockComponents.cs`
- ECS data components: block metadata + boundary points buffer for save/load.
- `Persistence/GapFillerPersistenceService.cs` bridges tool placement to storage adapter.
- `IGapFillerEntityStore` isolates CS2 ECS-specific entity creation/update/loading.

### `Integration` layer
- `Integration/GapFillerRuntime.cs`
- Composition root for tool + panel + persistence + mesh builder.
- Contains null adapters to keep scaffold compilable while API endpoints are verified.

### Core model
- `Core/GapFillerModels.cs`
- Serializable shape data (`GapFillerShapeDefinition`) + settings (`GapFillerShapeSettings`).

## 2) Concrete Implementation Plan

1. Build geometry core first: validation, winding normalization, triangulation, wall/top/bottom mesh generation.
2. Implement tool state machine:
   - Idle -> Drawing -> Completed/Cancelled
   - Primary click adds point, near-first click closes loop.
   - Undo removes last point.
   - Cancel clears drawing.
3. Add live preview:
   - Polyline from points + cursor.
   - Mesh preview when 3+ points and settings valid.
4. Implement settings panel controller:
   - Height slider updates preview in real time.
   - Wall/top/bottom material selectors update preview assignment.
   - Apply commits current draft settings; Cancel abandons.
5. Implement persistence bridge:
   - On finalize, upsert ECS entity with components and boundary point buffer.
   - On load, rebuild meshes from saved points/settings.
6. Bind real CS2 APIs inside adapters:
   - Tool input/raycast API
   - Tool/toolbar registration
   - UI panel binding API
   - Render mesh/material assignment API
   - ECS entity/prefab persistence API
7. Add edit-last-shape flow:
   - Query selected/recent shape
   - Load points/settings into controller
   - Re-enter drawing/edit state and re-upsert entity.

## 3) Performance and Edge Cases

- Self-intersections: reject in validation with user warning.
- Very short edges: reject/add-point guard (`minEdgeLength`).
- Very large polygons: cap max point count (recommended 512), avoid per-frame full rebuild if unchanged.
- Preview throttling: rebuild preview only when cursor/settings/point list changed.
- Terrain unevenness:
  - Current scaffold follows sampled terrain per vertex (Option A).
  - Top cap triangulation remains in XZ; extreme non-planar base can produce visual stretching. Consider optional base flatten mode later.
- Undo/redo:
  - Undo point included.
  - Full undo/redo should integrate with CS2 command stack via adapter command wrappers.
- Cancel while drawing: clears state and preview.
- Snap feedback:
  - `canCloseLoop` flag exposed to preview renderer for visual highlight.

## 4) CS2 API Uncertainty Isolation

The following are intentionally isolated as best-guess contracts pending API verification:
- `IGapFillerToolAdapter` (raycast/input/preview draw)
- `IGapFillerPanelAdapter` (UI controls/events)
- `IGapFillerMaterialCatalog` (material listing)
- `IGapFillerEntityStore` (entity upsert/load)

Swap only adapter implementations when wiring to concrete CS2 APIs.
