using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gap_Filler.Core
{
    [Serializable]
    public sealed class GapFillerShapeSettings
    {
        public float HeightMeters = 8f;
        public bool CapBottom;
        public string WallMaterialId = "default_wall";
        public string TopMaterialId = "default_top";
        public string BottomMaterialId = "default_wall";

        public GapFillerShapeSettings Clone()
        {
            return new GapFillerShapeSettings
            {
                HeightMeters = HeightMeters,
                CapBottom = CapBottom,
                WallMaterialId = WallMaterialId,
                TopMaterialId = TopMaterialId,
                BottomMaterialId = BottomMaterialId,
            };
        }
    }

    [Serializable]
    public sealed class GapFillerShapeDefinition
    {
        public int ShapeId;
        public List<Vector3> GroundPoints = new List<Vector3>();
        public GapFillerShapeSettings Settings = new GapFillerShapeSettings();
        public DateTime CreatedUtc = DateTime.UtcNow;

        public bool IsValidPolygon => GroundPoints != null && GroundPoints.Count >= 3;
    }
}
