using UnityEngine;
using Perimeter.Core;
using Perimeter.Environment;
using Perimeter.Hunting;
using Perimeter.Interaction;

namespace Perimeter.Combat
{
    /// <summary>
    /// Arrows and crossbow bolts: swept projectile travel, stick into whatever
    /// they hit, then become a reusable pickup that can be pulled back out.
    /// </summary>
    public class StickProjectile : MonoBehaviour, IInteractable
    {
        [Header("Projectile")]
        [SerializeField] private ResourceType resourceType = ResourceType.Arrow;
        [SerializeField] private float gravity = 9.81f;
        [SerializeField] private float radius = 0.026f;
        [SerializeField] private float embedDepth = 0.34f;
        [SerializeField] private float maxLifetime = 30.0f;
        [SerializeField] private float pickupDelay = 0.15f;
        [SerializeField] private float airDrag = 0.015f;

        [Header("Stone Ricochet")]
        [SerializeField] private int maxRockBounces = 3;
        [SerializeField] private float rockBounceSpeedRetention = 0.38f;
        [SerializeField] private float rockBounceScatter = 1.2f;

        [Header("Visual")]
        [SerializeField] private Transform visualRoot;

        private Vector3 velocity;
        private float damage;
        private bool launched;
        private bool stuck;
        private float launchTime;
        private float stuckTime;
        private GameObject owner;
        private Collider projectileCollider;
        private TrailRenderer trail;
        private int rockBounceCount;
        private static Material trailMaterial;

        private void Awake()
        {
            projectileCollider = GetComponent<Collider>();
            if (projectileCollider != null)
            {
                projectileCollider.isTrigger = true;
            }

            if (visualRoot == null)
            {
                Transform found = transform.Find("Visual");
                if (found != null) visualRoot = found;
            }

            EnsureTrail();
        }

        public static Vector3 UnobstructedOrigin(Vector3 camera, Vector3 intended)
        {
            const int mask = ~((1 << 2) | (1 << 7));
            Vector3 offset = intended - camera;
            float distance = offset.magnitude;
            if (distance <= 0.001f) return camera;
            Vector3 direction = offset / distance;
            return Physics.SphereCast(camera, 0.035f, direction, out RaycastHit hit, distance, mask,
                QueryTriggerInteraction.Ignore)
                ? camera + direction * Mathf.Max(0f, hit.distance - 0.035f)
                : intended;
        }

        public void Launch(Vector3 origin, Vector3 direction, float speed, float hitDamage, float gravityScale, GameObject shotBy)
        {
            transform.position = origin;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            transform.rotation = Quaternion.LookRotation(direction);

            velocity = direction * Mathf.Max(1f, speed);
            damage = hitDamage;
            gravity = Mathf.Max(0f, 9.81f * gravityScale);
            owner = shotBy;
            launched = true;
            stuck = false;
            rockBounceCount = 0;
            launchTime = Time.time;

            if (trail != null) trail.emitting = true;
            if (projectileCollider != null) projectileCollider.enabled = true;
        }

