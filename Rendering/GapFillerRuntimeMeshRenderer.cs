using Colossal.IO.AssetDatabase;
using Game.Rendering;
using Gap_Filler.Core;
using Gap_Filler.Geometry;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using UnityEngine;

namespace Gap_Filler.Rendering
{
    /// <summary>
    /// Best-guess runtime renderer for placed Gap Filler meshes.
    /// Uses Unity GameObjects for immediate visual output.
    /// In-game material lookup is isolated in IGameMaterialResolver so we can swap to verified CS2 APIs.
    /// </summary>
    public sealed class GapFillerRuntimeMeshRenderer : IDisposable
    {
        private readonly Dictionary<int, GameObject> m_RootByShapeId = new Dictionary<int, GameObject>();
        private readonly Dictionary<string, Material> m_MaterialCache = new Dictionary<string, Material>();
        private readonly Dictionary<string, Texture2D> m_TextureCache = new Dictionary<string, Texture2D>();
        private readonly HashSet<Texture2D> m_OwnedTextures = new HashSet<Texture2D>();
        private readonly HashSet<string> m_MissingTextureWarnings = new HashSet<string>();
        private readonly HashSet<string> m_MaterialDebugLogged = new HashSet<string>();
        private readonly HashSet<string> m_TextureDebugLogged = new HashSet<string>();
        private readonly HashSet<string> m_TextureCandidateDebugLogged = new HashSet<string>();

        private readonly IGameMaterialResolver m_GameMaterialResolver;
        private readonly ManagedBatchSystem m_ManagedBatchSystem;
        private List<Texture2D> m_AllLoadedTextures;
        private bool m_TextureIndexBuilt;
        private bool m_TextureIndexLogged;

        public GapFillerRuntimeMeshRenderer(ManagedBatchSystem managedBatchSystem)
        {
            m_ManagedBatchSystem = managedBatchSystem;
            m_GameMaterialResolver = new AssetDatabaseMaterialResolver();
            Mod.log.Info("Gap Filler renderer: material filter revision r10 (accept medium-confidence texture matches).");
            CleanupStaleSceneObjects();
        }

        public void ClearAllShapes()
        {
            foreach (var kv in m_RootByShapeId)
            {
                if (kv.Value != null)
                {
                    UnityEngine.Object.Destroy(kv.Value);
                }
            }

            m_RootByShapeId.Clear();
        }

        public void RemoveShape(int shapeId)
        {
            if (shapeId <= 0)
            {
                return;
            }

            if (!m_RootByShapeId.TryGetValue(shapeId, out var root))
            {
                return;
            }

            if (root != null)
            {
                UnityEngine.Object.Destroy(root);
            }

            m_RootByShapeId.Remove(shapeId);
        }

        public void UpsertShape(int shapeId, GapFillerShapeSettings settings, GapFillerMeshData meshData)
        {
            if (shapeId <= 0 || settings == null || meshData == null || meshData.Vertices.Count == 0)
            {
                return;
            }

            try
            {
                if (!m_RootByShapeId.TryGetValue(shapeId, out var root) || root == null)
                {
                    root = new GameObject($"GapFiller_{shapeId}");
                    root.hideFlags = HideFlags.DontSave;
                    root.AddComponent<MeshFilter>();
                    root.AddComponent<MeshRenderer>();
                    m_RootByShapeId[shapeId] = root;
                }

                var filter = root.GetComponent<MeshFilter>();
                var renderer = root.GetComponent<MeshRenderer>();
                if (filter == null || renderer == null)
                {
                    return;
                }

                if (filter.sharedMesh != null)
                {
                    UnityEngine.Object.Destroy(filter.sharedMesh);
                }

                var (mesh, hasTop, hasBottom) = BuildUnityMeshWithSubmeshes(meshData);
                filter.sharedMesh = mesh;
                TryApplyMeshCollider(root, mesh);

                var materials = new List<Material>(3)
                {
                    ResolveMaterial(settings.WallMaterialId, MaterialSlot.Wall)
                };
                if (hasTop)
                {
                    materials.Add(ResolveMaterial(settings.TopMaterialId, MaterialSlot.Top));
                }
                if (hasBottom)
                {
                    var bottomId = string.IsNullOrWhiteSpace(settings.BottomMaterialId) ? settings.WallMaterialId : settings.BottomMaterialId;
                    materials.Add(ResolveMaterial(bottomId, MaterialSlot.Bottom));
                }

                renderer.sharedMaterials = materials.ToArray();
            }
            catch (Exception ex)
            {
                Mod.log.Warn($"Gap Filler renderer: failed to upsert shape {shapeId}: {ex.Message}");
            }
        }

        private static void TryApplyMeshCollider(GameObject root, Mesh mesh)
        {
            if (root == null || mesh == null)
            {
                return;
            }

            try
            {
                var meshColliderType = Type.GetType("UnityEngine.MeshCollider, UnityEngine.PhysicsModule");
                if (meshColliderType == null)
                {
                    return;
                }

                var collider = root.GetComponent(meshColliderType) ?? root.AddComponent(meshColliderType);
                if (collider == null)
                {
                    return;
                }

                var sharedMeshProp = meshColliderType.GetProperty("sharedMesh");
                sharedMeshProp?.SetValue(collider, null, null);
                sharedMeshProp?.SetValue(collider, mesh, null);

                var convexProp = meshColliderType.GetProperty("convex");
                if (convexProp != null && convexProp.CanWrite)
                {
                    convexProp.SetValue(collider, false, null);
                }
            }
            catch (Exception ex)
            {
                Mod.log.Warn($"Gap Filler renderer: failed to apply mesh collider: {ex.Message}");
            }
        }

