using UnityEngine;

namespace Perimeter.Interaction
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class HingedDoor : MonoBehaviour, IInteractable
    {
        [SerializeField] private float openAngle = 105f;
        [SerializeField] private float degreesPerSecond = 170f;

        private readonly Collider[] blockers = new Collider[12];
        private BoxCollider leaf;
        private Quaternion closedRotation;
        private float angle;
        private bool wantsOpen;

        public bool IsOpen => Mathf.Abs(angle - openAngle) < 0.1f;

        private void Awake()
        {
            leaf = GetComponent<BoxCollider>();
            closedRotation = transform.localRotation;
        }

        public string GetInteractionPrompt() => wantsOpen ? "[E] Закрыть дверь" : "[E] Открыть дверь";

        public bool CanInteract(GameObject player) => isActiveAndEnabled;

        public void Interact(GameObject player) => wantsOpen = !wantsOpen;

        private void FixedUpdate()
        {
            float next = Mathf.MoveTowards(angle, wantsOpen ? openAngle : 0f, degreesPerSecond * Time.fixedDeltaTime);
            if (Mathf.Approximately(next, angle)) return;

            Quaternion rotation = closedRotation * Quaternion.Euler(0f, next, 0f);
            Quaternion worldRotation = transform.parent.rotation * rotation;
            Vector3 size = Vector3.Scale(leaf.size * 0.5f, transform.lossyScale);
            Vector3 center = transform.position + worldRotation * Vector3.Scale(leaf.center, transform.lossyScale);
            int count = Physics.OverlapBoxNonAlloc(center, size, blockers, worldRotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (blockers[i].GetComponentInParent<CharacterController>() != null)
                    return;
            }

            transform.localRotation = rotation;
            angle = next;
        }
    }
}
