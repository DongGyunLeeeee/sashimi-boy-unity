using System;
using System.Collections.Generic;
using UnityEngine;

namespace SashimiBoy
{
    // The rhythm controller owns judgement, pause, and the section deadline.
    // This component owns only the visible workpiece and its transfers.
    [DefaultExecutionOrder(450)]
    public sealed class LateStageAssembly : MonoBehaviour
    {
        [Serializable]
        public sealed class Step
        {
            public Transform target;
            public int stroke;
            public bool keepTarget;
            public Vector3[] contacts;
            public Transform[] outputs;
            public Vector3[] origins;
            public Transform[] fragments;
        }

        public int stageNumber;
        public Step[] steps;
        public Stage03FilletSurface[] portions;
        public GameObject[] servings;
        public LineRenderer wire;
        public Transform scaler;
        public Vector3 scalerGrip, scalerContact;
        public LineRenderer[] incisions;

        public bool Moving => transfers.Count != 0;
        public bool BackFacing { get; private set; }
        public int CompletedSteps { get; private set; }
        public int MincedParts { get; private set; }

        private struct Transfer
        {
            public Transform piece;
            public Vector3 start, end;
            public Quaternion from, to;
            public bool remove;
        }
        private readonly List<Transfer> transfers = new List<Transfer>(6);
        private float elapsed;
        private const float Duration = .58f;
        private Stage03CookingView cook;
        private Renderer[] tool;
        private bool[] hidden;
        private int[] selection;
        private float insertion;
        private readonly System.Random random = new System.Random();

        public void ResetForRun(Stage03CookingView view)
        {
            if (steps.Length != LateStageChart.SectionCountFor(stageNumber) || portions.Length != (stageNumber == 7 ? 2 : 4) ||
                servings.Length != (stageNumber == 6 ? 5 : stageNumber == 7 ? 2 : 1) ||
                (stageNumber == 8 && (!scaler || (scalerContact - scalerGrip).sqrMagnitude < .001f)))
                throw new InvalidOperationException("Incomplete multi-part workstation.");
            cook = view;
            transfers.Clear();
            elapsed = insertion = 0;
            CompletedSteps = MincedParts = 0;
            BackFacing = false;
            foreach (var step in steps)
            {
                Hide(step.target);
                if (step.fragments.Length > 0) step.target.GetComponent<MeshRenderer>().enabled = true;
                foreach (var item in step.outputs) Hide(item);
                foreach (var item in step.fragments) Hide(item);
            }
            foreach (var line in incisions) line.enabled = false;
            foreach (var surface in portions)
            {
                surface.Bind(surface.cutCache);
                surface.SetCuttingEnabled(false);
            }
            var first = steps[0].target;
            first.localPosition = OnBoard(first, Vector3.zero);
            first.gameObject.SetActive(true);
            if (wire != null || scaler != null)
            {
                if (tool == null)
                {
                    tool = cook.knifeRoot.GetComponentsInChildren<Renderer>(true);
                    hidden = Array.ConvertAll(tool, item => item.forceRenderingOff);
                }
                ShowPreparationTool(true);
            }

            // Shuffle complete sets so each plate contains every supplied slice,
            // without touching UnityEngine.Random or the player's save.
            selection = new int[24];
            for (int i = 0; i < selection.Length; i++) selection[i] = i % servings.Length;
            for (int i = selection.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (selection[i], selection[j]) = (selection[j], selection[i]);
            }
        }

        private static void Hide(Transform piece)
        {
            piece.gameObject.SetActive(false);
            piece.localRotation = Quaternion.identity;
        }

        public GameObject SliceFor(int index) => servings[selection[index]];
        public int Motion(int section) => steps[section].stroke;
        public Vector3 Direction(int section) => steps[section].stroke == 1 ? transform.forward : transform.right;

        public Vector3 Contact(int section, float progress)
        {
            var step = steps[section];
            int index = Mathf.RoundToInt(Mathf.Clamp01(progress) * (step.contacts.Length - 1));
            return step.target.TransformPoint(step.contacts[index]);
        }

