using UnityEngine;

namespace Perimeter.Environment
{
    /// <summary>
    /// One low-poly river fish. Wanders around its school centre, stays under the
    /// water surface and sprints away from the player when they get close.
    /// </summary>
    public class RiverFish : MonoBehaviour
    {
        [SerializeField] private float fleeRadius = 9.0f;
        [SerializeField] private float fleeMemory = 1.4f;

        private Transform tail;
        private Transform player;
        private Vector3 home;
        private Vector3 velocity;
        private Vector3 wanderTarget;
        private float wanderTimer;
        private float fleeTimer;
        private float phase;
        private float waterLevel;
        private float lowestY;
        private float scale = 1.0f;

        public void Initialize(Transform playerTransform, Transform tailTransform, Vector3 schoolCenter,
            float level, float minY, float fishScale)
        {
            player = playerTransform;
            tail = tailTransform;
            home = schoolCenter;
            waterLevel = level;
            lowestY = minY;
            scale = fishScale;
            wanderTarget = schoolCenter + Random.insideUnitSphere * 3.0f;
            wanderTimer = Random.Range(0.5f, 2.5f);
            phase = Random.Range(0f, Mathf.PI * 2f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (player == null)
            {
                var playerObject = GameObject.FindGameObjectWithTag("Player");
                if (playerObject != null) player = playerObject.transform;
            }

            Vector3 pos = transform.position;
            Vector3 desired = Vector3.zero;
            bool fleeing = false;

            if (player != null)
            {
                Vector3 away = pos - player.position;
                float sq = away.sqrMagnitude;
                if (sq < fleeRadius * fleeRadius)
                {
                    fleeTimer = fleeMemory;
                }
                else
                {
                    fleeTimer -= dt;
                }

                if (fleeTimer > 0f)
                {
                    fleeing = true;
                    float dist = Mathf.Sqrt(sq);
                    away = dist > 0.001f ? away / dist : Random.onUnitSphere;
                    desired = away * 1.7f + Vector3.down * 0.35f;
                }
            }

            if (!fleeing)
            {
                wanderTimer -= dt;
                if (wanderTimer <= 0f)
                {
                    wanderTimer = Random.Range(1.5f, 3.5f);
                    wanderTarget = home + new Vector3(Random.Range(-4f, 4f), Random.Range(-0.8f, 0.8f),
                        Random.Range(-4f, 4f));
                }

                desired = wanderTarget - pos;
                desired.y *= 0.35f;
                if (desired.sqrMagnitude > 0.001f) desired.Normalize();
            }

            float targetSpeed = (fleeing ? 4.2f : 0.9f) * scale;
            Vector3 targetVelocity = desired * targetSpeed;
            velocity = Vector3.Lerp(velocity, targetVelocity, dt * (fleeing ? 5.5f : 1.8f));
            pos += velocity * dt;

            pos.y = Mathf.Clamp(pos.y, lowestY, waterLevel - 0.35f);

            var water = RiverWaterVolume.Instance;
            if (water != null && !water.TryGetSurface(pos, out _))
            {
                Vector3 back = home - pos;
                back.y = 0f;
                if (back.sqrMagnitude > 0.01f) pos += back.normalized * dt * 2.0f;
            }

            transform.position = pos;

            if (velocity.sqrMagnitude > 0.002f)
            {
                Vector3 dir = velocity;
                dir.y *= 0.35f;
                if (dir.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation,
                        Quaternion.LookRotation(dir, Vector3.up), dt * 4.0f);
                }
            }

            float speed = velocity.magnitude;
            phase += dt * (4.0f + speed * 5.0f);
            if (tail != null)
            {
                tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(phase) * (14.0f + speed * 7.0f), 0f);
            }
        }
    }
}
