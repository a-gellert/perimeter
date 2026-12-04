using UnityEngine;

namespace Perimeter.AI
{
    /// <summary>
    /// Basic Sleeper mutant (former human town inhabitant).
    /// Sluggish, common nocturnal attacker.
    /// Ported directly from Godot's SleeperMutant.
    /// </summary>
    public class SleeperMutant : MutantBase
    {
        protected override void Awake()
        {
            maxHealth = 60.0f;
            baseSpeed = 3.5f;
            attackDamage = 14.0f;
            attackRate = 1.2f;
            base.Awake();
        }
    }
}
