using Colossal.Mathematics;
using Game.Common;
using Game.Rendering;
using Game.Tools;
using Gap_Filler.Core;
using Gap_Filler.Geometry;
using Gap_Filler.Persistence;
using Gap_Filler.Rendering;
using Gap_Filler.Tool;
using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gap_Filler.Systems
{
    public partial class GapFillerToolSystem : ToolBaseSystem, IGapFillerToolAdapter, IGapFillerPlacementAdapter
    {
        private static readonly string[] WallMaterials = GapFillerMaterialCatalog.WallMaterials;
        private static readonly string[] TopMaterials = GapFillerMaterialCatalog.TopMaterials;
        private readonly Dictionary<int, Entity> m_ShapeEntityById = new Dictionary<int, Entity>();
        private readonly List<Vector3> m_PreviewPolylinePoints = new List<Vector3>();

        private GapFillerToolController m_Controller;
        private OverlayRenderSystem m_OverlayRenderSystem;
        private GapFillerRuntimeMeshRenderer m_RuntimeMeshRenderer;

        private Vector3 m_LastCursorWorld;
        private bool m_HasCursor;
        private bool m_CanCloseLoop;
        private int m_LastPlacedShapeId;

        public override string toolID => "GapFillerTool";

        protected override void OnCreate()
        {
            base.OnCreate();

            m_OverlayRenderSystem = World.GetOrCreateSystemManaged<OverlayRenderSystem>();
            var managedBatchSystem = World.GetOrCreateSystemManaged<ManagedBatchSystem>();
            m_RuntimeMeshRenderer = new GapFillerRuntimeMeshRenderer(managedBatchSystem);

            var snapRadius = Mod.Settings?.CloseLoopSnapRadiusMeters ?? 2f;
            var meshBuilder = new GapFillerMeshBuilder();
            m_Controller = new GapFillerToolController(this, this, meshBuilder, snapRadiusMeters: snapRadius, minEdgeLength: 0.25f);
            m_Controller.ApplySettings(new GapFillerShapeSettings
            {
                HeightMeters = Mod.Settings?.DefaultHeightMeters ?? 8f,
                CapBottom = Mod.Settings?.DefaultCapBottom ?? false,
            });

            RebuildRuntimeFromSavedEntities();
        }

        public override void InitializeRaycast()
        {
            base.InitializeRaycast();

            m_ToolRaycastSystem.typeMask = TypeMask.Terrain;
            m_ToolRaycastSystem.collisionMask = CollisionMask.OnGround | CollisionMask.Overground;
        }

        protected override JobHandle OnUpdate(JobHandle inputDeps)
        {
            if (applyAction != null) applyAction.shouldBeEnabled = true;
            if (secondaryApplyAction != null) secondaryApplyAction.shouldBeEnabled = true;
            if (cancelAction != null) cancelAction.shouldBeEnabled = true;

            var escapePressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if ((cancelAction != null && cancelAction.WasPressedThisFrame()) || escapePressed)
            {
                m_Controller.OnCancelDrawing();
                ForceExitTool(escapePressed ? "raw-escape" : "cancel-action");
                return base.OnUpdate(inputDeps);
            }

            if (secondaryApplyAction != null && secondaryApplyAction.WasPressedThisFrame())
            {
                if (m_Controller.IsDrawing || m_Controller.IsAwaitingConfirm)
                {
                    m_Controller.OnUndoLastPoint();
                }
                else
                {
                    ForceExitTool("secondary-apply");
                }
            }

            if (applyAction != null && applyAction.WasPressedThisFrame())
            {
                m_Controller.OnPrimaryClick();
            }

            if (TryGetTerrainPointFromCursor(out var cursor))
            {
                m_LastCursorWorld = cursor;
                m_HasCursor = true;
            }

            m_Controller.Update();
            DrawPreviewNow();

            return base.OnUpdate(inputDeps);
        }

        protected override void OnStopRunning()
        {
            base.OnStopRunning();

            if (applyAction != null) applyAction.shouldBeEnabled = false;
            if (secondaryApplyAction != null) secondaryApplyAction.shouldBeEnabled = false;
            if (cancelAction != null) cancelAction.shouldBeEnabled = false;

            AbortDrawing();
        }

        protected override void OnDestroy()
        {
            m_RuntimeMeshRenderer?.Dispose();
            m_RuntimeMeshRenderer = null;
            base.OnDestroy();
        }

        public void AbortDrawing()
        {
            m_Controller?.OnCancelDrawing();
            m_PreviewPolylinePoints.Clear();
            m_HasCursor = false;
        }

        public bool ConfirmPendingShape()
        {
            return m_Controller != null && m_Controller.ConfirmCurrentShape();
        }

        public bool EditLastPlacedShape()
        {
            if (m_LastPlacedShapeId <= 0)
            {
                Mod.log.Warn("Gap Filler: no placed shape available to edit yet.");
                return false;
            }

            return TryBeginEditingShape(m_LastPlacedShapeId);
        }

        public bool HasPendingClosedShape()
        {
            return m_Controller != null && m_Controller.IsAwaitingConfirm;
        }

        public GapFillerShapeSettings GetCurrentSettings()
        {
            return m_Controller.CurrentSettings?.Clone() ?? new GapFillerShapeSettings();
        }

        public void UpdateSettings(GapFillerShapeSettings settings)
        {
            if (settings == null)
            {
                return;
            }

            m_Controller.ApplySettings(settings);
        }

        public bool TryGetTerrainPointFromCursor(out Vector3 terrainPoint)
        {
            terrainPoint = default;

            if (!GetRaycastResult(out _, out RaycastHit hit))
            {
                return false;
            }

            terrainPoint = new Vector3(hit.m_HitPosition.x, hit.m_HitPosition.y, hit.m_HitPosition.z);
            return true;
        }

        public Vector3 GetCursorWorldPositionFallback()
        {
            return m_HasCursor ? m_LastCursorWorld : Vector3.zero;
        }

        public void DrawPreviewPolyline(IReadOnlyList<Vector3> points, Vector3 cursor, bool canCloseLoop)
        {
            m_PreviewPolylinePoints.Clear();
            if (points != null)
            {
                m_PreviewPolylinePoints.AddRange(points);
            }

            m_LastCursorWorld = cursor;
            m_HasCursor = true;
            m_CanCloseLoop = canCloseLoop;
        }

        public void DrawPreviewMesh(GapFillerMeshData mesh)
        {
            // First integration slice renders polyline preview only.
        }

        public void ClearPreview()
        {
            m_PreviewPolylinePoints.Clear();
            m_CanCloseLoop = false;
        }

        public void ShowUserWarning(string text)
        {
            Mod.log.Warn(text);
        }

        public void ShowUserInfo(string text)
        {
            Mod.log.Info(text);
        }

        public void CreateOrUpdateShapeEntity(GapFillerShapeDefinition definition, GapFillerMeshData mesh)
        {
            if (definition == null || definition.GroundPoints == null || definition.GroundPoints.Count < 3)
            {
                Mod.log.Warn("Gap Filler: skipped placement due to invalid definition.");
                return;
            }

            Entity entity;
            if (m_ShapeEntityById.TryGetValue(definition.ShapeId, out var existing) && EntityManager.Exists(existing))
            {
                entity = existing;
            }
            else
            {
                entity = EntityManager.CreateEntity(typeof(GapFillerBlockComponent));
                m_ShapeEntityById[definition.ShapeId] = entity;
            }

            var blockData = new GapFillerBlockComponent
            {
                ShapeId = definition.ShapeId,
                HeightMeters = definition.Settings.HeightMeters,
                Flags = GapFillerPersistenceService.ComposeFlags(definition.Settings.CapBottom),
                WallMaterialIndex = ResolveMaterialIndex(definition.Settings.WallMaterialId, WallMaterials),
                TopMaterialIndex = ResolveMaterialIndex(definition.Settings.TopMaterialId, TopMaterials),
                BottomMaterialIndex = ResolveMaterialIndex(definition.Settings.WallMaterialId, WallMaterials),
            };
            EntityManager.SetComponentData(entity, blockData);

            DynamicBuffer<GapFillerBoundaryPointElement> points;
            if (EntityManager.HasBuffer<GapFillerBoundaryPointElement>(entity))
            {
                points = EntityManager.GetBuffer<GapFillerBoundaryPointElement>(entity);
                points.Clear();
            }
            else
            {
                points = EntityManager.AddBuffer<GapFillerBoundaryPointElement>(entity);
            }

            for (var i = 0; i < definition.GroundPoints.Count; i++)
            {
                points.Add(new GapFillerBoundaryPointElement
                {
                    Value = new float3(definition.GroundPoints[i].x, definition.GroundPoints[i].y, definition.GroundPoints[i].z),
                });
            }

            // Runtime visual output (best-guess Unity renderer path).
            m_RuntimeMeshRenderer?.UpsertShape(definition.ShapeId, definition.Settings, mesh);
            m_LastPlacedShapeId = definition.ShapeId;

            Mod.log.Info($"Gap Filler: placed shape {definition.ShapeId} with {definition.GroundPoints.Count} points. wall={definition.Settings.WallMaterialId}, top={definition.Settings.TopMaterialId}");
        }

        public override bool TrySetPrefab(Game.Prefabs.PrefabBase prefab)
        {
            return false;
        }

        public override Game.Prefabs.PrefabBase GetPrefab()
        {
            return default;
        }

        private void DrawPreviewNow()
        {
            if (m_PreviewPolylinePoints.Count == 0 || !m_HasCursor)
            {
                return;
            }

            var dependencies = Dependency;
            var buffer = m_OverlayRenderSystem.GetBuffer(out dependencies);

            var closedColor = new Color(0.25f, 1f, 0.35f, 1f);
            var openColor = new Color(1f, 0.87f, 0.2f, 1f);
            var previewColor = m_CanCloseLoop ? closedColor : openColor;
            const float lineThickness = 0.2f;
            const float pointRadius = 1.05f;

            for (var i = 0; i < m_PreviewPolylinePoints.Count - 1; i++)
            {
                var segment = new Line3.Segment(ToFloat3(m_PreviewPolylinePoints[i]), ToFloat3(m_PreviewPolylinePoints[i + 1]));
                buffer.DrawLine(openColor, segment, lineThickness, false);
            }

            var last = m_PreviewPolylinePoints[m_PreviewPolylinePoints.Count - 1];
            buffer.DrawLine(previewColor, new Line3.Segment(ToFloat3(last), ToFloat3(m_LastCursorWorld)), lineThickness, false);

            if (m_CanCloseLoop && m_PreviewPolylinePoints.Count >= 3)
            {
                var first = m_PreviewPolylinePoints[0];
                buffer.DrawLine(closedColor, new Line3.Segment(ToFloat3(first), ToFloat3(m_LastCursorWorld)), 0.3f, false);
            }

            for (var i = 0; i < m_PreviewPolylinePoints.Count; i++)
            {
                var point = m_PreviewPolylinePoints[i];
                var color = i == 0 && m_CanCloseLoop ? closedColor : openColor;
                buffer.DrawCircle(
                    color,
                    color,
                    1f,
                    default,
                    new float2(1f, 1f),
                    ToFloat3(point),
                    pointRadius);
            }

            m_OverlayRenderSystem.AddBufferWriter(dependencies);
            Dependency = dependencies;
        }

        private static float3 ToFloat3(Vector3 v)
        {
            return new float3(v.x, v.y, v.z);
        }

        private void ForceExitTool(string reason)
        {
            var toolSystem = World.GetOrCreateSystemManaged<ToolSystem>();
            var defaultTool = World.GetOrCreateSystemManaged<DefaultToolSystem>();
            if (toolSystem == null || defaultTool == null)
            {
                Mod.log.Warn($"Gap Filler: could not exit tool ({reason}) because tool systems were null.");
                return;
            }

            toolSystem.selected = Entity.Null;
            toolSystem.activeTool = defaultTool;
            var activeType = toolSystem.activeTool != null ? toolSystem.activeTool.GetType().Name : "null";
            Mod.log.Info($"Gap Filler: forced exit to default tool via {reason}. Active now: {activeType}");
        }

        private static int ResolveMaterialIndex(string id, string[] list)
        {
            if (string.IsNullOrEmpty(id) || list == null || list.Length == 0)
            {
                return 0;
            }

            var index = Array.IndexOf(list, id);
            return index < 0 ? 0 : index;
        }

        private bool TryBeginEditingShape(int shapeId)
        {
            if (!m_ShapeEntityById.TryGetValue(shapeId, out var entity) || !EntityManager.Exists(entity))
            {
                Mod.log.Warn($"Gap Filler: cannot edit shape {shapeId} because its entity was not found.");
                return false;
            }

            if (!TryReadShapeDefinition(entity, out var definition))
            {
                Mod.log.Warn($"Gap Filler: cannot edit shape {shapeId} because shape data is invalid.");
                return false;
            }

            m_RuntimeMeshRenderer?.RemoveShape(shapeId);
            m_Controller.BeginEditingShape(definition);
            return true;
        }

        private void RebuildRuntimeFromSavedEntities()
        {
            try
            {
                m_ShapeEntityById.Clear();
                m_RuntimeMeshRenderer?.ClearAllShapes();

                var query = EntityManager.CreateEntityQuery(
                    ComponentType.ReadOnly<GapFillerBlockComponent>(),
                    ComponentType.ReadOnly<GapFillerBoundaryPointElement>());

                var entities = query.ToEntityArray(Unity.Collections.Allocator.Temp);
                try
                {
                    var maxShapeId = 0;
                    for (var i = 0; i < entities.Length; i++)
                    {
                        var entity = entities[i];
                        if (!TryReadShapeDefinition(entity, out var definition))
                        {
                            continue;
                        }

                        maxShapeId = math.max(maxShapeId, definition.ShapeId);
                        m_ShapeEntityById[definition.ShapeId] = entity;

                        var builder = new GapFillerMeshBuilder();
                        if (!builder.TryBuild(definition, out var mesh, out var error))
                        {
                            Mod.log.Warn($"Gap Filler: failed to rebuild saved shape {definition.ShapeId}: {error}");
                            continue;
                        }

                        m_RuntimeMeshRenderer?.UpsertShape(definition.ShapeId, definition.Settings, mesh);
                    }

                    m_Controller.SetNextShapeId(maxShapeId + 1);
                    m_LastPlacedShapeId = maxShapeId;
                    Mod.log.Info($"Gap Filler: rebuilt {m_ShapeEntityById.Count} saved shapes for runtime rendering.");
                }
                finally
                {
                    entities.Dispose();
                }
            }
            catch (Exception ex)
            {
                Mod.log.Warn($"Gap Filler: rebuild from saved entities failed: {ex.Message}");
            }
        }

        private bool TryReadShapeDefinition(Entity entity, out GapFillerShapeDefinition definition)
        {
            definition = null;
            if (!EntityManager.Exists(entity) || !EntityManager.HasComponent<GapFillerBlockComponent>(entity))
            {
                return false;
            }

            var block = EntityManager.GetComponentData<GapFillerBlockComponent>(entity);
            if (!EntityManager.HasBuffer<GapFillerBoundaryPointElement>(entity))
            {
                return false;
            }

            var pointsBuffer = EntityManager.GetBuffer<GapFillerBoundaryPointElement>(entity);
            if (pointsBuffer.Length < 3)
            {
                return false;
            }

            var wallIndex = math.clamp(block.WallMaterialIndex, 0, WallMaterials.Length - 1);
            var topIndex = math.clamp(block.TopMaterialIndex, 0, TopMaterials.Length - 1);
            var bottomIndex = math.clamp(block.BottomMaterialIndex, 0, WallMaterials.Length - 1);

            definition = new GapFillerShapeDefinition
            {
                ShapeId = block.ShapeId,
                Settings = new GapFillerShapeSettings
                {
                    HeightMeters = block.HeightMeters,
                    CapBottom = GapFillerPersistenceService.ReadCapBottom(block.Flags),
                    WallMaterialId = WallMaterials[wallIndex],
                    TopMaterialId = TopMaterials[topIndex],
                    BottomMaterialId = WallMaterials[bottomIndex],
                }
            };

            for (var i = 0; i < pointsBuffer.Length; i++)
            {
                var p = pointsBuffer[i].Value;
                definition.GroundPoints.Add(new Vector3(p.x, p.y, p.z));
            }

            return true;
        }
    }
}
