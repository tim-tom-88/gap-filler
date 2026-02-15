using Gap_Filler.Core;
using Gap_Filler.Geometry;
using Gap_Filler.Tool;
using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace Gap_Filler.Persistence
{
    public interface IGapFillerEntityStore
    {
        // NOTE: Replace with verified ECS entity creation/update API usage.
        void UpsertShapeEntity(GapFillerShapeDefinition shape, GapFillerMeshData mesh);
        bool TryLoadAll(out IReadOnlyList<GapFillerShapeDefinition> shapes);
    }

    public sealed class GapFillerPersistenceService : IGapFillerPlacementAdapter
    {
        private readonly IGapFillerEntityStore m_Store;

        public GapFillerPersistenceService(IGapFillerEntityStore store)
        {
            m_Store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public void CreateOrUpdateShapeEntity(GapFillerShapeDefinition definition, GapFillerMeshData mesh)
        {
            m_Store.UpsertShapeEntity(definition, mesh);
        }

        public bool TryLoadExistingShapes(out IReadOnlyList<GapFillerShapeDefinition> shapes)
        {
            return m_Store.TryLoadAll(out shapes);
        }

        public static byte ComposeFlags(bool capBottom)
        {
            return capBottom ? (byte)1 : (byte)0;
        }

        public static bool ReadCapBottom(byte flags)
        {
            return (flags & 1) != 0;
        }

        public static float3 ToFloat3(UnityEngine.Vector3 v)
        {
            return new float3(v.x, v.y, v.z);
        }

        public static UnityEngine.Vector3 ToVector3(float3 v)
        {
            return new UnityEngine.Vector3(v.x, v.y, v.z);
        }
    }
}
