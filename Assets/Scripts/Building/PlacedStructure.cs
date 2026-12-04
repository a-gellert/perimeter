using System;
using System.Collections.Generic;
using UnityEngine;

namespace Perimeter.Building
{
    /// <summary>
    /// State of a structure the player placed through the Architect tablet.
    /// Pre-built outpost structures live in the scene and are not marked, so a
    /// load cannot duplicate them.
    /// </summary>
    [Serializable]
    public class PlacedStructureState
    {
        public int blueprintIndex;
        public Vector3 position;
        public float rotationY;
        public bool completed;
        public int logs;
        public int scrap;
        public int amber;
        public float hp;
        public bool open;
        public bool armed;
    }

    [Serializable]
    public class PlacedStructureCollection
    {
        public List<PlacedStructureState> structures = new List<PlacedStructureState>();
    }

    /// <summary>
    /// Marker and serializer added to runtime-placed structures only.
    /// </summary>
    public class PlacedStructure : MonoBehaviour
    {
        [SerializeField] private int blueprintIndex;

        public int BlueprintIndex => blueprintIndex;

        public void SetBlueprintIndex(int index)
        {
            blueprintIndex = index;
        }

        public PlacedStructureState CaptureState()
        {
            PlacedStructureState state = new PlacedStructureState
            {
                blueprintIndex = blueprintIndex,
                position = transform.position,
                rotationY = transform.eulerAngles.y
            };

            GhostWall wall = GetComponent<GhostWall>();
            if (wall != null)
            {
                state.completed = wall.IsCompleted;
                state.logs = wall.CurrentLogs;
                state.scrap = wall.CurrentScrap;
                state.hp = wall.CurrentHp;
                return state;
            }

            FortifiedGate gate = GetComponent<FortifiedGate>();
            if (gate != null)
            {
                state.completed = gate.IsCompleted;
                state.logs = gate.CurrentLogs;
                state.scrap = gate.CurrentScrap;
                state.hp = gate.CurrentHp;
                state.open = gate.IsOpen;
                return state;
            }

            Watchtower tower = GetComponent<Watchtower>();
            if (tower != null)
            {
                state.completed = tower.IsCompleted;
                state.logs = tower.CurrentLogs;
                state.scrap = tower.CurrentScrap;
                return state;
            }

            AmberSpotlight spotlight = GetComponent<AmberSpotlight>();
            if (spotlight != null)
            {
                state.completed = spotlight.IsCompleted;
                state.scrap = spotlight.CurrentScrap;
                state.amber = spotlight.CurrentAmber;
                return state;
            }

            Barracks barracks = GetComponent<Barracks>();
            if (barracks != null)
            {
                state.completed = barracks.IsCompleted;
                state.logs = barracks.CurrentLogs;
                state.scrap = barracks.CurrentScrap;
                return state;
            }

            Perimeter.Combat.BearTrap trap = GetComponent<Perimeter.Combat.BearTrap>();
            if (trap != null)
            {
                state.armed = trap.IsArmed;
            }

            return state;
        }

        public void ApplyState(PlacedStructureState state)
        {
            if (state == null) return;

            blueprintIndex = state.blueprintIndex;
            transform.SetPositionAndRotation(
                state.position,
                Quaternion.Euler(0f, state.rotationY, 0f));

            GhostWall wall = GetComponent<GhostWall>();
            if (wall != null)
            {
                wall.RestoreState(state.logs, state.scrap, state.completed, state.hp);
                return;
            }

            FortifiedGate gate = GetComponent<FortifiedGate>();
            if (gate != null)
            {
                gate.RestoreState(state.logs, state.scrap, state.completed, state.open, state.hp);
                return;
            }

            Watchtower tower = GetComponent<Watchtower>();
            if (tower != null)
            {
                tower.RestoreState(state.logs, state.scrap, state.completed);
                return;
            }

            AmberSpotlight spotlight = GetComponent<AmberSpotlight>();
            if (spotlight != null)
            {
                spotlight.RestoreState(state.scrap, state.amber, state.completed);
                return;
            }

            Barracks barracks = GetComponent<Barracks>();
            if (barracks != null)
            {
                barracks.RestoreState(state.logs, state.scrap, state.completed);
                return;
            }

            Perimeter.Combat.BearTrap trap = GetComponent<Perimeter.Combat.BearTrap>();
            if (trap != null)
            {
                trap.RestoreState(state.armed);
            }
        }
    }
}
