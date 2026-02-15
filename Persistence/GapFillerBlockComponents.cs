using Unity.Entities;
using Unity.Mathematics;

namespace Gap_Filler.Persistence
{
    public struct GapFillerBlockComponent : IComponentData
    {
        public int ShapeId;
        public float HeightMeters;

        // bit0 = cap bottom.
        public byte Flags;

        // These indices refer to a runtime material registry for deterministic save/load.
        public int WallMaterialIndex;
        public int TopMaterialIndex;
        public int BottomMaterialIndex;
    }

    public struct GapFillerBoundaryPointElement : IBufferElementData
    {
        public float3 Value;
    }
}
