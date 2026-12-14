using System;
using UnityEngine;

namespace SashimiBoy
{
    // Positions are in the moving body pivot, measured on the authored meshes.
    [DisallowMultipleComponent]
    public sealed class Stage05MackerelParts : MonoBehaviour
    {
        public FlounderAssemblyPart tail, guts;
        public Vector3 neckContact, tailContact, bellyContact;
        public bool IsMoving => tail.IsMoving || guts.IsMoving;
        public bool BothStored => tail.IsStored && guts.IsStored;

        internal void ResetParts()
        {
            if (!tail || !guts || !tail.storageAnchor || !guts.storageAnchor)
                throw new InvalidOperationException("Mackerel requires its tail, guts and discard targets.");
            tail.ResetToAuthoredPose();
            guts.ResetToAuthoredPose();
        }

        internal void Advance(float seconds)
        {
            tail.AdvancePresentation(seconds);
            guts.AdvancePresentation(seconds);
            if (tail.IsStored) tail.gameObject.SetActive(false);
            if (guts.IsStored) guts.gameObject.SetActive(false);
        }

        // Motion IDs belong to the existing cooking rig. They are not the chart order.
        internal static int Stroke(int phase) => phase switch
        {
            1 => 0, // transverse tail cut
            2 => 1, // draw along the belly
            3 => 2, // first side
            Stage05Chart.MackerelTurnPhase => 3,
            _ => phase
        };
    }
}
