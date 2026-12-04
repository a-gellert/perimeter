using System;
using System.Collections.Generic;
using UnityEngine;
using Perimeter.Core;
using Perimeter.Environment;

namespace Perimeter.Hunting
{
    /// <summary>How much meat and hide a harvested animal provides.</summary>
    [Serializable]
    public struct HuntingYield
    {
        public int Meat;
        public int Hide;

        public HuntingYield(int meat, int hide)
        {
            Meat = Mathf.Max(0, meat);
            Hide = Mathf.Max(0, hide);
        }
    }

    /// <summary>
    /// Small self-contained hunting module. It owns the species yield table,
    /// keeps per-run statistics and emits gameplay signals that quests and
    /// progression can listen to.
    /// </summary>
    public class HuntingManager : MonoBehaviour
    {
        public static HuntingManager Instance { get; private set; }

        [Header("Statistics")]
        [SerializeField] private int totalKills;
        [SerializeField] private int totalMeatHarvested;
        [SerializeField] private int totalHidesHarvested;
        [SerializeField] private List<WildlifeKind> killedSpecies = new List<WildlifeKind>();

        public int TotalKills => totalKills;
        public int TotalMeatHarvested => totalMeatHarvested;
        public int TotalHidesHarvested => totalHidesHarvested;

        public event Action<WildlifeKind, float> AnimalKilled;
        public event Action<WildlifeKind, HuntingYield> AnimalHarvested;

        /// <summary>Returns a manager, creating one on the wildlife root if needed.</summary>
        public static HuntingManager EnsureInstance(Transform parent = null)
        {
            if (Instance != null) return Instance;

            GameObject host = parent != null ? parent.gameObject : new GameObject("[HuntingManager]");
            HuntingManager manager = host.GetComponent<HuntingManager>();
            if (manager == null) manager = host.AddComponent<HuntingManager>();
            return manager;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Yield table scaled by the individual animal's size. A large buck
        /// gives more meat and a larger hide than a small doe or a hare.
        /// </summary>
        public static HuntingYield GetYield(WildlifeKind kind, float sizeScale)
        {
            float baseMeat;
            float baseHide;

            switch (kind)
            {
                case WildlifeKind.Rabbit:
                    baseMeat = 1.0f;
                    baseHide = 1.0f;
                    break;
                case WildlifeKind.Squirrel:
                    baseMeat = 0.0f;
                    baseHide = 1.0f;
                    break;
                case WildlifeKind.Deer:
                    baseMeat = 4.0f;
                    baseHide = 2.0f;
                    break;
                case WildlifeKind.Boar:
                    baseMeat = 6.0f;
                    baseHide = 2.0f;
                    break;
                case WildlifeKind.Wolf:
                    baseMeat = 4.0f;
                    baseHide = 2.0f;
                    break;
                case WildlifeKind.Fox:
                    baseMeat = 2.0f;
                    baseHide = 1.0f;
                    break;
                case WildlifeKind.Bear:
                    baseMeat = 12.0f;
                    baseHide = 5.0f;
                    break;
                case WildlifeKind.Owl:
                    baseMeat = 0.0f;
                    baseHide = 1.0f;
                    break;
                case WildlifeKind.Hedgehog:
                    baseMeat = 1.0f;
                    baseHide = 1.0f;
                    break;
                default:
                    baseMeat = 1.0f;
                    baseHide = 1.0f;
                    break;
            }

            float size = Mathf.Clamp(sizeScale, 0.6f, 1.6f);
            int meat = Mathf.Max(0, Mathf.RoundToInt(baseMeat * size));
            int hide = Mathf.Max(0, Mathf.RoundToInt(baseHide * size));

            // Every harvestable animal leaves at least a small pelt.
            if (baseHide > 0f && hide <= 0) hide = 1;

            return new HuntingYield(meat, hide);
        }

        public static string GetSpeciesName(WildlifeKind kind)
        {
            switch (kind)
            {
                case WildlifeKind.Rabbit: return "заяц";
                case WildlifeKind.Squirrel: return "белка";
                case WildlifeKind.Deer: return "олень";
                case WildlifeKind.Boar: return "кабан";
                case WildlifeKind.Wolf: return "волк";
                case WildlifeKind.Fox: return "лиса";
                case WildlifeKind.Bear: return "медведь";
                case WildlifeKind.Owl: return "сова";
                case WildlifeKind.Hedgehog: return "ёж";
                default: return "зверь";
            }
        }

        public void NotifyKilled(WildlifeKind kind, float sizeScale, Vector3 position)
        {
            totalKills++;
            killedSpecies.Add(kind);

            AnimalKilled?.Invoke(kind, sizeScale);

            GameSignals.Emit("hunting.animal_killed");
            GameSignals.Emit($"hunting.killed.{GameSignals.NormalizeId(kind.ToString())}");
            Debug.Log($"[Hunting] {GetSpeciesName(kind)} killed at {position}. Total kills: {totalKills}.");
        }

        public void NotifyHarvested(WildlifeKind kind, HuntingYield yield)
        {
            totalMeatHarvested += yield.Meat;
            totalHidesHarvested += yield.Hide;

            AnimalHarvested?.Invoke(kind, yield);

            GameSignals.Emit("hunting.animal_harvested");
            Debug.Log($"[Hunting] Harvested {GetSpeciesName(kind)}: meat +{yield.Meat}, hides +{yield.Hide}.");
        }
    }
}