        public void Dispose()
        {
            foreach (var kv in m_RootByShapeId)
            {
                if (kv.Value != null)
                {
                    UnityEngine.Object.Destroy(kv.Value);
                }
            }
            m_RootByShapeId.Clear();

            foreach (var kv in m_MaterialCache)
            {
                if (kv.Value != null)
                {
                    UnityEngine.Object.Destroy(kv.Value);
                }
            }
            m_MaterialCache.Clear();

            foreach (var kv in m_TextureCache)
            {
                if (kv.Value != null && m_OwnedTextures.Contains(kv.Value))
                {
                    UnityEngine.Object.Destroy(kv.Value);
                }
            }
            m_TextureCache.Clear();
            m_OwnedTextures.Clear();
            m_MissingTextureWarnings.Clear();
            m_MaterialDebugLogged.Clear();
            m_TextureDebugLogged.Clear();
            m_TextureCandidateDebugLogged.Clear();
        }

        private static void CleanupStaleSceneObjects()
        {
            try
            {
                var all = Resources.FindObjectsOfTypeAll<GameObject>();
                if (all == null || all.Length == 0)
                {
                    return;
                }

                var removed = 0;
                for (var i = 0; i < all.Length; i++)
                {
                    var go = all[i];
                    if (go == null)
                    {
                        continue;
                    }

                    if (!go.name.StartsWith("GapFiller_", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    UnityEngine.Object.Destroy(go);
                    removed++;
                }

                if (removed > 0)
                {
                    Mod.log.Info($"Gap Filler renderer: removed {removed} stale runtime objects on startup.");
                }
            }
            catch (Exception ex)
            {
                Mod.log.Warn($"Gap Filler renderer: stale object cleanup failed: {ex.Message}");
            }
        }

        private (Mesh mesh, bool hasTop, bool hasBottom) BuildUnityMeshWithSubmeshes(GapFillerMeshData data)
        {
            var wallTriangles = new List<int>();
            var topTriangles = new List<int>();
            var bottomTriangles = new List<int>();

            for (var i = 0; i < data.Triangles.Count; i += 3)
            {
                var i0 = data.Triangles[i + 0];
                var i1 = data.Triangles[i + 1];
                var i2 = data.Triangles[i + 2];

                var ny = (data.Normals[i0].y + data.Normals[i1].y + data.Normals[i2].y) / 3f;
                if (ny > 0.75f)
                {
                    topTriangles.Add(i0);
                    topTriangles.Add(i1);
                    topTriangles.Add(i2);
                }
                else if (ny < -0.75f)
                {
                    bottomTriangles.Add(i0);
                    bottomTriangles.Add(i1);
                    bottomTriangles.Add(i2);
                }
                else
                {
                    wallTriangles.Add(i0);
                    wallTriangles.Add(i1);
                    wallTriangles.Add(i2);
                }
            }

            var mesh = new Mesh
            {
                name = "GapFillerMesh",
                indexFormat = data.Vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16
            };
            mesh.SetVertices(data.Vertices);
            mesh.SetNormals(data.Normals);
            mesh.SetUVs(0, data.UV);

            var hasTop = topTriangles.Count > 0;
            var hasBottom = bottomTriangles.Count > 0;
            var subMeshCount = 1 + (hasTop ? 1 : 0) + (hasBottom ? 1 : 0);
            mesh.subMeshCount = subMeshCount;

            var sub = 0;
            mesh.SetTriangles(wallTriangles, sub++, true);
            if (hasTop)
            {
                mesh.SetTriangles(topTriangles, sub++, true);
            }
            if (hasBottom)
            {
                mesh.SetTriangles(bottomTriangles, sub, true);
            }

            mesh.RecalculateBounds();
            return (mesh, hasTop, hasBottom);
        }

        private Material ResolveMaterial(string materialId, MaterialSlot slot)
        {
            var key = $"{slot}:{(string.IsNullOrWhiteSpace(materialId) ? "default" : materialId)}";
            if (m_MaterialCache.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            var resolvedId = string.IsNullOrWhiteSpace(materialId) ? GetDefaultMaterialId(slot) : materialId;
            var gameMaterial = m_GameMaterialResolver.TryResolveMaterial(resolvedId, slot);
            if (gameMaterial != null)
            {
                if (IsRejectedSourceMaterial(gameMaterial))
                {
                    Mod.log.Info($"Gap Filler renderer: rejected resolved material '{gameMaterial.name}' for id '{resolvedId}' due to non-world shader.");
                    gameMaterial = null;
                }
            }

            if (gameMaterial != null)
            {
                var sourceAlbedo2D = GetFirstTexture2D(gameMaterial, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap", "_Snow_BaseColorMap", "_DetailAlbedoMap");
                if (sourceAlbedo2D == null)
                {
                    Mod.log.Info($"Gap Filler renderer: resolved material '{gameMaterial.name}' for id '{resolvedId}' has no usable Texture2D albedo; falling back to texture resolver.");
                    gameMaterial = null;
                }
            }

            if (gameMaterial != null)
            {
                LogMaterialTextureStateOnce(resolvedId, gameMaterial);

                // Convert CS2 game materials (often decals/batch-only shaders) to mesh-safe lit materials.
                var converted = CreateMeshCompatibleMaterial(gameMaterial, key, slot, resolvedId);
                if (converted != null)
                {
                    // Accept converted materials only if they carry a usable 2D texture.
                    var convertedTexture = converted.mainTexture as Texture2D;
                    if (convertedTexture != null)
                    {
                        m_MaterialCache[key] = converted;
                        return converted;
                    }

                    UnityEngine.Object.Destroy(converted);
                }
            }

            var texture = ResolveTexture(resolvedId, slot);
            var shader = texture != null
                ? (
                    Shader.Find("Universal Render Pipeline/Lit") ??
                    Shader.Find("Standard") ??
                    Shader.Find("HDRP/Lit") ??
                    Shader.Find("Unlit/Texture"))
                : (
                    Shader.Find("Unlit/Color") ??
                    Shader.Find("Universal Render Pipeline/Unlit") ??
                    Shader.Find("Unlit/Texture") ??
                    Shader.Find("Standard") ??
                    Shader.Find("Universal Render Pipeline/Lit") ??
                    Shader.Find("HDRP/Lit"));
            if (shader == null)
            {
                throw new InvalidOperationException("No usable shader found for Gap Filler runtime material.");
            }

            var tint = ResolveTint(resolvedId, slot);
            var material = new Material(shader)
            {
                name = $"GapFiller_{key}",
                color = tint,
            };
            ApplyBaseColor(material, tint);

            if (texture != null)
            {
                material.mainTexture = texture;
                material.mainTextureScale = GetTextureScale(slot);
                material.color = Color.white;
                ApplyBaseColor(material, Color.white);
            }
            else
            {
                // Deliberate non-checker fallback to avoid debug-looking output.
                material.mainTexture = null;
            }

            m_MaterialCache[key] = material;
            return material;
        }

        private static bool IsRejectedSourceMaterial(Material material)
        {
            if (material == null)
            {
                return true;
            }

            var materialName = material.name ?? string.Empty;
            var shaderName = material.shader != null ? material.shader.name : string.Empty;
            if (shaderName.Length == 0)
            {
                return true;
            }

            if (shaderName.IndexOf("Coherent", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (shaderName.IndexOf("ViewShader", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (shaderName.IndexOf("UI", StringComparison.OrdinalIgnoreCase) >= 0 ||
                shaderName.IndexOf("Notification", StringComparison.OrdinalIgnoreCase) >= 0 ||
                shaderName.IndexOf("TextMeshPro", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (materialName.IndexOf("Coherent", StringComparison.OrdinalIgnoreCase) >= 0 ||
                materialName.IndexOf("Notification", StringComparison.OrdinalIgnoreCase) >= 0 ||
                materialName.IndexOf("TextMeshPro", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return false;
        }

        private Material PrepareMaterialWithManagedBatchSystem(Material sourceMaterial)
        {
            if (m_ManagedBatchSystem == null || sourceMaterial == null)
            {
                return null;
            }

            try
            {
                var mbsType = m_ManagedBatchSystem.GetType();
                var createMaterial = mbsType.GetMethod(
                    "CreateMaterial",
                    BindingFlags.Instance | BindingFlags.NonPublic,
                    binder: null,
                    types: new[] { typeof(SurfaceAsset), typeof(Material), mbsType.GetNestedType("MaterialKey", BindingFlags.NonPublic | BindingFlags.Public) },
                    modifiers: null);

                if (createMaterial == null)
                {
                    return null;
                }

                var keyType = mbsType.GetNestedType("MaterialKey", BindingFlags.NonPublic | BindingFlags.Public);
                if (keyType == null)
                {
                    return null;
                }

                var key = Activator.CreateInstance(keyType);
                if (key == null)
                {
                    return null;
                }

                var initFromMaterial = keyType.GetMethod(
                    "Initialize",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    binder: null,
                    types: new[] { typeof(Material) },
                    modifiers: null);

                if (initFromMaterial == null)
                {
                    return null;
                }

                initFromMaterial.Invoke(key, new object[] { sourceMaterial });

                // We do not have a SurfaceAsset for custom geometry yet; pass null and let key drive setup.
                var created = createMaterial.Invoke(m_ManagedBatchSystem, new object[] { null, sourceMaterial, key }) as Material;
                return created;
            }
            catch (Exception ex)
            {
                Mod.log.Warn($"Gap Filler renderer: ManagedBatch material prep failed for '{sourceMaterial.name}': {ex.Message}");
                return null;
            }
        }

        private Material CreateMeshCompatibleMaterial(Material source, string cacheKey, MaterialSlot slot, string requestedMaterialId)
        {
            if (source == null)
            {
                return null;
            }

            var fallbackShader =
                Shader.Find("Universal Render Pipeline/Lit") ??
                Shader.Find("Standard") ??
                Shader.Find("HDRP/Lit") ??
                Shader.Find("Unlit/Texture");
            if (fallbackShader == null)
            {
                return null;
            }

            var mat = new Material(fallbackShader)
            {
                name = $"GapFiller_{cacheKey}_Converted",
                color = ResolveTint(string.IsNullOrWhiteSpace(requestedMaterialId) ? GetDefaultMaterialId(slot) : requestedMaterialId, slot),
                doubleSidedGI = true,
                renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry
            };

            // Pull textures from common CS2/Unity property names.
            var baseTex = GetFirstTexture2D(source, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap", "_Snow_BaseColorMap", "_DetailAlbedoMap");
            var normalTex = GetFirstTexture2D(source, "_NormalMap", "_BumpMap", "_Snow_Normal");
            var maskTex = GetFirstTexture2D(source, "_MaskMap", "_MetallicGlossMap");

            SetTextureIfPresent(mat, "_BaseMap", baseTex);
            SetTextureIfPresent(mat, "_MainTex", baseTex);
            SetTextureIfPresent(mat, "_BumpMap", normalTex);
            SetTextureIfPresent(mat, "_MetallicGlossMap", maskTex);

            if (baseTex != null)
            {
                // Keep an ID tint for overlay-like sources to avoid white-out.
                var sourceShader = source.shader != null ? source.shader.name : string.Empty;
                var isOverlayLike = sourceShader.IndexOf("Overlay", StringComparison.OrdinalIgnoreCase) >= 0;
                mat.color = isOverlayLike
                    ? ResolveTint(string.IsNullOrWhiteSpace(requestedMaterialId) ? GetDefaultMaterialId(slot) : requestedMaterialId, slot)
                    : Color.white;
                mat.mainTextureScale = GetTextureScale(slot);
            }

            // Ensure walls are visible from either side while winding settles.
            TrySetInt(mat, "_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            TrySetInt(mat, "_Surface", 0); // Opaque in URP-style shaders.
            TrySetInt(mat, "_ZWrite", 1);
            mat.enableInstancing = true;

            return mat;
        }

        private static Texture2D GetFirstTexture2D(Material source, params string[] names)
        {
            if (source == null || names == null)
            {
                return null;
            }

            for (var i = 0; i < names.Length; i++)
            {
                var name = names[i];
                if (!source.HasProperty(name))
                {
                    continue;
                }

                var texture = source.GetTexture(name) as Texture2D;
                if (texture != null)
                {
                    return texture;
                }
            }

            return null;
        }

        private static void SetTextureIfPresent(Material material, string propertyName, Texture texture)
        {
            if (material == null || texture == null || string.IsNullOrWhiteSpace(propertyName))
            {
                return;
            }

            if (!material.HasProperty(propertyName))
            {
                return;
            }

            material.SetTexture(propertyName, texture);
        }

        private static void TrySetInt(Material material, string propertyName, int value)
        {
            if (material == null || string.IsNullOrWhiteSpace(propertyName))
            {
                return;
            }

            if (!material.HasProperty(propertyName))
            {
                return;
            }

            material.SetInt(propertyName, value);
        }

        private static void ApplyBaseColor(Material material, Color color)
        {
            if (material == null)
            {
                return;
            }

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
        }

        private Texture2D ResolveTexture(string materialId, MaterialSlot slot)
        {
            var cacheKey = $"{slot}:{materialId}";
            if (m_TextureCache.TryGetValue(cacheKey, out var cached) && cached != null)
            {
                return cached;
            }

            var fileTexture = TryLoadTextureFromModFolder(materialId);
            if (fileTexture != null)
            {
                m_TextureCache[cacheKey] = fileTexture;
                m_OwnedTextures.Add(fileTexture);
                Mod.log.Info($"Gap Filler renderer: loaded texture for {cacheKey} from mod files.");
                return fileTexture;
            }

            var gameTexture = TryResolveTextureFromLoadedAssets(materialId, slot);
            if (gameTexture != null)
            {
                m_TextureCache[cacheKey] = gameTexture;
                LogTextureMatchOnce(cacheKey, gameTexture);
                return gameTexture;
            }

            if (m_MissingTextureWarnings.Add(cacheKey))
            {
                Mod.log.Warn($"Gap Filler renderer: no texture found for {cacheKey}. Using flat material fallback.");
            }

            return null;
        }

        private static string GetDefaultMaterialId(MaterialSlot slot)
        {
            return slot == MaterialSlot.Top ? "default_top" : "default_wall";
        }

        private static Vector2 GetTextureScale(MaterialSlot slot)
        {
            switch (slot)
            {
                case MaterialSlot.Top:
                    return new Vector2(0.2f, 0.2f);
                case MaterialSlot.Bottom:
                    return new Vector2(0.25f, 0.25f);
                default:
                    return new Vector2(0.25f, 0.25f);
            }
        }

        private static Color ResolveTint(string id, MaterialSlot slot)
        {
            switch (id)
            {
                case "concrete_01":
                    return new Color(0.70f, 0.72f, 0.74f, 1f);
                case "brick_01":
                    return new Color(0.62f, 0.28f, 0.22f, 1f);
                case "concrete_slab":
                    return new Color(0.62f, 0.64f, 0.66f, 1f);
                case "asphalt_01":
                    return new Color(0.24f, 0.26f, 0.28f, 1f);
                default:
                    return slot == MaterialSlot.Top
                        ? new Color(0.56f, 0.58f, 0.60f, 1f)
                        : new Color(0.53f, 0.56f, 0.60f, 1f);
            }
        }

        private Texture2D TryResolveTextureFromLoadedAssets(string materialId, MaterialSlot slot)
        {
            if (!m_TextureIndexBuilt)
            {
                m_TextureIndexBuilt = true;
                m_AllLoadedTextures = BuildLoadedTextureIndex();
                if (!m_TextureIndexLogged)
                {
                    m_TextureIndexLogged = true;
                    var sample = m_AllLoadedTextures != null
                        ? string.Join(", ", m_AllLoadedTextures.Take(8).Select(t => t != null ? t.name : "<null>"))
                        : string.Empty;
                    Mod.log.Info($"Gap Filler renderer: indexed {(m_AllLoadedTextures != null ? m_AllLoadedTextures.Count : 0)} loaded textures. sample=[{sample}]");
                }
            }

            if (m_AllLoadedTextures == null || m_AllLoadedTextures.Count == 0)
            {
                return null;
            }

            var tokens = GetTextureSearchTokens(materialId, slot);
            Texture2D best = null;
            var bestScore = int.MinValue;
            var candidates = new List<(Texture2D texture, int score)>(16);
            for (var i = 0; i < m_AllLoadedTextures.Count; i++)
            {
                var texture = m_AllLoadedTextures[i];
                if (!IsWorldLikeTexture(texture))
                {
                    continue;
                }

                var score = ScoreTexture(texture, tokens, slot);
                if (score > 0)
                {
                    candidates.Add((texture, score));
                }
                if (score > bestScore)
                {
                    best = texture;
                    bestScore = score;
                }
            }

            if (bestScore < 55)
            {
                LogTopTextureCandidatesOnce(materialId, slot, candidates);
            }

            // Accept medium-confidence matches; current CS2 runtime texture names often only score 30-40
            // for valid world albedo maps like Concrete01_BaseColor.
            return bestScore >= 25 ? best : null;
        }

        private static List<Texture2D> BuildLoadedTextureIndex()
        {
            try
            {
                var all = Resources.FindObjectsOfTypeAll<Texture2D>();
                if (all == null || all.Length == 0)
                {
                    return new List<Texture2D>(0);
                }

                return all
                    .Where(t => t != null)
                    .GroupBy(t => t.GetInstanceID())
                    .Select(g => g.First())
                    .ToList();
            }
            catch (Exception ex)
            {
                Mod.log.Warn($"Gap Filler renderer: loaded texture scan failed: {ex.Message}");
                return new List<Texture2D>(0);
            }
        }

        private static bool IsWorldLikeTexture(Texture2D texture)
        {
            if (texture == null)
            {
                return false;
            }

            if (texture.width < 64 || texture.height < 64)
            {
                return false;
            }

            var name = texture.name ?? string.Empty;
            if (name.Length == 0)
            {
                return false;
            }

            if (name.IndexOf("icon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("ui", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("notification", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("textmeshpro", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("distancefield", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("font", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("glyph", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("cursor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("roadname", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("underground", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            return true;
        }

        private static string[] GetTextureSearchTokens(string materialId, MaterialSlot slot)
        {
            var id = (materialId ?? string.Empty).Trim().ToLowerInvariant();

            if (id.Contains("brick")) return new[] { "brick", "cladding", "facade" };
            if (id.Contains("stone")) return new[] { "stone", "rock", "masonry" };
            if (id.Contains("plaster")) return new[] { "plaster", "stucco", "wall" };
            if (id.Contains("metal")) return new[] { "metal", "panel", "sheet" };
            if (id.Contains("wood")) return new[] { "wood", "timber", "board" };
            if (id.Contains("asphalt")) return new[] { "asphalt", "road", "pavement" };
            if (id.Contains("concrete")) return new[] { "concrete", "cement", "wall" };
            if (id.Contains("top")) return new[] { "roof", "concrete", "asphalt" };

            return slot == MaterialSlot.Top
                ? new[] { "roof", "concrete", "asphalt", "pavement" }
                : new[] { "concrete", "brick", "stone", "plaster", "metal", "wood", "wall" };
        }

        private static int ScoreTexture(Texture2D texture, string[] tokens, MaterialSlot slot)
        {
            if (texture == null)
            {
                return int.MinValue;
            }

            var name = (texture.name ?? string.Empty).ToLowerInvariant();
            var score = 0;
            for (var i = 0; i < tokens.Length; i++)
            {
                var token = tokens[i];
                if (!string.IsNullOrWhiteSpace(token) && name.Contains(token))
                {
                    score += 30;
                }
            }

            if (slot == MaterialSlot.Top)
            {
                if (name.Contains("roof") || name.Contains("asphalt") || name.Contains("concrete"))
                {
                    score += 10;
                }
            }
            else if (name.Contains("wall") || name.Contains("facade") || name.Contains("cladding"))
            {
                score += 10;
            }

            if (name.Contains("normal") || name.Contains("_n") || name.EndsWith("n"))
            {
                score -= 40;
            }

            if (name.Contains("mask") || name.Contains("metallic") || name.Contains("smooth"))
            {
                score -= 35;
            }

            return score;
        }

        private void LogTextureMatchOnce(string cacheKey, Texture2D texture)
        {
            if (texture == null)
            {
                return;
            }

            var key = $"{cacheKey}:{texture.GetInstanceID()}";
            if (!m_TextureDebugLogged.Add(key))
            {
                return;
            }

            Mod.log.Info($"Gap Filler renderer: resolved loaded texture for {cacheKey} -> '{texture.name}' ({texture.width}x{texture.height}).");
        }

        private void LogTopTextureCandidatesOnce(string materialId, MaterialSlot slot, List<(Texture2D texture, int score)> candidates)
        {
            var key = $"{slot}:{materialId}";
            if (!m_TextureCandidateDebugLogged.Add(key))
            {
                return;
            }

            if (candidates == null || candidates.Count == 0)
            {
                Mod.log.Info($"Gap Filler renderer: texture candidates for {key}: none scored above zero.");
                return;
            }

            var top = candidates
                .OrderByDescending(x => x.score)
                .Take(8)
                .Select(x => $"{x.texture.name}({x.score})");
            Mod.log.Info($"Gap Filler renderer: texture candidates for {key}: [{string.Join(", ", top)}]");
        }

        private static Texture2D TryLoadTextureFromModFolder(string materialId)
        {
            if (string.IsNullOrWhiteSpace(Mod.ModPath))
            {
                return null;
            }

            var candidates = new[]
            {
                Path.Combine(Mod.ModPath, "Textures", materialId + ".png"),
                Path.Combine(Mod.ModPath, "textures", materialId + ".png"),
                Path.Combine(Mod.ModPath, "Assets", "Textures", materialId + ".png"),
            };

            foreach (var path in candidates)
            {
                if (!File.Exists(path))
                {
                    continue;
                }

                var bytes = File.ReadAllBytes(path);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = $"GapFiller_{materialId}",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Bilinear
                };

                if (!TryLoadPngIntoTexture(texture, bytes))
                {
                    UnityEngine.Object.Destroy(texture);
                    continue;
                }

                return texture;
            }

            return null;
        }

        private enum MaterialSlot
        {
            Wall,
            Top,
            Bottom
        }

        private static bool TryLoadPngIntoTexture(Texture2D texture, byte[] bytes)
        {
            if (texture == null || bytes == null || bytes.Length == 0)
            {
                return false;
            }

            try
            {
                var imageConversionType = Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule");
                if (imageConversionType == null)
                {
                    return false;
                }

                var method = imageConversionType.GetMethod(
                    "LoadImage",
                    BindingFlags.Public | BindingFlags.Static,
                    binder: null,
                    types: new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) },
                    modifiers: null);

                if (method == null)
                {
                    return false;
                }

                var loaded = method.Invoke(null, new object[] { texture, bytes, false });
                return loaded is bool ok && ok;
            }
            catch
            {
                return false;
            }
        }

        private void LogMaterialTextureStateOnce(string materialId, Material material)
        {
            if (material == null || string.IsNullOrWhiteSpace(materialId))
            {
                return;
            }

            var key = $"{materialId}:{material.name}";
            if (!m_MaterialDebugLogged.Add(key))
            {
                return;
            }

            try
            {
                var shader = material.shader;
                var shaderName = shader != null ? shader.name : "<null-shader>";
                var mainTextureState = material.mainTexture != null ? "set" : "null";

                var slots = new List<string>();
                if (shader != null)
                {
                    var propCount = shader.GetPropertyCount();
                    for (var i = 0; i < propCount; i++)
                    {
                        if (shader.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Texture)
                        {
                            continue;
                        }

                        var prop = shader.GetPropertyName(i);
                        var tex = material.GetTexture(prop);
                        slots.Add($"{prop}={(tex != null ? "set" : "null")}");
                    }
                }

                Mod.log.Info(
                    $"Gap Filler renderer: material debug id='{materialId}', name='{material.name}', shader='{shaderName}', mainTexture={mainTextureState}, textureProps=[{string.Join(", ", slots)}]");
            }
            catch (Exception ex)
            {
                Mod.log.Warn($"Gap Filler renderer: material debug failed for '{materialId}': {ex.Message}");
            }
        }

        private interface IGameMaterialResolver
        {
            Material TryResolveMaterial(string materialId, MaterialSlot slot);
        }

        /// <summary>
        /// Best-effort resolver using CS2 AssetDatabase material library.
        /// This is a best-guess implementation that can be swapped if CS2 internals change.
        /// </summary>
        private sealed class AssetDatabaseMaterialResolver : IGameMaterialResolver
        {
            private List<Material> m_AllMaterials;
            private bool m_Indexed;
            private bool m_SourceCountsLogged;

            public Material TryResolveMaterial(string materialId, MaterialSlot slot)
            {
                if (string.IsNullOrWhiteSpace(materialId))
                {
                    return null;
                }

                try
                {
                    var library = AssetDatabase.global?.resources?.materialLibrary;
                    if (library == null)
                    {
                        return null;
                    }

                    // Fast path through public API.
                    var direct = library.GetMaterial(materialId);
                    if (direct != null)
                    {
                        if (IsMeshFriendlyMaterial(direct) && HasUsableAlbedoTexture(direct))
                        {
                            return direct;
                        }

                        Mod.log.Info(
                            $"Gap Filler renderer: ignored direct material '{direct.name}' ({(direct.shader != null ? direct.shader.name : "<null-shader>")}) for id '{materialId}' because it is not renderable/textured for mesh use.");
                    }

                    // Build best-effort searchable index from internal list once.
                    if (!m_Indexed)
                    {
                        m_Indexed = true;
                        var fromLibrary = ExtractAllMaterials(library);
                        m_AllMaterials = new List<Material>(fromLibrary);
                        var resources = AssetDatabase.global?.resources;
                        var mapCount = 0;
                        var prefabMapCount = 0;
                        var unityLoadedCount = 0;
                        if (resources != null)
                        {
                            mapCount = AppendMaterialsFromUnityObjectsMap(m_AllMaterials, resources.unityObjectsMap);
                            prefabMapCount = AppendMaterialsFromUnityObjectsMap(m_AllMaterials, resources.prefabsMap);
                        }
                        unityLoadedCount = AppendMaterialsFromLoadedUnityMaterials(m_AllMaterials);
                        m_AllMaterials = m_AllMaterials
                            .Where(m => m != null)
                            .GroupBy(m => m.GetInstanceID())
                            .Select(g => g.First())
                            .ToList();
                        if (!m_SourceCountsLogged)
                        {
                            m_SourceCountsLogged = true;
                            Mod.log.Info($"Gap Filler renderer: material sources library={fromLibrary.Count}, unityObjectsMap={mapCount}, prefabsMap={prefabMapCount}, unityLoaded={unityLoadedCount}");
                            var sample = string.Join(", ", m_AllMaterials.Take(8).Select(m => m != null ? m.name : "<null>"));
                            Mod.log.Info($"Gap Filler renderer: material sample [{sample}]");
                        }
                        Mod.log.Info($"Gap Filler renderer: indexed {m_AllMaterials.Count} in-game materials.");
                    }

                    if (m_AllMaterials == null || m_AllMaterials.Count == 0)
                    {
                        return null;
                    }

                    var id = materialId.Trim();
                    var normalized = Normalize(id);

                    // 1) Exact name
                    var exact = m_AllMaterials.FirstOrDefault(m => IsMeshFriendlyMaterial(m) && string.Equals(m.name, id, StringComparison.OrdinalIgnoreCase));
                    if (exact != null)
                    {
                        return exact;
                    }

                    // 2) Normalized exact name
                    var normalizedExact = m_AllMaterials.FirstOrDefault(m => IsMeshFriendlyMaterial(m) && string.Equals(Normalize(m.name), normalized, StringComparison.OrdinalIgnoreCase));
                    if (normalizedExact != null)
                    {
                        return normalizedExact;
                    }

                    // 3) Keyword-guided fuzzy search for known UI ids.
                    var tokens = GetSearchTokens(id, slot);
                    var best = PickBestMaterialMatch(m_AllMaterials, tokens, slot);
                    if (best != null)
                    {
                        return best;
                    }

                    // 4) Slot fallback: pick a generic game material instead of synthetic checker.
                    return PickSlotFallback(slot, m_AllMaterials);
                }
                catch (Exception ex)
                {
                    Mod.log.Warn($"Gap Filler renderer: material resolver failed for '{materialId}': {ex.Message}");
                    return null;
                }
            }

            private static List<Material> ExtractAllMaterials(MaterialLibrary library)
            {
                var result = new List<Material>();
                TryExtractMaterialsFromObject(library, result);

                var libraryType = typeof(MaterialLibrary);
                var fields = libraryType.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                foreach (var field in fields)
                {
                    if (field == null)
                    {
                        continue;
                    }

                    object value = null;
                    try { value = field.GetValue(library); } catch { }
                    TryExtractMaterialsFromObject(value, result);
                }

                var props = libraryType.GetProperties(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                foreach (var prop in props)
                {
                    if (prop == null || !prop.CanRead || prop.GetIndexParameters().Length > 0)
                    {
                        continue;
                    }

                    object value = null;
                    try { value = prop.GetValue(library, null); } catch { }
                    TryExtractMaterialsFromObject(value, result);
                }

                return result;
            }

            private static void TryExtractMaterialsFromObject(object source, List<Material> target)
            {
                if (source == null || target == null)
                {
                    return;
                }

                if (source is Material single)
                {
                    target.Add(single);
                    return;
                }

                if (!(source is IEnumerable enumerable))
                {
                    return;
                }

                foreach (var entry in enumerable)
                {
                    if (entry == null)
                    {
                        continue;
                    }

                    if (entry is Material direct)
                    {
                        target.Add(direct);
                        continue;
                    }

                    var entryType = entry.GetType();
                    var materialField =
                        entryType.GetField("m_Material", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) ??
                        entryType.GetField("material", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) ??
                        entryType.GetField("Value", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

                    if (materialField != null)
                    {
                        var material = materialField.GetValue(entry) as Material;
                        if (material != null)
                        {
                            target.Add(material);
                            continue;
                        }
                    }

                    var materialProp =
                        entryType.GetProperty("Material", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) ??
                        entryType.GetProperty("material", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) ??
                        entryType.GetProperty("Value", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

                    if (materialProp != null && materialProp.CanRead)
                    {
                        Material material = null;
                        try { material = materialProp.GetValue(entry, null) as Material; } catch { }
                        if (material != null)
                        {
                            target.Add(material);
                        }
                    }
                }
            }

            private static int AppendMaterialsFromUnityObjectsMap(List<Material> target, UnityObjectsMap map)
            {
                if (target == null || map == null)
                {
                    return 0;
                }

                var added = 0;
                try
                {
                    foreach (var entry in (IEnumerable)map)
                    {
                        if (entry == null)
                        {
                            continue;
                        }

                        // UnityObjectsMap entry shape is internal; reflect best-effort.
                        var entryType = entry.GetType();
                        var objectField =
                            entryType.GetField("m_Object", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) ??
                            entryType.GetField("object", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) ??
                            entryType.GetField("Value", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

                        if (objectField != null)
                        {
                            var value = objectField.GetValue(entry);
                            if (value is Material matA)
                            {
                                target.Add(matA);
                                added++;
                                continue;
                            }
                        }

                        var objectProp =
                            entryType.GetProperty("Object", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) ??
                            entryType.GetProperty("Value", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

                        if (objectProp != null)
                        {
                            var value = objectProp.GetValue(entry, null);
                            if (value is Material matB)
                            {
                                target.Add(matB);
                                added++;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Mod.log.Warn($"Gap Filler renderer: unityObjectsMap extraction failed: {ex.Message}");
                }

                return added;
            }

            private static int AppendMaterialsFromLoadedUnityMaterials(List<Material> target)
            {
                if (target == null)
                {
                    return 0;
                }

                try
                {
                    var all = Resources.FindObjectsOfTypeAll<Material>();
                    if (all == null || all.Length == 0)
                    {
                        return 0;
                    }

                    var added = 0;
                    for (var i = 0; i < all.Length; i++)
                    {
                        var mat = all[i];
                        if (mat == null)
                        {
                            continue;
                        }

                        target.Add(mat);
                        added++;
                    }

                    return added;
                }
                catch (Exception ex)
                {
                    Mod.log.Warn($"Gap Filler renderer: loaded material scan failed: {ex.Message}");
                    return 0;
                }
            }

            private static string Normalize(string value)
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    return string.Empty;
                }

                return value.Replace(" ", string.Empty).Replace("_", string.Empty).Replace("-", string.Empty).ToLowerInvariant();
            }

            private static Material PickSlotFallback(MaterialSlot slot, List<Material> materials)
            {
                var keywords = slot == MaterialSlot.Top
                    ? new[] { "concrete", "asphalt", "roof", "road", "pavement" }
                    : new[] { "concrete", "brick", "stone", "plaster", "metal", "wood", "wall", "facade" };

                var best = PickBestMaterialMatch(materials, keywords, slot);
                if (best != null)
                {
                    return best;
                }

                var firstTextured = materials.FirstOrDefault(m => IsMeshFriendlyMaterial(m) && HasUsableAlbedoTexture(m));
                if (firstTextured != null)
                {
                    return firstTextured;
                }

                // Never return arbitrary material entries here; that causes random UI/text shaders
                // (icons, TMP atlases, net labels) to leak onto mesh geometry.
                return materials.FirstOrDefault(IsMeshFriendlyMaterial);
            }

            private static string[] GetSearchTokens(string materialId, MaterialSlot slot)
            {
                var id = Normalize(materialId);
                if (string.IsNullOrWhiteSpace(id))
                {
                    return slot == MaterialSlot.Top
                        ? new[] { "asphalt", "concrete", "road" }
                        : new[] { "concrete", "wall", "building" };
                }

                if (id.Contains("brick"))
                {
                    return new[] { "brick", "cladding", "facade", "building" };
                }

                if (id.Contains("concrete"))
                {
                    return new[] { "concrete", "cement", "plaster", "building" };
                }

                if (id.Contains("asphalt"))
                {
                    return new[] { "asphalt", "road", "pavement" };
                }

                if (id.Contains("defaultwall"))
                {
                    return new[] { "wall", "concrete", "building" };
                }

                if (id.Contains("defaulttop"))
                {
                    return new[] { "top", "roof", "concrete", "asphalt" };
                }

                return new[] { id };
            }

            private static bool IsMeshFriendlyMaterial(Material material)
            {
                if (material == null)
                {
                    return false;
                }

                var materialName = material.name ?? string.Empty;
                var shaderName = material.shader != null ? material.shader.name : string.Empty;
                var normalizedShader = Normalize(shaderName);
                var normalizedName = Normalize(materialName);

                if (materialName.IndexOf("Batch", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (shaderName.StartsWith("Hidden/", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (shaderName.IndexOf("Decal", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (shaderName.IndexOf("Area", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (shaderName.IndexOf("NetArrow", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (shaderName.IndexOf("NetName", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (shaderName.IndexOf("SurfaceOverlay", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (shaderName.IndexOf("Notification", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (shaderName.IndexOf("Coherent", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (shaderName.IndexOf("ViewShader", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (shaderName.IndexOf("Icon", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (shaderName.IndexOf("UI", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (shaderName.IndexOf("TextMeshPro", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (shaderName.IndexOf("Distance Field", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (materialName.IndexOf("Notification", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (materialName.IndexOf("Coherent", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (materialName.IndexOf("Icon", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (materialName.IndexOf("Road Name", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (materialName.IndexOf("underground names", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (materialName.IndexOf("TextMeshPro", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (materialName.IndexOf("Distance Field", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (materialName.IndexOf("font", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                if (normalizedShader.Contains("terraincascade") || normalizedName.Contains("buildinglot"))
                {
                    return false;
                }

                return true;
            }

            private static Material PickBestMaterialMatch(List<Material> materials, string[] tokens, MaterialSlot slot)
            {
                if (materials == null || materials.Count == 0 || tokens == null || tokens.Length == 0)
                {
                    return null;
                }

                Material best = null;
                var bestScore = int.MinValue;
                for (var i = 0; i < materials.Count; i++)
                {
                    var material = materials[i];
                    if (!IsMeshFriendlyMaterial(material))
                    {
                        continue;
                    }

                    var score = ScoreMaterial(material, tokens, slot);
                    if (score > bestScore)
                    {
                        best = material;
                        bestScore = score;
                    }
                }

                // Gate out low-confidence matches so we fall back to safe non-game materials
                // instead of attaching arbitrary UI/debug atlases.
                return bestScore >= 45 ? best : null;
            }

            private static int ScoreMaterial(Material material, string[] tokens, MaterialSlot slot)
            {
                if (material == null)
                {
                    return int.MinValue;
                }

                var name = Normalize(material.name);
                var shaderName = Normalize(material.shader != null ? material.shader.name : string.Empty);
                var score = 0;

                for (var i = 0; i < tokens.Length; i++)
                {
                    var token = tokens[i];
                    if (string.IsNullOrWhiteSpace(token))
                    {
                        continue;
                    }

                    if (name.Contains(token))
                    {
                        score += 40;
                    }

                    if (shaderName.Contains(token))
                    {
                        score += 15;
                    }
                }

                if (HasUsableAlbedoTexture(material))
                {
                    score += 60;
                }

                if (HasTexture(material, "_NormalMap") || HasTexture(material, "_BumpMap"))
                {
                    score += 8;
                }

                if (slot == MaterialSlot.Top)
                {
                    if (name.Contains("roof") || name.Contains("concrete") || name.Contains("asphalt"))
                    {
                        score += 8;
                    }
                }
                else
                {
                    if (name.Contains("wall") || name.Contains("facade") || name.Contains("cladding"))
                    {
                        score += 8;
                    }
                }

                if (name.Contains("icon") || name.Contains("notification") || shaderName.Contains("icon") || shaderName.Contains("notification"))
                {
                    score -= 120;
                }

                if (name.Contains("coherent") || shaderName.Contains("coherent") || shaderName.Contains("viewshader"))
                {
                    score -= 220;
                }

                if (name.Contains("textmeshpro") || shaderName.Contains("textmeshpro") || name.Contains("distancefield") || shaderName.Contains("distancefield"))
                {
                    score -= 180;
                }

                if (name.Contains("font") || name.Contains("glyph") || name.Contains("spriteatlas") || shaderName.Contains("font"))
                {
                    score -= 140;
                }

                return score;
            }

            private static bool HasUsableAlbedoTexture(Material material)
            {
                return HasTexture(material, "_BaseColorMap")
                    || HasTexture(material, "_BaseMap")
                    || HasTexture(material, "_MainTex")
                    || HasTexture(material, "_AlbedoMap");
            }

            private static bool HasTexture(Material material, string propertyName)
            {
                if (material == null || string.IsNullOrWhiteSpace(propertyName))
                {
                    return false;
                }

                return material.HasProperty(propertyName) && material.GetTexture(propertyName) != null;
            }
        }

        private sealed class NoopGameMaterialResolver : IGameMaterialResolver
        {
            public Material TryResolveMaterial(string materialId, MaterialSlot slot)
            {
                return null;
            }
        }
    }
}
