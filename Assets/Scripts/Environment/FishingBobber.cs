using UnityEngine;
using System.Collections;
using Perimeter.Core;

namespace Perimeter.Environment
{
    /// <summary>
    /// Lightweight bobber used by the fishing rod. It flies on a ballistic arc,
    /// lands on the river surface (or on the ground), then floats and bobs.
    /// </summary>
    public class FishingBobber : MonoBehaviour
    {
        [SerializeField] private float gravity = 17.0f;

        private Vector3 velocity;
        private bool launched;
        private bool landed;
        private bool inWater;
        private bool biting;
        private bool nibbling;
        private float baseY;
        private float phase;
        private Vector3 floatPoint;
        private Renderer bobberRenderer;
        private float jumpOffset;
        private float jumpVelocity;
        private bool struggle;
        private bool fighting;

        public bool InWater => inWater;
        public bool Landed => landed;
        public Vector3 Position => transform.position;

        private void Awake()
        {
            bobberRenderer = GetComponentInChildren<Renderer>();
            phase = Random.Range(0f, Mathf.PI * 2f);
        }

        public void Launch(Vector3 origin, Vector3 initialVelocity)
        {
            transform.position = origin;
            velocity = initialVelocity;
            launched = true;
            landed = false;
            inWater = false;
            biting = false;
            nibbling = false;
            jumpOffset = 0f;
            jumpVelocity = 0f;
            if (bobberRenderer != null) bobberRenderer.enabled = true;
        }

        public void SetBiting(bool value)
        {
            biting = value;
            if (value) nibbling = false;
        }

        public void SetNibbling(bool value)
        {
            nibbling = value;
        }

        /// <summary>Stops the idle drift while a fish is being played.</summary>
        public void SetFighting(bool value)
        {
            fighting = value;
            if (!value) struggle = false;
        }

        /// <summary>Makes the bobber leap out of the water during a fight.</summary>
        public void Jump(float strength)
        {
            if (!inWater || jumpOffset > 0.02f) return;
            jumpVelocity = Mathf.Clamp(strength, 0.8f, 4.2f);
        }

        public float JumpHeight => jumpOffset;

        public void PullTowards(Vector3 target, float dt)
        {
            if (!landed) return;

            Vector3 current = transform.position;
            Vector3 flatTarget = new Vector3(target.x, current.y, target.z);
            current = Vector3.Lerp(current, flatTarget, Mathf.Clamp01(dt * 0.9f));
            transform.position = current;

            if (inWater)
            {
                floatPoint = current;
                baseY = Mathf.Max(baseY, RiverWaterVolume.Instance != null ? RiverWaterVolume.Instance.WaterLevel : baseY);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (!launched || dt <= 0f) return;

            // Safety net: a bad cast or an out-of-world spawn must not create a
            // bobber that falls forever and keeps the rod stuck in Casting.
            var activeWater = RiverWaterVolume.Instance;
            if (transform.position.y < (activeWater != null ? activeWater.WaterLevel - 30f : -30f))
            {
                Destroy(gameObject);
                return;
            }

            if (!landed)
            {
                velocity.y -= gravity * dt;
                Vector3 next = transform.position + velocity * dt;

                float surfaceY = 0f;
                var water = RiverWaterVolume.Instance;
                bool overWater = water != null && water.TryGetSurface(next, out surfaceY);

                if (overWater && next.y <= surfaceY + 0.06f)
                {
                    transform.position = new Vector3(next.x, surfaceY + 0.045f, next.z);
                    landed = true;
                    inWater = true;
                    floatPoint = transform.position;
                    baseY = surfaceY + 0.045f;
                    velocity = Vector3.zero;
                    RuntimeFX.SpawnSplash(transform.position, 1.0f);
                    AudioManager.Instance?.PlaySFX3D("splash", transform.position, 0.55f, 45.0f);
                    return;
                }

                // Ground check: only the last part of the arc needs a cast.
                if (next.y < (water != null ? water.WaterLevel + 4f : 4f))
                {
                    int mask = ~(1 << 2);
                    if (Physics.Raycast(next + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 2.4f, mask, QueryTriggerInteraction.Ignore))
                    {
                        transform.position = hit.point + hit.normal * 0.035f;
                        landed = true;
                        inWater = false;
                        velocity = Vector3.zero;
                        return;
                    }
                }

                transform.position = next;
                if (velocity.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
                }
                return;
            }

            // Floating behaviour.
            if (inWater)
            {
                var water = RiverWaterVolume.Instance;
                if (water != null && water.TryGetSurface(transform.position, out float surfaceY))
                {
                    baseY = surfaceY + 0.045f;
                }
                floatPoint += new Vector3(0.18f, 0f, 0.06f) * dt;
                if (!fighting && water != null && water.TryGetSurface(floatPoint, out _))
                {
                    transform.position = floatPoint;
                }

                phase += dt * 2.1f;
                float bob = Mathf.Sin(phase) * 0.018f;
                float biteDip = biting ? -0.13f + Mathf.Sin(Time.time * 34f) * 0.035f
                              : nibbling ? -0.035f + Mathf.Sin(Time.time * 28f) * 0.018f
                              : 0f;

                // Fish leaps clear of the surface during a fight.
                jumpVelocity -= 9.5f * dt;
                jumpOffset = Mathf.Max(0f, jumpOffset + jumpVelocity * dt);
                if (jumpOffset <= 0f) jumpVelocity = 0f;

                float fightX = struggle ? Mathf.Sin(Time.time * 17f) * 0.055f : 0f;
                float fightZ = struggle ? Mathf.Cos(Time.time * 13f) * 0.045f : 0f;

                transform.position = new Vector3(
                    transform.position.x + fightX,
                    baseY + bob + biteDip + jumpOffset,
                    transform.position.z + fightZ);
                transform.rotation = Quaternion.Euler(
                    struggle ? Mathf.Sin(Time.time * 21f) * 22f : 0f,
                    0f,
                    Mathf.Sin(phase * 0.7f) * 5f + (struggle ? Mathf.Cos(Time.time * 19f) * 18f : 0f));
            }
        }

        /// <summary>Bobber submerges and shakes while the fish fights.</summary>
        public void PlayHookedWobble(float tension, bool isStruggling = false)
        {
            if (!inWater) return;

            struggle = isStruggling;
            float amplitude = isStruggling ? 0.11f : 0.05f;
            float dip = Mathf.Sin(Time.time * (isStruggling ? 24f : 17f)) * amplitude * Mathf.Max(0.2f, tension);
            transform.position = new Vector3(transform.position.x, baseY + dip + jumpOffset, transform.position.z);
        }

        public IEnumerator DespawnAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            Destroy(gameObject);
        }
    }
}
