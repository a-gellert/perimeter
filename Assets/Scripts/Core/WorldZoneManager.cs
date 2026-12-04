using System;
using System.Collections.Generic;
using UnityEngine;

namespace Perimeter.Core
{
    /// <summary>
    /// Manages world topography zones, boundaries, POIs and slope stamina penalties.
    /// Ported directly from Godot's WorldZoneManager.
    /// </summary>
    public class WorldZoneManager : MonoBehaviour
    {
        public static WorldZoneManager Instance { get; private set; }

        [Header("Map Boundaries (1000x1000)")]
        [SerializeField] private float halfMapSize = 500.0f;

        [Header("Outpost Bounds")]
        // The Warden's compound sits on the eastern shelf of the valley, closer to
        // the map edge so the rest of the 1000x1000m map opens up to the west/north.
        [SerializeField] private Vector3 outpostCenter = new Vector3(380.0f, 16.0f, 204.0f);
        [SerializeField] private Vector3 outpostSize = new Vector3(130.0f, 50.0f, 130.0f);

        public class POIData
        {
            public string Id;
            public string Name;
            public Vector3 Position;
            public ZoneType Zone;
            public bool Visited;
            public float DiscoveryRadius;
        }

        private Dictionary<string, POIData> pois = new Dictionary<string, POIData>();
        private ZoneType currentZone = ZoneType.CenterCabin;

        public ZoneType CurrentZone => currentZone;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            InitializePOIs();
        }

        private void InitializePOIs()
        {
            AddPOI("outpost_cabin", "Дом Егеря", new Vector3(380, 16.0f, 204), ZoneType.CenterCabin, true);
            AddPOI("gas_station", "АЗС «Северная»", new Vector3(-320, 8.0f, -40), ZoneType.WestGasStation, false);
            AddPOI("town_pharmacy", "Поселковая Аптека", new Vector3(-410, 8.0f, -90), ZoneType.WestGasStation, false);
            AddPOI("amber_quarry", "Серные Штольни", new Vector3(40, 110.0f, -380), ZoneType.NorthAmberQuarry, false);
            AddPOI("cave_entrance", "Провал Шнека №3", new Vector3(-120, 95.0f, -440), ZoneType.NorthAmberQuarry, false);
            AddPOI("fishing_pier", "Рыбацкие Мостки", new Vector3(20, 3.0f, 342), ZoneType.SouthFishingPier, false);
            AddPOI("river_crossing", "Каменистый Брод", new Vector3(255, 3.0f, 404), ZoneType.SouthFishingPier, false);
            AddPOI("ancient_grove", "Медвежий Бурелом", new Vector3(380, 20.0f, -80), ZoneType.EastAncientGrove, false);
        }

        private void AddPOI(string id, string name, Vector3 pos, ZoneType zone, bool visited, float radius = 25.0f)
        {
            pois[id] = new POIData
            {
                Id = id,
                Name = name,
                Position = pos,
                Zone = zone,
                Visited = visited,
                DiscoveryRadius = radius
            };
        }

        public ZoneType GetZoneAtPosition(Vector3 pos)
        {
            // Dead border outside map bounds
            if (Mathf.Abs(pos.x) > halfMapSize || Mathf.Abs(pos.z) > halfMapSize)
            {
                return ZoneType.CenterCabin; // Or handle dead zone
            }

            // Outpost check
            Bounds b = new Bounds(outpostCenter, outpostSize);
            if (b.Contains(pos))
                return ZoneType.CenterCabin;

            // Sectors
            if (pos.z < -150.0f)
                return ZoneType.NorthAmberQuarry;
            if (pos.z > 150.0f)
                return ZoneType.SouthFishingPier;
            if (pos.x < -100.0f)
                return ZoneType.WestGasStation;
            if (pos.x > 100.0f)
                return ZoneType.EastAncientGrove;

            return ZoneType.CenterCabin;
        }

        public string GetZoneDisplayName(ZoneType zone)
        {
            switch (zone)
            {
                case ZoneType.CenterCabin: return "Кордон «Красный Ключ» (Дом Егеря)";
                case ZoneType.NorthAmberQuarry: return "Северный Хребет / Серные Штольни";
                case ZoneType.SouthFishingPier: return "Южная Река / Рыбацкие Мостки";
                case ZoneType.WestGasStation: return "Заброшенный Поселок / АЗС";
                case ZoneType.EastAncientGrove: return "Вековая Тайга / Медвежий Бурелом";
                default: return "Тайга";
            }
        }

        public bool IsInsideBuildableZone(Vector3 worldPos)
        {
            Bounds b = new Bounds(outpostCenter, outpostSize);
            return b.Contains(worldPos);
        }

        /// <summary>Horizontal proximity test used by the outpost meal action.</summary>
        public bool IsNearOutpost(Vector3 worldPos, float radius)
        {
            float dx = worldPos.x - outpostCenter.x;
            float dz = worldPos.z - outpostCenter.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        public float EvaluateSlope(Vector3 normal)
        {
            return 1.0f - Mathf.Clamp01(normal.y);
        }

        public void CheckPOIProximity(Vector3 playerPos)
        {
            foreach (var kvp in pois)
            {
                var poi = kvp.Value;
                // Horizontal distance: POIs sit at different altitudes (mountain mine,
                // river pier), so a full 3D check would make them impossible to discover.
                float dx = playerPos.x - poi.Position.x;
                float dz = playerPos.z - poi.Position.z;
                if (!poi.Visited && (dx * dx + dz * dz) <= poi.DiscoveryRadius * poi.DiscoveryRadius)
                {
                    poi.Visited = true;
                    Debug.Log($"[WorldZoneManager] Discovered POI: {poi.Name}");
                }
            }
        }

        public void UpdatePlayerPosition(Vector3 playerPos)
        {
            ZoneType newZone = GetZoneAtPosition(playerPos);
            if (newZone != currentZone)
            {
                currentZone = newZone;
                GameEvents.TriggerZoneEntered(currentZone, GetZoneDisplayName(currentZone));
            }
            CheckPOIProximity(playerPos);
        }
    }
}
