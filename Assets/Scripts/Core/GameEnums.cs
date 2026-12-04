using System;

namespace Perimeter.Core
{
    public enum CameraMode
    {
        FPV,        // First-person view (movement, gathering, defense)
        ARCHITECT   // Top-down tablet view (building, assigning shifts)
    }

    public enum DayPhase
    {
        DAWN,       // 05:00 - 07:00
        DAY,        // 07:00 - 18:00
        DUSK,       // 18:00 - 21:00
        NIGHT       // 21:00 - 05:00
    }

    public enum ResourceType
    {
        None,
        Log,
        Scrap,
        Fuel,
        Provisions,
        TectonicAmber,
        SporeGland,
        SporeJar,
        RifleAmmo,
        Arrow,
        Bolt,
        Fish,
        Meat,
        Hide
    }

    public enum Shift
    {
        DayShift,
        NightShift,
        Resting
    }

    public enum ZoneType
    {
        CenterCabin,        // Дом Егеря
        NorthAmberQuarry,   // Серные Штольни
        SouthFishingPier,   // Рыбацкие Мостки
        WestGasStation,     // АЗС «Северная»
        EastAncientGrove    // Медвежий Бурелом
    }

    public enum BuildingType
    {
        PalisadeWall,       // Частокол
        FortifiedGate,      // Укрепленные ворота
        Watchtower,         // Смотровая вышка
        AmberSpotlight,     // Янтарный прожектор
        Barracks,           // Барак выживших
        BearTrap            // Капкан
    }

    /// <summary>
    /// Viewmodel feedback moments. The first-person hands listen to these to
    /// add weight and follow-through without the weapons knowing about the rig.
    /// </summary>
    public enum WeaponAction
    {
        AxeWindup,
        AxeStrike,
        RifleShot,
        BowDraw,
        BowRelease,
        CrossbowFire,
        CrossbowReload,
        FishingCast,
        FishingCatch
    }
}