        private void Update()
        {
            if (!launched || stuck) return;

            if (Time.time - launchTime > maxLifetime)
            {
                Destroy(gameObject);
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            velocity.y -= gravity * dt;
            velocity *= Mathf.Max(0f, 1f - airDrag * dt);
            Vector3 direction = velocity.normalized;
            float distance = velocity.magnitude * dt;

            int mask = ~((1 << 2) | (1 << 7)); // Ignore Raycast + Player
            float travelDistance = Mathf.Max(0.02f, distance);
            bool hasSolidHit = Physics.SphereCast(transform.position, radius, direction, out RaycastHit hit,
                travelDistance, mask, QueryTriggerInteraction.Ignore);

            // Animal bodies are trigger colliders, so they are not part of the
            // solid cast above. Check them along the same segment and use the
            // nearer of the two hits.
            WildlifeAnimal animal = WildlifeHitUtility.SphereCastAnimal(
                transform.position, radius, direction, travelDistance, out RaycastHit animalHit);

            if (animal != null && (!hasSolidHit || animalHit.distance <= hit.distance))
            {
                StickInto(animalHit, direction);
                return;
            }

            if (hasSolidHit)
            {
                StickInto(hit, direction);
                return;
            }

            transform.position += velocity * dt;
            if (velocity.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(direction);
            }

            // Arrows and bolts that fall into the river sink and disappear.
            var water = RiverWaterVolume.Instance;
            if (water != null && water.TryGetSurface(transform.position, out float surfaceY) &&
                transform.position.y < surfaceY - 0.15f)
            {
                RuntimeFX.SpawnSplash(transform.position, 0.45f);
                Destroy(gameObject);
            }

            // Off the edge of the world: never let a projectile exist forever.
            if (transform.position.y < -80f) Destroy(gameObject);
        }

        private void StickInto(RaycastHit hit, Vector3 direction)
        {
            // Stone does not take arrows: ricochet instead of embedding. This
            // keeps boulders readable as solid obstacles and avoids arrows
            // hanging in mid-air on their simple box colliders.
            RockSurface rock = hit.collider != null
                ? hit.collider.GetComponentInParent<RockSurface>()
                : null;
            if (rock != null)
            {
                RicochetOffRock(hit, rock);
                return;
            }

            stuck = true;
            velocity = Vector3.zero;

            transform.position = hit.point - direction * embedDepth;
            transform.rotation = Quaternion.LookRotation(direction);

            if (hit.collider != null)
            {
                transform.SetParent(hit.collider.transform, true);
            }

            if (projectileCollider != null)
            {
                projectileCollider.enabled = true;
                projectileCollider.isTrigger = true;
            }

            if (trail != null) trail.emitting = false;

            AI.MutantBase mutant = hit.collider != null ? hit.collider.GetComponentInParent<AI.MutantBase>() : null;
            if (mutant != null)
            {
                mutant.TakeDamage(damage, hit.point);
                GameEvents.TriggerHitConfirmed(!mutant.IsAlive);
            }

            WildlifeAnimal wildlife = hit.collider != null ? hit.collider.GetComponentInParent<WildlifeAnimal>() : null;
            if (wildlife != null)
            {
                wildlife.TakeDamage(damage, hit.point);
                GameEvents.TriggerHitConfirmed(wildlife.IsDead);
            }

            // Trees are axe-only targets. Arrows and bolts stick but deal no
            // damage to them.
            AudioManager.Instance?.PlaySFX3D(
                resourceType == ResourceType.Bolt ? "bolt_stick" : "arrow_stick",
                hit.point, 0.8f, 28f);

            stuckTime = Time.time;
            if (owner != null) owner = null;
        }

        private void RicochetOffRock(RaycastHit hit, RockSurface rock)
        {
            rockBounceCount++;
            if (rockBounceCount > Mathf.Max(1, maxRockBounces))
            {
                AudioManager.Instance?.PlaySFX3D("arrow_ricochet", hit.point, 0.55f, 18f);
                Destroy(gameObject);
                return;
            }

            Vector3 normal = hit.normal.sqrMagnitude > 0.0001f
                ? hit.normal.normalized
                : -velocity.normalized;

            float retention = rock != null ? rock.BounceRetention : rockBounceSpeedRetention;
            retention = Mathf.Clamp(retention, 0.15f, 0.9f);

            Vector3 reflected = Vector3.Reflect(velocity, normal) * retention;
            reflected += UnityEngine.Random.insideUnitSphere * rockBounceScatter;
            reflected += Vector3.up * 1.4f;

            if (reflected.sqrMagnitude < 3.0f)
            {
                AudioManager.Instance?.PlaySFX3D("arrow_ricochet", hit.point, 0.5f, 16f);
                Destroy(gameObject);
                return;
            }

            velocity = reflected;
            transform.position = hit.point + normal * 0.06f;
            transform.rotation = Quaternion.LookRotation(velocity.normalized);
            stuck = false;
            launched = true;
            owner = null;
            launchTime = Time.time;

            if (trail != null) trail.emitting = true;
            AudioManager.Instance?.PlaySFX3D("arrow_ricochet", hit.point, 0.7f, 22f);
        }

        public string GetInteractionPrompt()
        {
            string label = resourceType == ResourceType.Bolt ? "болт" : "стрелу";
            return $"[E] Вытащить {label}";
        }

        public bool CanInteract(GameObject player)
        {
            return stuck && Time.time - stuckTime >= pickupDelay;
        }

        public void Interact(GameObject player)
        {
            if (!CanInteract(player)) return;

            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.AddResource(resourceType, 1);
            }

            AudioManager.Instance?.PlaySFX3D("arrow_pick", transform.position, 0.65f, 20f);
            Destroy(gameObject);
        }

        private void EnsureTrail()
        {
            if (trail != null) return;

            trail = GetComponent<TrailRenderer>();
            if (trail == null) trail = gameObject.AddComponent<TrailRenderer>();

            trail.time = 0.10f;
            trail.minVertexDistance = 0.05f;
            trail.startWidth = 0.022f;
            trail.endWidth = 0.004f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;

            if (trailMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                trailMaterial = new Material(shader) { name = "RuntimeProjectileTrail" };
            }

            trail.material = trailMaterial;
            trail.startColor = new Color(1f, 0.95f, 0.78f, 0.55f);
            trail.endColor = new Color(1f, 0.95f, 0.78f, 0f);
            trail.emitting = false;
        }
    }
}
