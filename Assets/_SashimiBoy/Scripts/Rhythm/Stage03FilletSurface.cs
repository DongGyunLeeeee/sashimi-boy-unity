using System;
using UnityEngine;

namespace SashimiBoy
{
    /// <summary>
    /// Replaces immutable precomputed meshes only. The stage controller owns
    /// note resolution, slice instantiation, plate placement and completion.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Stage03FilletSurface : MonoBehaviour
    {
        public Stage03FilletCutCache cutCache;
        public MeshFilter meshFilter;
        public MeshRenderer meshRenderer;
        public int CutCount { get; private set; }
        public int CutsPerFillet => cutCache != null ? cutCache.CutCount : Stage03FilletCutCache.ApprovedCutsPerFillet;
        public bool IsEmpty => CutCount == CutsPerFillet;
        public bool CuttingEnabled { get; private set; } = true;
        private Material[] cutMaterials;
        private Stage05MackerelParts mackerel;
        private LateStageAssembly lateStage;

        private void Awake()
        {
            if (cutCache != null) Bind(cutCache);
        }

        public void Bind(Stage03FilletCutCache cache)
        {
            if (cache == null || !cache.IsValid)
                throw new ArgumentException("A complete Stage03 fillet cut cache is required.", nameof(cache));
            if (meshFilter == null) meshFilter = GetComponentInChildren<MeshFilter>(true);
            if (meshRenderer == null) meshRenderer = GetComponentInChildren<MeshRenderer>(true);
            if (meshFilter == null || meshRenderer == null || meshFilter.gameObject != meshRenderer.gameObject)
                throw new InvalidOperationException("Bind the same fillet MeshFilter and MeshRenderer.");
            cutCache = cache;
            lateStage = GetComponentInParent<LateStageAssembly>(true);
            mackerel = GetComponentInParent<Stage05MackerelParts>(true);
            cutMaterials = new[] { cache.surfaceMaterial, cache.capMaterial };
            ResetCuts();
        }

        public void SetCuttingEnabled(bool enabled) => CuttingEnabled = enabled;

        public void ResetCuts()
        {
            CutCount = 0;
            CuttingEnabled = true;
            ApplyMesh();
        }

        // The caller supplies the per-fillet ordinal (0..11). Repeating the same
        // resolved note cannot remove a second piece. No object is spawned here.
        public bool TryCut(int expectedCutCount)
        {
            if (cutCache == null || !CuttingEnabled || !isActiveAndEnabled ||
                Time.timeScale <= 0f || IsEmpty || expectedCutCount != CutCount)
                return false;
            CutCount++;
            ApplyMesh();
            return true;
        }

        // The authored contact array is specific to the mackerel prefab. Earlier fish
        // retain their original cache schema and established strike line.
        public Vector3 ContactAt(int index)
        {
            if (lateStage != null) return lateStage.SurfacePoint(this, index);
            if (mackerel != null) return meshFilter.transform.TransformPoint(mackerel.surfaceContacts[index]);
            Bounds bounds = cutCache.remainingMeshes[0].bounds;
            return meshFilter.transform.TransformPoint(new Vector3(bounds.center.x, bounds.max.y, cutCache.cutPositions[index]));
        }

        public Vector3 NextCutPosition
        {
            get
            {
                if (cutCache == null || meshFilter == null) return transform.position;
                int index = Mathf.Clamp(CutCount, 0, CutsPerFillet - 1);
                return ContactAt(index);
            }
        }

        private void ApplyMesh()
        {
            if (cutCache == null || meshFilter == null || meshRenderer == null) return;
            meshFilter.sharedMesh = cutCache.remainingMeshes[CutCount];
            meshRenderer.enabled = !IsEmpty;
            if (!IsEmpty)
                meshRenderer.sharedMaterials = CutCount == 0
                    ? new[] { cutCache.surfaceMaterial }
                    : cutMaterials ?? (cutMaterials = new[] { cutCache.surfaceMaterial, cutCache.capMaterial });
        }
    }
}