        public Vector3 SurfacePoint(Stage03FilletSurface surface, int cut)
        {
            int index = Array.IndexOf(portions, surface);
            int section = Stage03RunState.FirstSliceFor(stageNumber) + index;
            return surface.meshFilter.transform.TransformPoint(steps[section].contacts[cut]);
        }

        private void ShowPreparationTool(bool value)
        {
            if (wire) wire.enabled = value;
            if (scaler)
            {
                cook.UsingScaler = value;
                scaler.gameObject.SetActive(value);
                if (value) PoseScaler();
            }
            for (int i=0;i<tool.Length;i++) tool[i].forceRenderingOff = value || hidden[i];
        }

        // Match the real handle and tooth anchors to the same hand and
        // contact markers that drive the knife. The mesh stays uniformly scaled.
        private void PoseScaler()
        {
            Vector3 reach = cook.contact.position - cook.grip.position;
            Vector3 axis = scalerContact - scalerGrip;
            if (reach.sqrMagnitude < .00001f) return;
            scaler.rotation = Quaternion.LookRotation(reach, Vector3.up) *
                Quaternion.Inverse(Quaternion.LookRotation(axis, Vector3.up));
            scaler.localScale = Vector3.one * (reach.magnitude / (axis.magnitude * transform.lossyScale.x));
            scaler.position += cook.contact.position - scaler.TransformPoint(scalerContact);
        }

        private void LateUpdate()
        {
            if (scaler && scaler.gameObject.activeSelf && cook) PoseScaler();
            if (wire == null || !wire.enabled || cook == null) return;
            Vector3 from = cook.grip.position;
            Vector3 at = Contact(0, 0);
            Vector3 to = Vector3.Lerp(at + Vector3.up * .05f, at - Vector3.up * .012f, insertion);
            for (int i=0; i<wire.positionCount; i++)
            {
                float t = i / (float)(wire.positionCount - 1);
                wire.SetPosition(i, Vector3.Lerp(from, to, t) +
                    transform.right * (Mathf.Sin(t * Mathf.PI) * Mathf.Lerp(.045f, .008f, insertion)));
            }
        }

        private void OnDisable()
        {
            if ((wire || scaler) && tool != null)
                for (int i=0; i<tool.Length; i++) if (tool[i]) tool[i].forceRenderingOff = hidden[i];
        }

        public void Strike(int section, int ordinal, int quota)
        {
            if (stageNumber == 8 && section == 0) PoseScaler();
            if (stageNumber == 6 && section == 0)
                insertion = Mathf.Clamp01((ordinal + 1f) / quota);
            if (stageNumber != 7) return;
            if (section == 5 || section == 7)
                incisions[(section == 5 ? 0 : 2) + ordinal].enabled = true;
            var step = steps[section];
            if (step.fragments.Length == 0) return;
            // Move the actual detached bone or fin segment at each impact.
            int count = step.fragments.Length;
            int before = Mathf.Min(count, ordinal * count / quota);
            int after = Mathf.Min(count, (ordinal + 1) * count / quota);
            for (int i=before;i<after;i++)
            {
                var piece = step.fragments[i];
                var centre = piece.GetComponent<MeshFilter>().sharedMesh.bounds.center;
                float side = (i % 2 == 0 ? 1 : -1);
                piece.localRotation = Quaternion.Euler(0, side * 12, 0);
                piece.localPosition = centre - piece.localRotation * centre +
                    new Vector3(side * .015f, 0, .004f * (i - count * .5f));
            }
        }

        private static Vector3 OnBoard(Transform piece, Vector3 pos, bool reverse = false)
        {
            var bounds = piece.GetComponent<MeshFilter>().sharedMesh.bounds;
            pos.y = reverse ? bounds.max.y : -bounds.min.y;
            return pos;
        }

        private void Move(Transform piece, Vector3 end, bool remove = false, bool flip = false)
        {
            transfers.Add(new Transfer {piece=piece, start=piece.localPosition, end=end,
                from=piece.localRotation, to=flip ? Quaternion.AngleAxis(180f, Vector3.forward) : Quaternion.identity,
                remove=remove});
        }

