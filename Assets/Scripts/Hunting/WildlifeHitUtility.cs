using UnityEngine;
using Perimeter.Environment;

namespace Perimeter.Hunting
{
    /// <summary>
    /// Hit helpers for hunting. Animal bodies use trigger colliders so they do
    /// not shove the player or NavMesh agents around, which means normal
    /// weapon casts (that ignore triggers) pass straight through them. These
    /// helpers cast against triggers and keep only live wildlife.
    /// </summary>
    public static class WildlifeHitUtility
    {
        public static WildlifeAnimal RaycastAnimal(Ray ray, float maxDistance, out RaycastHit animalHit)
        {
            animalHit = default;
            WildlifeAnimal best = null;
            float bestDistance = maxDistance;

            RaycastHit[] hits = Physics.RaycastAll(ray, maxDistance, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits.Length; i++)
            {
                WildlifeAnimal animal = hits[i].collider != null
                    ? hits[i].collider.GetComponentInParent<WildlifeAnimal>()
                    : null;

                if (animal == null || animal.IsDead) continue;
                if (hits[i].distance < bestDistance)
                {
                    bestDistance = hits[i].distance;
                    animalHit = hits[i];
                    best = animal;
                }
            }

            return best;
        }

        public static WildlifeAnimal SphereCastAnimal(Vector3 origin, float radius, Vector3 direction,
            float maxDistance, out RaycastHit animalHit)
        {
            animalHit = default;
            WildlifeAnimal best = null;
            float bestDistance = maxDistance;

            RaycastHit[] hits = Physics.SphereCastAll(origin, Mathf.Max(0.01f, radius), direction,
                maxDistance, ~0, QueryTriggerInteraction.Collide);

            for (int i = 0; i < hits.Length; i++)
            {
                WildlifeAnimal animal = hits[i].collider != null
                    ? hits[i].collider.GetComponentInParent<WildlifeAnimal>()
                    : null;

                if (animal == null || animal.IsDead) continue;
                if (hits[i].distance < bestDistance)
                {
                    bestDistance = hits[i].distance;
                    animalHit = hits[i];
                    best = animal;
                }
            }

            return best;
        }
    }
}
