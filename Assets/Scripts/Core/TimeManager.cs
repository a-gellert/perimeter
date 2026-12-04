using UnityEngine;

namespace Perimeter.Core
{
    /// <summary>
    /// Simulates the 24-hour taiga day/night cycle.
    /// Real-time ratio: 6 min day / 3 min night (~22.5s per in-game hour).
    /// </summary>
    public class TimeManager : MonoBehaviour
    {
        public static TimeManager Instance { get; private set; }

        [Header("Cycle Settings")]
        [Tooltip("Starting in-game hour (0.0 to 24.0)")]
        [SerializeField] private float startHour = 7.0f;

        [Tooltip("Real-time seconds for a full 24-hour cycle")]
        [SerializeField] private float dayLengthRealSec = 540.0f; // 9 minutes total

        [Header("State")]
        [SerializeField] private float currentHour = 7.0f;
        [SerializeField] private int currentDay = 1;
        [SerializeField] private DayPhase currentPhase = DayPhase.DAY;

        public float CurrentHour => currentHour;
        public int CurrentDay => currentDay;
        public DayPhase CurrentPhase => currentPhase;

        private const float ContinuousPublishInterval = 0.05f;
        private float continuousTimer;
        private int lastPublishedHour = -1;
        private int lastPublishedMinute = -1;
        private DayPhase lastPublishedPhase = (DayPhase)(-1);
        private int lastPublishedDay = -1;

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
            currentHour = startHour;
            EvaluatePhase(true);
            PublishTime(force: true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float hoursPerSec = 24.0f / dayLengthRealSec;
            float nextHour = currentHour + hoursPerSec * dt;

            if (nextHour >= 24.0f)
            {
                int daysPassed = (int)(nextHour / 24.0f);
                currentDay += daysPassed;
                GameSignals.Emit(GameSignals.DayReached(currentDay), daysPassed);
            }
            currentHour = nextHour % 24.0f;

            EvaluatePhase();
            PublishTime(dt);
        }

        public void SkipHours(int hours)
        {
            float nextHour = currentHour + (float)hours;
            if (nextHour >= 24.0f)
            {
                int daysPassed = (int)(nextHour / 24.0f);
                currentDay += daysPassed;
                GameSignals.Emit(GameSignals.DayReached(currentDay), daysPassed);
            }
            currentHour = nextHour % 24.0f;

            EvaluatePhase(true);
            PublishTime(force: true);
        }

        public void SetTime(float hour, int day)
        {
            currentHour = hour % 24.0f;
            currentDay = Mathf.Max(1, day);
            EvaluatePhase(true);
            PublishTime(force: true);
        }

        private void EvaluatePhase(bool forceEmit = false)
        {
            DayPhase newPhase;
            if (currentHour >= 5.0f && currentHour < 7.0f)
                newPhase = DayPhase.DAWN;
            else if (currentHour >= 7.0f && currentHour < 18.0f)
                newPhase = DayPhase.DAY;
            else if (currentHour >= 18.0f && currentHour < 21.0f)
                newPhase = DayPhase.DUSK;
            else
                newPhase = DayPhase.NIGHT;

            if (newPhase != currentPhase || forceEmit)
            {
                currentPhase = newPhase;
                GameEvents.TriggerDayPhaseChanged(currentPhase);
            }
        }

        private void PublishTime(float dt = -1f, bool force = false)
        {
            // Continuous (lighting / shaders) at 20 Hz, clock text only when the
            // visible minute changes. Previously both fired every frame, which
            // rebuilt the HUD string and re-evaluated the lighting 60x/second.
            if (force || dt < 0f)
            {
                continuousTimer = 0f;
                GameEvents.TriggerTimeContinuousUpdated(currentHour);
            }
            else
            {
                continuousTimer += dt;
                if (continuousTimer >= ContinuousPublishInterval)
                {
                    continuousTimer = 0f;
                    GameEvents.TriggerTimeContinuousUpdated(currentHour);
                }
            }

            int h = (int)currentHour;
            int m = (int)((currentHour - h) * 60.0f);

            if (force || h != lastPublishedHour || m != lastPublishedMinute ||
                currentPhase != lastPublishedPhase || currentDay != lastPublishedDay)
            {
                lastPublishedHour = h;
                lastPublishedMinute = m;
                lastPublishedPhase = currentPhase;
                lastPublishedDay = currentDay;
                GameEvents.TriggerTimeUpdated(h, m, currentPhase, currentDay);
            }
        }
    }
}
