using UnityEngine;

namespace Perimeter.Player
{
    internal sealed class ViewmodelClearance
    {
        private const int SolidLayers = ~((1 << 2) | (1 << 4) | (1 << 5) | (1 << 7));
        private const float NearDepth = 0.065f;
        private const float WallGap = 0.024f;
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private readonly Collider[] overlaps = new Collider[12];
        private Renderer[] renderers;
        private float retraction;
        private bool hidden;

        public bool Apply(Transform head, Transform socket, Transform weapon, Renderer[] visibleParts, float deltaTime)
        {
            if (renderers != visibleParts)
            {
                Reset();
                renderers = visibleParts;
            }
            if (!TryGetViewBounds(head, out Bounds bounds)) return false;

            float maxRetraction = Mathf.Max(0f, head.InverseTransformPoint(weapon.position).z - 0.10f);
            float required = FindRetraction(head, bounds, maxRetraction);
            if (required > maxRetraction + 0.001f)
            {
                // Tip long equipment down and tuck the grip in before hiding it
                // in a corner that cannot accommodate either pose.
                socket.rotation = Quaternion.AngleAxis(65f, head.right) * socket.rotation;
                socket.position -= head.right * bounds.center.x * 0.40f;
                maxRetraction = Mathf.Max(0f, head.InverseTransformPoint(weapon.position).z - 0.10f);
                if (TryGetViewBounds(head, out bounds))
                    required = FindRetraction(head, bounds, maxRetraction);
            }

            float target = Mathf.Min(required, maxRetraction);
            retraction = target > retraction ? target : Mathf.MoveTowards(retraction, target, deltaTime * 3.2f);
            socket.position -= head.forward * retraction;
            SetHidden(required > maxRetraction + 0.001f);
            return hidden;
        }

        private float FindRetraction(Transform head, Bounds bounds, float maxRetraction)
        {
            // Sweep the full width and height of the active weapon. A ray down
            // the reticle alone misses the limbs of the crossbow at door jambs.
            Vector3 center = bounds.center;
            Vector3 extents = bounds.extents;
            Vector3 slice = new Vector3(extents.x + 0.005f, extents.y + 0.005f, 0.008f);
            float startDepth = Mathf.Max(NearDepth, bounds.min.z - maxRetraction);
            Vector3 start = head.TransformPoint(new Vector3(center.x, center.y, startDepth));
            Transform player = head.root;

            float clearDepth = bounds.max.z + WallGap;
            int overlapCount = Physics.OverlapBoxNonAlloc(start, slice, overlaps, head.rotation, SolidLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlapCount; i++)
                if (!overlaps[i].transform.IsChildOf(player))
                    clearDepth = startDepth;

            if (clearDepth > startDepth)
            {
                int count = Physics.BoxCastNonAlloc(start, slice, head.forward, hits, head.rotation,
                    clearDepth - startDepth, SolidLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    if (!hits[i].collider.transform.IsChildOf(player))
                        clearDepth = Mathf.Min(clearDepth, startDepth + hits[i].distance);
            }

            return Mathf.Max(0f, bounds.max.z + WallGap - clearDepth);
        }

        public void Reset()
        {
            SetHidden(false);
            renderers = null;
            retraction = 0f;
        }

        private void SetHidden(bool value)
        {
            if (hidden == value) return;
            hidden = value;
            foreach (Renderer part in renderers)
                if (part != null) part.forceRenderingOff = value;
        }

        private bool TryGetViewBounds(Transform head, out Bounds result)
        {
            result = default;
            bool any = false;
            Matrix4x4 view = head.worldToLocalMatrix;
            foreach (Renderer part in renderers)
            {
                if (part == null || !part.enabled || !part.gameObject.activeInHierarchy || part is LineRenderer)
                    continue;
                Matrix4x4 pose = view * part.localToWorldMatrix;
                Bounds local = part.localBounds;
                Vector3 center = pose.MultiplyPoint3x4(local.center);
                Vector3 x = Abs(pose.MultiplyVector(Vector3.right * local.extents.x));
                Vector3 y = Abs(pose.MultiplyVector(Vector3.up * local.extents.y));
                Vector3 z = Abs(pose.MultiplyVector(Vector3.forward * local.extents.z));
                var projection = new Bounds(center, (x + y + z) * 2f);
                if (any) result.Encapsulate(projection);
                else result = projection;
                any = true;
            }
            return any;
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