        // The three retained offcuts have their own resting places until the
        // final mince, even when another part is currently on the board.
        private Vector3 Storage(Transform item)
        {
            int next = Array.FindIndex(steps, CompletedSteps, s => s.target == item);
            if (stageNumber == 8)
            {
                // Keep the two whole fillets apart. Park their halves in a
                // separate row until the next one slides onto the cutting line.
                if (next == 4 || next == 6) return new Vector3(-.225f, 0, 0);
                if (next == 5) return new Vector3(.225f, 0, 0);
                float side = next < 9 ? 1f : -1f;
                return new Vector3(side * (next % 2 == 0 ? .285f : .175f), 0, 0);
            }
            if (stageNumber == 6)
            {
                if (next == 5 || next == 7) return new Vector3(-.255f, 0, 0);
                if (next == 6) return new Vector3(-.27f, 0, .41f);
                return new Vector3(-.16f - .115f * (next - 11), 0, .02f);
            }
            if (next == 10) return new Vector3(-.28f, 0, 0);
            if (next == 11) return new Vector3(-.385f, 0, 0);
            return new Vector3(-.18f, 0, next == 12 ? .44f : -.44f);
        }

        public void Complete(int section)
        {
            if (Moving || section != CompletedSteps) throw new InvalidOperationException("Out-of-order transfer.");
            Step step = steps[section];
            CompletedSteps++;
            elapsed = 0;
            if (section == 0 && (wire || scaler)) ShowPreparationTool(false);
            if (stageNumber == 7 && section == LateStageChart.SoleTurnPhase)
            {
                Move(step.target, OnBoard(step.target, Vector3.zero, true), flip:true);
                BackFacing = true;
                return;
            }
            if (stageNumber == 7 && section == 7)
                foreach (var line in incisions) line.enabled = false;
            bool mince = step.fragments.Length > 0;
            if (mince) MincedParts++;
            if (!step.keepTarget && !mince) step.target.gameObject.SetActive(false);
            Transform next = CompletedSteps < steps.Length ? steps[CompletedSteps].target : null;
            for (int j=0; j<step.outputs.Length; j++)
            {
                var piece = step.outputs[j];
                piece.localRotation = Quaternion.identity;
                piece.localPosition = OnBoard(piece, step.origins[j]);
                piece.gameObject.SetActive(true);
                bool keep = Array.FindIndex(steps, CompletedSteps, s => s.target == piece) >= 0;
                var end = piece == next ? Vector3.zero : keep ? Storage(piece) :
                    new Vector3(-.32f, 0, (j % 2 == 0 ? -.37f : .37f) + j * .03f);
                // The grouper head is already on the +Z side of the neck.
                // Send it out that way as the remaining body moves to centre.
                if (stageNumber == 8 && section == 1 && !keep) end.z = .37f;
                Move(piece, OnBoard(piece, end), !keep);
            }
            if (mince) Move(step.target, OnBoard(step.target, new Vector3(-.38f,0,0)), true);
            if (next != null && next != step.target && Array.IndexOf(step.outputs, next) < 0)
            {
                if (!next.gameObject.activeSelf) throw new InvalidOperationException("Missing stored part " + next.name);
                Move(next, OnBoard(next, Vector3.zero));
            }
        }

        public void Advance(float dt)
        {
            if (!Moving) return;
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / Duration);
            float eased = Mathf.SmoothStep(0, 1, t);
            foreach (var move in transfers)
            {
                var piece = move.piece;
                piece.localRotation = Quaternion.Slerp(move.from, move.to, eased);
                float lift = Quaternion.Angle(move.from, move.to) > 100 ? .18f : .055f;
                piece.localPosition = Vector3.Lerp(move.start, move.end, eased) +
                    Vector3.up * (lift * 4 * t * (1 - t));
                if (t == 1 && move.remove) piece.gameObject.SetActive(false);
            }
            if (t < 1) return;
            transfers.Clear();
            if (CompletedSteps >= steps.Length) return;
            var step = steps[CompletedSteps];
            if (step.fragments.Length > 0)
            {
                step.target.GetComponent<MeshRenderer>().enabled = false;
                foreach (var piece in step.fragments)
                {
                    piece.localPosition = Vector3.zero;
                    piece.localRotation = Quaternion.identity;
                    piece.gameObject.SetActive(true);
                }
            }
        }
    }
}
