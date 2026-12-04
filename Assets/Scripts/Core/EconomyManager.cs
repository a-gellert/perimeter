using System;
using System.Collections.Generic;
using UnityEngine;

namespace Perimeter.Core
{
    /// <summary>
    /// Economy and Resource Management for Perimeter.
    /// Manages player carried resources (e.g. logs on shoulder) and base storage.
    /// Ported directly from Godot's EconomyManager.
    /// </summary>
    public class EconomyManager : MonoBehaviour
    {
        public static EconomyManager Instance { get; private set; }

        [Header("Player Carry Limits")]
        [SerializeField] private int maxShoulderLogs = 3;

        [Header("Player Current Carry")]
        [SerializeField] private int playerLogs = 0;
        [SerializeField] private int playerFuel = 0;
        [SerializeField] private int playerScrap = 0;
        [SerializeField] private int playerRations = 2;

        [Header("Base Storage")]
        [SerializeField] private int baseLogs = 12;
        [SerializeField] private int baseScrap = 25;
        [SerializeField] private int baseFuel = 2;
        [SerializeField] private int baseRations = 10;
        [SerializeField] private int baseAmber = 0;
        [SerializeField] private int baseCannedSpores = 0;
        [SerializeField] private int baseRawSpores = 0;
        [SerializeField] private int baseAmmoRifle = 12;
        [SerializeField] private int baseArrows = 20;
        [SerializeField] private int baseBolts = 12;
        [SerializeField] private int baseFish = 0;
        [SerializeField] private int baseMeat = 0;
        [SerializeField] private int baseHides = 0;

        public int PlayerLogs => playerLogs;
        public int MaxShoulderLogs => maxShoulderLogs;
        public int PlayerFuel => playerFuel;
        public int PlayerScrap => playerScrap;
        public int PlayerRations => playerRations;

        public int BaseLogs => baseLogs;
        public int BaseScrap => baseScrap;
        public int BaseFuel => baseFuel;
        public int BaseRations => baseRations;
        public int BaseAmber => baseAmber;
        public int BaseCannedSpores => baseCannedSpores;
        public int BaseRawSpores => baseRawSpores;
        public int BaseAmmoRifle => baseAmmoRifle;
        public int BaseArrows => baseArrows;
        public int BaseBolts => baseBolts;
        public int BaseFish => baseFish;
        public int BaseMeat => baseMeat;
        public int BaseHides => baseHides;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            PublishAll();
        }

        public void PublishAll()
        {
            GameEvents.TriggerLogsCarriedChanged(playerLogs, maxShoulderLogs);
            GameEvents.TriggerResourceChanged(ResourceType.Log, baseLogs);
            GameEvents.TriggerResourceChanged(ResourceType.Scrap, baseScrap);
            GameEvents.TriggerResourceChanged(ResourceType.Fuel, baseFuel);
            GameEvents.TriggerResourceChanged(ResourceType.TectonicAmber, baseAmber);
            GameEvents.TriggerResourceChanged(ResourceType.SporeJar, baseCannedSpores);
            GameEvents.TriggerResourceChanged(ResourceType.SporeGland, baseRawSpores);
            GameEvents.TriggerResourceChanged(ResourceType.RifleAmmo, baseAmmoRifle);
            GameEvents.TriggerResourceChanged(ResourceType.Arrow, baseArrows);
            GameEvents.TriggerResourceChanged(ResourceType.Bolt, baseBolts);
            GameEvents.TriggerResourceChanged(ResourceType.Fish, baseFish);
            GameEvents.TriggerResourceChanged(ResourceType.Meat, baseMeat);
            GameEvents.TriggerResourceChanged(ResourceType.Hide, baseHides);
            GameEvents.TriggerResourceChanged(ResourceType.Provisions, baseRations);
        }

        #region Logs on Shoulder
        public void SetMaxShoulderLogs(int newMax)
        {
            maxShoulderLogs = Mathf.Max(1, newMax);
            playerLogs = Mathf.Min(playerLogs, maxShoulderLogs);
            GameEvents.TriggerLogsCarriedChanged(playerLogs, maxShoulderLogs);
            GameSignals.Emit("economy.carry_capacity", maxShoulderLogs);
        }

        public bool CanPickupLog() => playerLogs < maxShoulderLogs;

