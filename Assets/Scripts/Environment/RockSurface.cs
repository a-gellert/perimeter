using UnityEngine;

namespace Perimeter.Environment
{
    /// <summary>
    /// Marker for a solid rock collider. Projectiles use this to ricochet off
    /// stone instead of embedding in it, and the collider blocks the player.
    /// </summary>
    public class RockSurface : MonoBehaviour
    {
        [Tooltip("How much speed an arrow keeps after bouncing off the rock.")]
        [SerializeField] private float bounceRetention = 0.38f;

        public float BounceRetention => bounceRetention;
    }
}
