using System.Collections.Generic;
using UnityEngine;

namespace Perimeter.Environment
{
    /// <summary>
    /// Marks a box-shaped interior volume where rain should not fall.
    ///
    /// Physics raycasts do not work for every interior (a cabin can have a roof
    /// made only of the visual mesh), so known interiors get a cheap box volume.
    /// WeatherManager polls these volumes a few times per second; no physics
    /// queries and no per-frame allocation are involved.
    /// </summary>
    public class RainShelterVolume : MonoBehaviour
    {
        private static readonly List<RainShelterVolume> Volumes = new List<RainShelterVolume>();

        [SerializeField] private Vector3 size = new Vector3(5.4f, 3.2f, 4.8f);
        [SerializeField] private Vector3 center = new Vector3(0f, 1.6f, 0f);

        private void OnEnable()
        {
            if (!Volumes.Contains(this)) Volumes.Add(this);
        }

        private void OnDisable()
        {
            Volumes.Remove(this);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Volumes.Clear();
        }

        public static bool IsSheltered(Vector3 worldPosition)
        {
            for (int i = 0; i < Volumes.Count; i++)
            {
                RainShelterVolume volume = Volumes[i];
                if (volume != null && volume.Contains(worldPosition)) return true;
            }

            return false;
        }

        public bool Contains(Vector3 worldPosition)
        {
            Vector3 local = transform.InverseTransformPoint(worldPosition) - center;
            Vector3 half = size * 0.5f;
            return Mathf.Abs(local.x) <= half.x &&
                   Mathf.Abs(local.y) <= half.y &&
                   Mathf.Abs(local.z) <= half.z;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.25f, 0.75f, 1f, 0.25f);
            Gizmos.DrawWireCube(center, size);
        }
#endif
    }
}