        public bool PickupLog()
        {
            if (CanPickupLog())
            {
                playerLogs++;
                GameEvents.TriggerLogsCarriedChanged(playerLogs, maxShoulderLogs);
                GameSignals.Emit(GameSignals.ResourcePickup(ResourceType.Log));
                return true;
            }
            return false;
        }

        public bool DropLog()
        {
            if (playerLogs > 0)
            {
                playerLogs--;
                GameEvents.TriggerLogsCarriedChanged(playerLogs, maxShoulderLogs);
                return true;
            }
            return false;
        }

        public int DepositLogsToBase()
        {
            int deposited = playerLogs;
            baseLogs += deposited;
            playerLogs = 0;
            GameEvents.TriggerLogsCarriedChanged(playerLogs, maxShoulderLogs);
            GameEvents.TriggerResourceChanged(ResourceType.Log, baseLogs);
            if (deposited > 0) GameSignals.Emit(GameSignals.ResourceGain(ResourceType.Log), deposited);
            return deposited;
        }

        public bool TakeLogsFromBase(int amount = 1)
        {
            if (baseLogs >= amount && (playerLogs + amount) <= maxShoulderLogs)
            {
                baseLogs -= amount;
                playerLogs += amount;
                GameEvents.TriggerLogsCarriedChanged(playerLogs, maxShoulderLogs);
                GameEvents.TriggerResourceChanged(ResourceType.Log, baseLogs);
                return true;
            }
            return false;
        }
        #endregion

        #region Resource Modifiers
        public void AddResource(ResourceType type, int amount)
        {
            switch (type)
            {
                case ResourceType.Log:
                    baseLogs += amount;
                    GameEvents.TriggerResourceChanged(ResourceType.Log, baseLogs);
                    break;
                case ResourceType.Scrap:
                    baseScrap += amount;
                    GameEvents.TriggerResourceChanged(ResourceType.Scrap, baseScrap);
                    break;
                case ResourceType.Fuel:
                    baseFuel += amount;
                    GameEvents.TriggerResourceChanged(ResourceType.Fuel, baseFuel);
                    break;
                case ResourceType.TectonicAmber:
                    baseAmber += amount;
                    GameEvents.TriggerResourceChanged(ResourceType.TectonicAmber, baseAmber);
                    break;
                case ResourceType.SporeJar:
                    baseCannedSpores += amount;
                    GameEvents.TriggerResourceChanged(ResourceType.SporeJar, baseCannedSpores);
                    break;
                case ResourceType.SporeGland:
                    baseRawSpores += amount;
                    GameEvents.TriggerResourceChanged(ResourceType.SporeGland, baseRawSpores);
                    break;
                case ResourceType.RifleAmmo:
                    baseAmmoRifle += amount;
                    GameEvents.TriggerResourceChanged(ResourceType.RifleAmmo, baseAmmoRifle);
                    break;
                case ResourceType.Arrow:
                    baseArrows += amount;
                    GameEvents.TriggerResourceChanged(ResourceType.Arrow, baseArrows);
                    break;
                case ResourceType.Bolt:
                    baseBolts += amount;
                    GameEvents.TriggerResourceChanged(ResourceType.Bolt, baseBolts);
                    break;
                case ResourceType.Fish:
                    baseFish += amount;
                    GameEvents.TriggerResourceChanged(ResourceType.Fish, baseFish);
                    break;
                case ResourceType.Meat:
                    baseMeat += amount;
                    GameEvents.TriggerResourceChanged(ResourceType.Meat, baseMeat);
                    break;
                case ResourceType.Hide:
                    baseHides += amount;
                    GameEvents.TriggerResourceChanged(ResourceType.Hide, baseHides);
                    break;
                case ResourceType.Provisions:
                    baseRations += amount;
                    GameEvents.TriggerResourceChanged(ResourceType.Provisions, baseRations);
                    break;
            }

            if (amount > 0 && type != ResourceType.None)
            {
                GameSignals.Emit(GameSignals.ResourceGain(type), amount);
            }
        }

