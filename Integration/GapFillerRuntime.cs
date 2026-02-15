using Colossal.Logging;
using Gap_Filler.Core;
using Gap_Filler.Geometry;
using Gap_Filler.Persistence;
using Gap_Filler.Tool;
using Gap_Filler.UI;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gap_Filler.Integration
{
    public sealed class GapFillerRuntime
    {
        private readonly ILog m_Log;

        public GapFillerToolController ToolController { get; }
        public GapFillerPanelController PanelController { get; }

        public GapFillerRuntime(ILog log)
        {
            m_Log = log;

            var meshBuilder = new GapFillerMeshBuilder();
            var toolAdapter = new NullToolAdapter(log);
            var entityStore = new NullEntityStore(log);
            var persistence = new GapFillerPersistenceService(entityStore);
            var panelAdapter = new NullPanelAdapter(log);
            var catalog = new StaticMaterialCatalog();

            ToolController = new GapFillerToolController(toolAdapter, persistence, meshBuilder);
            PanelController = new GapFillerPanelController(panelAdapter, catalog);

            PanelController.DraftChanged += ToolController.ApplySettings;
            PanelController.CancelRequested += ToolController.OnCancelDrawing;
            PanelController.ApplyRequested += ToolController.ApplySettings;
        }

        public void Tick()
        {
            ToolController.Update();
        }

        private sealed class NullToolAdapter : IGapFillerToolAdapter
        {
            private readonly ILog m_Log;

            public NullToolAdapter(ILog log) => m_Log = log;

            public bool TryGetTerrainPointFromCursor(out Vector3 terrainPoint)
            {
                terrainPoint = Vector3.zero;
                return false;
            }

            public Vector3 GetCursorWorldPositionFallback() => Vector3.zero;

            public void DrawPreviewPolyline(IReadOnlyList<Vector3> points, Vector3 cursor, bool canCloseLoop) { }
            public void DrawPreviewMesh(GapFillerMeshData mesh) { }
            public void ClearPreview() { }

            public void ShowUserWarning(string text) => m_Log.Warn(text);
            public void ShowUserInfo(string text) => m_Log.Info(text);
        }

        private sealed class NullEntityStore : IGapFillerEntityStore
        {
            private readonly ILog m_Log;

            public NullEntityStore(ILog log) => m_Log = log;

            public void UpsertShapeEntity(GapFillerShapeDefinition shape, GapFillerMeshData mesh)
            {
                m_Log.Info($"[GapFiller scaffold] Upsert shape {shape.ShapeId} with {shape.GroundPoints.Count} points.");
            }

            public bool TryLoadAll(out IReadOnlyList<GapFillerShapeDefinition> shapes)
            {
                shapes = Array.Empty<GapFillerShapeDefinition>();
                return true;
            }
        }

        private sealed class StaticMaterialCatalog : IGapFillerMaterialCatalog
        {
            private static readonly string[] Walls = GapFillerMaterialCatalog.WallMaterials;
            private static readonly string[] Tops = GapFillerMaterialCatalog.TopMaterials;

            public IReadOnlyList<string> GetWallMaterialIds() => Walls;
            public IReadOnlyList<string> GetTopMaterialIds() => Tops;
            public IReadOnlyList<string> GetBottomMaterialIds() => Walls;
        }

        private sealed class NullPanelAdapter : IGapFillerPanelAdapter
        {
            private readonly ILog m_Log;

            public NullPanelAdapter(ILog log) => m_Log = log;

            public event Action<float> HeightChanged;
            public event Action<string> WallMaterialChanged;
            public event Action<string> TopMaterialChanged;
            public event Action<string> BottomMaterialChanged;
            public event Action<bool> CapBottomChanged;
            public event Action ApplyClicked;
            public event Action CancelClicked;
            public event Action EditLastShapeClicked;

            public void SetVisible(bool visible) => m_Log.Info($"[GapFiller scaffold] Panel visible={visible}");
            public void BindHeight(float value, float min, float max, float step) { }
            public void BindWallMaterialOptions(IReadOnlyList<string> materialIds, string selected) { }
            public void BindTopMaterialOptions(IReadOnlyList<string> materialIds, string selected) { }
            public void BindBottomMaterialOptions(IReadOnlyList<string> materialIds, string selected) { }
            public void BindCapBottom(bool capBottom) { }

            // Keep compiler from warning for unused events in scaffold.
            public void TouchEvents()
            {
                HeightChanged?.Invoke(8f);
                WallMaterialChanged?.Invoke("default_wall");
                TopMaterialChanged?.Invoke("default_top");
                BottomMaterialChanged?.Invoke("default_wall");
                CapBottomChanged?.Invoke(false);
                ApplyClicked?.Invoke();
                CancelClicked?.Invoke();
                EditLastShapeClicked?.Invoke();
            }
        }
    }
}
