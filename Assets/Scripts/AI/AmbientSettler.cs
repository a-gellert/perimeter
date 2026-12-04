using UnityEngine;
using Perimeter.Player;

namespace Perimeter.AI
{
    /// <summary>
    /// Lightweight procedural idle for the Craftpix settler cast. The models are
    /// delivered in a relaxed authored pose with no animation clips, so this
    /// adds breathing, weight shift and a slow head turn toward the player
    /// without paying for an Animator or a full clip set.
    ///
    /// Bone lookups are by name (Head, Spine_02, Pelvis, Upperarm_L/R) and all
    /// offsets are additive on top of the authored pose.
    /// </summary>
    public class AmbientSettler : MonoBehaviour
    {
        [Header("Breathing")]
        [SerializeField] private float breathAmplitude = 1.7f;
        [SerializeField] private float breathSpeed = 1.35f;

        [Header("Weight shift")]
        [SerializeField] private float swayAmplitude = 1.8f;
        [SerializeField] private float swaySpeed = 0.35f;

        [Header("Attention")]
        [SerializeField] private Transform attentionTarget;
        [SerializeField] private float lookRadius = 7.5f;
        [SerializeField] private float lookAngle = 58f;
        [SerializeField] private float lookSpeed = 2.2f;

        private Transform head;
        private Transform chest;
        private Transform hips;
        private Transform armL;
        private Transform armR;
        private Quaternion headBase;
        private Quaternion chestBase;
        private Quaternion hipsBase;
        private Quaternion armLBase;
        private Quaternion armRBase;
        private Transform player;
        private float seed;
        private float nextPlayerSearch;

        private void Awake()
        {
            seed = (transform.position.sqrMagnitude % 17.0f) + Random.value * 9.0f;
            head = FindBone("Head");
            chest = FindBone("Spine_02");
            hips = FindBone("Pelvis");
            armL = FindBone("Upperarm_L");
            armR = FindBone("Upperarm_R");
            if (head != null) headBase = head.localRotation;
            if (chest != null) chestBase = chest.localRotation;
            if (hips != null) hipsBase = hips.localRotation;
            if (armL != null) armLBase = armL.localRotation;
            if (armR != null) armRBase = armR.localRotation;
        }

        private void Update()
        {
            float t = Time.time * breathSpeed + seed;
            float breath = Mathf.Sin(t) * breathAmplitude;
            float sway = Mathf.Sin(Time.time * swaySpeed + seed) * swayAmplitude;

            if (chest != null)
                chest.localRotation = chestBase * Quaternion.Euler(breath, sway * 0.35f, 0f);
            if (hips != null)
                hips.localRotation = hipsBase * Quaternion.Euler(0f, -sway * 0.2f, sway * 0.25f);
            if (armL != null)
                armL.localRotation = armLBase * Quaternion.Euler(0f, 0f, breath * 0.22f);
            if (armR != null)
                armR.localRotation = armRBase * Quaternion.Euler(0f, 0f, -breath * 0.22f);

            if (head == null) return;
            if (player == null && attentionTarget != null) player = attentionTarget;
            if (player == null && Time.time >= nextPlayerSearch)
            {
                nextPlayerSearch = Time.time + 2.0f;
                PlayerStats stats = Object.FindFirstObjectByType<PlayerStats>();
                if (stats != null) player = stats.transform;
            }

            float yaw = Mathf.Sin(Time.time * 0.21f + seed) * 12f;
            if (player != null)
            {
                Vector3 delta = player.position - transform.position;
                if (delta.sqrMagnitude < lookRadius * lookRadius)
                {
                    Vector3 local = transform.InverseTransformDirection(delta);
                    yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -lookAngle, lookAngle);
                }
            }
            head.localRotation = Quaternion.Slerp(head.localRotation,
                headBase * Quaternion.Euler(breath * 0.35f, yaw, 0f),
                Time.deltaTime * lookSpeed);
        }

        private Transform FindBone(string boneName)
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == boneName) return all[i];
            }
            return null;
        }
    }
}