        public bool ConsumeResource(ResourceType type, int amount)
        {
            switch (type)
            {
                case ResourceType.Log:
                    if (baseLogs >= amount) { baseLogs -= amount; GameEvents.TriggerResourceChanged(ResourceType.Log, baseLogs); return true; }
                    return false;
                case ResourceType.Scrap:
                    if (baseScrap >= amount) { baseScrap -= amount; GameEvents.TriggerResourceChanged(ResourceType.Scrap, baseScrap); return true; }
                    return false;
                case ResourceType.Fuel:
                    if (baseFuel >= amount) { baseFuel -= amount; GameEvents.TriggerResourceChanged(ResourceType.Fuel, baseFuel); return true; }
                    return false;
                case ResourceType.TectonicAmber:
                    if (baseAmber >= amount) { baseAmber -= amount; GameEvents.TriggerResourceChanged(ResourceType.TectonicAmber, baseAmber); return true; }
                    return false;
                case ResourceType.SporeJar:
                    if (baseCannedSpores >= amount) { baseCannedSpores -= amount; GameEvents.TriggerResourceChanged(ResourceType.SporeJar, baseCannedSpores); return true; }
                    return false;
                case ResourceType.SporeGland:
                    if (baseRawSpores >= amount) { baseRawSpores -= amount; GameEvents.TriggerResourceChanged(ResourceType.SporeGland, baseRawSpores); return true; }
                    return false;
                case ResourceType.RifleAmmo:
                    if (baseAmmoRifle >= amount) { baseAmmoRifle -= amount; GameEvents.TriggerResourceChanged(ResourceType.RifleAmmo, baseAmmoRifle); return true; }
                    return false;
                case ResourceType.Arrow:
                    if (baseArrows >= amount) { baseArrows -= amount; GameEvents.TriggerResourceChanged(ResourceType.Arrow, baseArrows); return true; }
                    return false;
                case ResourceType.Bolt:
                    if (baseBolts >= amount) { baseBolts -= amount; GameEvents.TriggerResourceChanged(ResourceType.Bolt, baseBolts); return true; }
                    return false;
                case ResourceType.Fish:
                    if (baseFish >= amount) { baseFish -= amount; GameEvents.TriggerResourceChanged(ResourceType.Fish, baseFish); return true; }
                    return false;
                case ResourceType.Meat:
                    if (baseMeat >= amount) { baseMeat -= amount; GameEvents.TriggerResourceChanged(ResourceType.Meat, baseMeat); return true; }
                    return false;
                case ResourceType.Hide:
                    if (baseHides >= amount) { baseHides -= amount; GameEvents.TriggerResourceChanged(ResourceType.Hide, baseHides); return true; }
                    return false;
                case ResourceType.Provisions:
                    if (baseRations >= amount) { baseRations -= amount; GameEvents.TriggerResourceChanged(ResourceType.Provisions, baseRations); return true; }
                    return false;
                default:
                    return false;
            }
        }

        public int GetResourceCount(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Log: return baseLogs;
                case ResourceType.Scrap: return baseScrap;
                case ResourceType.Fuel: return baseFuel;
                case ResourceType.TectonicAmber: return baseAmber;
                case ResourceType.SporeJar: return baseCannedSpores;
                case ResourceType.SporeGland: return baseRawSpores;
                case ResourceType.RifleAmmo: return baseAmmoRifle;
                case ResourceType.Arrow: return baseArrows;
                case ResourceType.Bolt: return baseBolts;
                case ResourceType.Fish: return baseFish;
                case ResourceType.Meat: return baseMeat;
                case ResourceType.Hide: return baseHides;
                case ResourceType.Provisions: return baseRations;
                default: return 0;
            }
        }

        public void LoadData(int logs, int scrap, int fuel, int rations, int amber, int spores, int ammo,
            int carriedLogs = 0, int carriedRations = 0, int arrows = -1, int bolts = -1, int fish = -1,
            int meat = -1, int hides = -1, int rawSpores = -1)
        {
            if (arrows >= 0) baseArrows = arrows;
            if (bolts >= 0) baseBolts = bolts;
            if (fish >= 0) baseFish = fish;
            if (meat >= 0) baseMeat = meat;
            if (hides >= 0) baseHides = hides;
            if (rawSpores >= 0) baseRawSpores = rawSpores;
            baseLogs = Mathf.Max(0, logs);
            baseScrap = Mathf.Max(0, scrap);
            baseFuel = Mathf.Max(0, fuel);
            baseRations = Mathf.Max(0, rations);
            baseAmber = Mathf.Max(0, amber);
            baseCannedSpores = Mathf.Max(0, spores);
            baseAmmoRifle = Mathf.Max(0, ammo);

            playerLogs = Mathf.Clamp(carriedLogs, 0, maxShoulderLogs);
            playerRations = Mathf.Max(0, carriedRations);

            PublishAll();
        }
        #endregion
    }
}
