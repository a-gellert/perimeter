using System.Collections.Generic;
using UnityEngine;
using Perimeter.Interaction;
using Perimeter.Player;

namespace Perimeter.Building
{
    /// <summary>
    /// A vertical ladder attached to a structure. The player climbs it by
    /// walking into it (W) or with [E]; NPC companions can use the exposed
    /// anchors to animate up/down in <see cref="Perimeter.AI.SurvivorNPC"/>.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class ClimbableLadder : MonoBehaviour, IInteractable
    {
        [Header("Anchors (local space)")]
        [Tooltip("Player feet position at the ground in front of the ladder.")]
        [SerializeField] private Vector3 bottomLocal = new Vector3(0f, 0.05f, 1.38f);
        [Tooltip("Player feet position on the deck when the climb finishes.")]
        [SerializeField] private Vector3 topLocal = new Vector3(0f, 3.62f, 0.78f);

        [Header("Climb")]
        [SerializeField] private float climbSpeed = 2.4f;
        [SerializeField] private float interactDistance = 2.4f;

        private static readonly List<ClimbableLadder> AllLadders = new List<ClimbableLadder>();

        public Vector3 BottomPoint => transform.TransformPoint(bottomLocal);
        public Vector3 TopPoint => transform.TransformPoint(topLocal);
        public float Height => Mathf.Max(0.1f, Vector3.Distance(BottomPoint, TopPoint));
        public float ClimbSpeed => climbSpeed;

        /// <summary>Rotation the climber should face (towards the structure).</summary>
        public Quaternion FacingRotation
        {
            get
            {
                Vector3 flat = transform.position - BottomPoint;
                flat.y = 0f;
                if (flat.sqrMagnitude < 0.001f) flat = -transform.forward;
                return Quaternion.LookRotation(flat.normalized, Vector3.up);
            }
        }

        public void Configure(Vector3 bottom, Vector3 top, float speed = 2.4f, float radius = 2.4f)
        {
            bottomLocal = bottom;
            topLocal = top;
            climbSpeed = Mathf.Max(0.4f, speed);
            interactDistance = Mathf.Max(0.5f, radius);
        }

        public Vector3 GetPoint(float t) => Vector3.Lerp(BottomPoint, TopPoint, Mathf.Clamp01(t));

        public float GetClimbT(Vector3 worldPosition)
        {
            Vector3 a = BottomPoint;
            Vector3 ab = TopPoint - a;
            float lengthSq = ab.sqrMagnitude;
            if (lengthSq < 0.0001f) return 0f;
            return Mathf.Clamp01(Vector3.Dot(worldPosition - a, ab) / lengthSq);
        }

        public float DistanceTo(Vector3 worldPosition)
        {
            Vector3 a = BottomPoint;
            Vector3 ab = TopPoint - a;
            float lengthSq = ab.sqrMagnitude;
            float t = lengthSq > 0.0001f ? Mathf.Clamp01(Vector3.Dot(worldPosition - a, ab) / lengthSq) : 0f;
            return Vector3.Distance(worldPosition, a + ab * t);
        }

        public bool IsWithin(Vector3 worldPosition, float extra = 0f) =>
            DistanceTo(worldPosition) <= interactDistance + Mathf.Max(0f, extra);

        /// <summary>Finds the nearest ladder whose climb line is within range.</summary>
        public static ClimbableLadder FindClosest(Vector3 position, float maxDistance = 1.7f)
        {
            ClimbableLadder best = null;
            float bestDistance = float.MaxValue;

            for (int i = AllLadders.Count - 1; i >= 0; i--)
            {
                ClimbableLadder ladder = AllLadders[i];
                if (ladder == null)
                {
                    AllLadders.RemoveAt(i);
                    continue;
                }

                float distance = ladder.DistanceTo(position);
                if (distance <= maxDistance && distance < bestDistance)
                {
                    bestDistance = distance;
                    best = ladder;
                }
            }

            return best;
        }

        private void OnEnable()
        {
            if (!AllLadders.Contains(this)) AllLadders.Add(this);
        }

        private void OnDisable()
        {
            AllLadders.Remove(this);
        }

        public string GetInteractionPrompt()
        {
            return "[E] Лестница: залезть / спуститься";
        }

        public bool CanInteract(GameObject player)
        {
            return player != null && DistanceTo(player.transform.position) <= interactDistance;
        }

        public void Interact(GameObject player)
        {
            if (player == null) return;
            PlayerController controller = player.GetComponent<PlayerController>();
            if (controller != null) controller.BeginClimb(this);
        }
    }
}
