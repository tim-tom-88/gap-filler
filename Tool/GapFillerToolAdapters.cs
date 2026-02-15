using Gap_Filler.Core;
using Gap_Filler.Geometry;
using System.Collections.Generic;
using UnityEngine;

namespace Gap_Filler.Tool
{
    public interface IGapFillerToolAdapter
    {
        bool TryGetTerrainPointFromCursor(out Vector3 terrainPoint);
        Vector3 GetCursorWorldPositionFallback();

        // NOTE: Replace these with verified CS2 rendering/debug draw APIs.
        void DrawPreviewPolyline(IReadOnlyList<Vector3> points, Vector3 cursor, bool canCloseLoop);
        void DrawPreviewMesh(GapFillerMeshData mesh);
        void ClearPreview();

        void ShowUserWarning(string text);
        void ShowUserInfo(string text);
    }

    public interface IGapFillerPlacementAdapter
    {
        // NOTE: Best-guess interface. Bind to ECS/entity prefab creation once API names are verified.
        void CreateOrUpdateShapeEntity(GapFillerShapeDefinition definition, GapFillerMeshData mesh);
    }
}
