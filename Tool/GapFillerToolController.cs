using Gap_Filler.Core;
using Gap_Filler.Geometry;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gap_Filler.Tool
{
    public sealed class GapFillerToolController
    {
        private readonly IGapFillerToolAdapter m_ToolAdapter;
        private readonly IGapFillerPlacementAdapter m_PlacementAdapter;
        private readonly GapFillerMeshBuilder m_MeshBuilder;

        private readonly List<Vector3> m_CurrentPoints = new List<Vector3>();
        private readonly float m_SnapRadiusMeters;
        private readonly float m_MinEdgeLength;

        private GapFillerShapeSettings m_Settings = new GapFillerShapeSettings();
        private bool m_IsDrawing;
        private bool m_PolygonClosedAwaitingConfirm;
        private int m_NextShapeId = 1;
        private int m_EditingShapeId;

        public GapFillerToolController(
            IGapFillerToolAdapter toolAdapter,
            IGapFillerPlacementAdapter placementAdapter,
            GapFillerMeshBuilder meshBuilder,
            float snapRadiusMeters = 2f,
            float minEdgeLength = 0.25f)
        {
            m_ToolAdapter = toolAdapter ?? throw new ArgumentNullException(nameof(toolAdapter));
            m_PlacementAdapter = placementAdapter ?? throw new ArgumentNullException(nameof(placementAdapter));
            m_MeshBuilder = meshBuilder ?? throw new ArgumentNullException(nameof(meshBuilder));
            m_SnapRadiusMeters = snapRadiusMeters;
            m_MinEdgeLength = minEdgeLength;
        }

        public IReadOnlyList<Vector3> CurrentPoints => m_CurrentPoints;
        public bool IsDrawing => m_IsDrawing;
        public bool IsAwaitingConfirm => m_PolygonClosedAwaitingConfirm;
        public GapFillerShapeSettings CurrentSettings => m_Settings;

        public event Action<GapFillerMeshData> PreviewMeshUpdated;

        public void BeginDrawing(GapFillerShapeSettings settings)
        {
            m_Settings = settings?.Clone() ?? new GapFillerShapeSettings();
            m_CurrentPoints.Clear();
            m_IsDrawing = true;
            m_PolygonClosedAwaitingConfirm = false;
            m_EditingShapeId = 0;
            m_ToolAdapter.ClearPreview();
            m_ToolAdapter.ShowUserInfo("Gap Filler: click to place polygon points.");
        }

        public void SetNextShapeId(int nextShapeId)
        {
            m_NextShapeId = Mathf.Max(1, nextShapeId);
        }

        public void BeginEditingShape(GapFillerShapeDefinition definition)
        {
            if (definition == null || definition.GroundPoints == null || definition.GroundPoints.Count < 3)
            {
                m_ToolAdapter.ShowUserWarning("Cannot edit shape: invalid stored polygon.");
                return;
            }

            m_Settings = definition.Settings?.Clone() ?? new GapFillerShapeSettings();
            m_CurrentPoints.Clear();
            m_CurrentPoints.AddRange(definition.GroundPoints);
            m_IsDrawing = false;
            m_PolygonClosedAwaitingConfirm = true;
            m_EditingShapeId = definition.ShapeId;
            m_ToolAdapter.ShowUserInfo($"Editing shape {definition.ShapeId}. Adjust settings and press Apply.");
            UpdatePreviewMesh();
        }

        public void Update()
        {
            if (!m_IsDrawing && !m_PolygonClosedAwaitingConfirm)
            {
                return;
            }

            if (m_PolygonClosedAwaitingConfirm)
            {
                var hold = m_CurrentPoints.Count > 0 ? m_CurrentPoints[0] : Vector3.zero;
                m_ToolAdapter.DrawPreviewPolyline(m_CurrentPoints, hold, true);
            }
            else
            {
                var cursor = m_ToolAdapter.GetCursorWorldPositionFallback();
                var canClose = CanCloseLoop(cursor);
                m_ToolAdapter.DrawPreviewPolyline(m_CurrentPoints, cursor, canClose);
            }

            if (m_CurrentPoints.Count >= 3)
            {
                UpdatePreviewMesh();
            }
        }

        public void OnPrimaryClick()
        {
            if (m_PolygonClosedAwaitingConfirm)
            {
                FinalizeCurrentShape();
                return;
            }

            if (!m_IsDrawing)
            {
                BeginDrawing(m_Settings);
            }

            if (!m_ToolAdapter.TryGetTerrainPointFromCursor(out var point))
            {
                m_ToolAdapter.ShowUserWarning("Could not sample terrain point.");
                return;
            }

            if (TryCloseLoop(point))
            {
                m_IsDrawing = false;
                m_PolygonClosedAwaitingConfirm = true;
                UpdatePreviewMesh();
                m_ToolAdapter.ShowUserInfo("Shape closed. Adjust settings and press Apply to place.");
                return;
            }

            if (m_CurrentPoints.Count > 0 && Vector3.Distance(m_CurrentPoints[m_CurrentPoints.Count - 1], point) < m_MinEdgeLength)
            {
                m_ToolAdapter.ShowUserWarning("Point too close to previous point.");
                return;
            }

            m_CurrentPoints.Add(point);
        }

        public void OnUndoLastPoint()
        {
            if (m_PolygonClosedAwaitingConfirm)
            {
                m_PolygonClosedAwaitingConfirm = false;
                m_IsDrawing = true;
            }

            if (!m_IsDrawing || m_CurrentPoints.Count == 0)
            {
                return;
            }

            m_CurrentPoints.RemoveAt(m_CurrentPoints.Count - 1);
            m_ToolAdapter.ShowUserInfo("Removed last point.");
        }

        public void OnCancelDrawing()
        {
            if (!m_IsDrawing && !m_PolygonClosedAwaitingConfirm)
            {
                return;
            }

            m_CurrentPoints.Clear();
            m_IsDrawing = false;
            m_PolygonClosedAwaitingConfirm = false;
            m_EditingShapeId = 0;
            m_ToolAdapter.ClearPreview();
            m_ToolAdapter.ShowUserInfo("Gap Filler drawing cancelled.");
        }

        public void ApplySettings(GapFillerShapeSettings settings)
        {
            m_Settings = settings?.Clone() ?? new GapFillerShapeSettings();
            if ((m_IsDrawing || m_PolygonClosedAwaitingConfirm) && m_CurrentPoints.Count >= 3)
            {
                UpdatePreviewMesh();
            }
        }

        public bool ConfirmCurrentShape()
        {
            if (!m_PolygonClosedAwaitingConfirm || m_CurrentPoints.Count < 3)
            {
                return false;
            }

            FinalizeCurrentShape();
            return true;
        }

        private bool TryCloseLoop(Vector3 clickPoint)
        {
            if (m_CurrentPoints.Count < 3)
            {
                return false;
            }

            var first = m_CurrentPoints[0];
            return Vector3.Distance(first, clickPoint) <= m_SnapRadiusMeters;
        }

        private bool CanCloseLoop(Vector3 cursor)
        {
            if (m_CurrentPoints.Count < 3)
            {
                return false;
            }

            return Vector3.Distance(m_CurrentPoints[0], cursor) <= m_SnapRadiusMeters;
        }

        private void FinalizeCurrentShape()
        {
            var shape = new GapFillerShapeDefinition
            {
                ShapeId = m_EditingShapeId > 0 ? m_EditingShapeId : m_NextShapeId++,
                Settings = m_Settings.Clone(),
            };
            shape.GroundPoints.AddRange(m_CurrentPoints);

            if (!m_MeshBuilder.TryBuild(shape, out var mesh, out var error))
            {
                m_ToolAdapter.ShowUserWarning($"Cannot build shape: {error}");
                return;
            }

            m_PlacementAdapter.CreateOrUpdateShapeEntity(shape, mesh);
            m_ToolAdapter.ShowUserInfo("Gap Filler block created.");

            m_CurrentPoints.Clear();
            m_IsDrawing = false;
            m_PolygonClosedAwaitingConfirm = false;
            m_EditingShapeId = 0;
            m_ToolAdapter.ClearPreview();
        }

        private void UpdatePreviewMesh()
        {
            var shape = new GapFillerShapeDefinition
            {
                ShapeId = -1,
                Settings = m_Settings.Clone(),
            };
            shape.GroundPoints.AddRange(m_CurrentPoints);

            if (!m_MeshBuilder.TryBuild(shape, out var mesh, out _))
            {
                return;
            }

            m_ToolAdapter.DrawPreviewMesh(mesh);
            PreviewMeshUpdated?.Invoke(mesh);
        }
    }
}
