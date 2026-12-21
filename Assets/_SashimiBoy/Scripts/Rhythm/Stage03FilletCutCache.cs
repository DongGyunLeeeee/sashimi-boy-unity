using System;
using UnityEngine;

namespace SashimiBoy
{
    /// <summary>Offline-clipped meshes in the original fillet coordinate frame.</summary>
    [CreateAssetMenu(menuName = "Sashimi Boy/Stage 03/Fillet Cut Cache")]
    public sealed class Stage03FilletCutCache : ScriptableObject
    {
        public const int ApprovedCutsPerFillet = 12;
        public string modelRole;
        // Index zero references the supplied derived mesh. The last entry is empty.
        public Mesh[] remainingMeshes = Array.Empty<Mesh>();
        public Material surfaceMaterial;
        public Material capMaterial;
        public float[] cutPositions = Array.Empty<float>();

        // Each four-portion dish shares the same 24 plate slots.
        public int CutCount => modelRole != null && (modelRole.StartsWith("Yellowtail_", StringComparison.Ordinal) ||
            modelRole.StartsWith("ConvictGrouper_", StringComparison.Ordinal))
            ? 6 : ApprovedCutsPerFillet;
        public bool IsValid
        {
            get
            {
                if (remainingMeshes == null || remainingMeshes.Length != CutCount + 1 ||
                    cutPositions == null || cutPositions.Length != CutCount ||
                    surfaceMaterial == null || capMaterial == null || remainingMeshes[CutCount] != null)
                    return false;
                for (int i = 0; i < CutCount; i++)
                    if (remainingMeshes[i] == null || remainingMeshes[i].vertexCount == 0 ||
                        !float.IsFinite(cutPositions[i]) || (i > 0 && cutPositions[i] <= cutPositions[i - 1]))
                        return false;
                return true;
            }
        }
    }
}
