using System;
using System.Collections.Generic;
using UnityEngine;
using Perimeter.Quests;

namespace Perimeter.Core
{
    [Serializable]
    public class StoryChapter
    {
        public string id;
        public string title;

        [TextArea(3, 8)]
        public string text;

        [Tooltip("Gameplay signal that completes this chapter.")]
        public string completionSignal;

        [TextArea(1, 3)]
        public string completionSummary;

        [Tooltip("Short hint shown in the chapter card.")]
        public string objectiveHint;
    }

    [Serializable]
    public class StoryEndingInfo
    {
        public string title;
        public string epilogue;
        public int day;
        public int level;
        public int completedQuests;
        public int chaptersCompleted;
    }

    /// <summary>
    /// Hand-written story spine that ties the existing data-driven quests and
    /// world events into a complete run: arrival → first night → quarry → SOS →
    /// last stand → evacuation ending.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class StoryDirector : MonoBehaviour
    {
        public static StoryDirector Instance { get; private set; }

        public static event Action<StoryChapter> OnChapterStarted;
        public static event Action<StoryChapter> OnChapterCompleted;
        public static event Action<StoryEndingInfo> OnEndingReached;
        public static event Action<string, string> OnLoreNote;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            OnChapterStarted = null;
            OnChapterCompleted = null;
            OnEndingReached = null;
            OnLoreNote = null;
        }

        [Header("Story Chapters")]
        [SerializeField] private List<StoryChapter> chapters = new List<StoryChapter>();

        [Header("Run State")]
        [SerializeField] private int chapterIndex;
        [SerializeField] private bool endingReached;

        private readonly List<string> completedChapterIds = new List<string>();
        private readonly HashSet<string> firedSignals = new HashSet<string>();
        private readonly HashSet<string> storySignals = new HashSet<string>();
        private StoryChapter currentChapter;

        public StoryChapter CurrentChapter => currentChapter;
        public bool HasStarted => currentChapter != null;
        public bool EndingReached => endingReached;
        public int ChapterIndex => chapterIndex;
        public IReadOnlyList<StoryChapter> Chapters => chapters;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            if (chapters == null || chapters.Count == 0)
            {
                chapters = BuildDefaultChapters();
            }

            CacheStorySignals();
        }

        private void CacheStorySignals()
        {
            storySignals.Clear();
            if (chapters == null) return;

            foreach (StoryChapter chapter in chapters)
            {
                if (chapter != null && !string.IsNullOrWhiteSpace(chapter.completionSignal))
                {
                    storySignals.Add(chapter.completionSignal);
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            GameSignals.OnSignal += HandleSignal;
            QuestManager.OnQuestCompleted += HandleQuestCompleted;
        }

        private void OnDisable()
        {
            GameSignals.OnSignal -= HandleSignal;
            QuestManager.OnQuestCompleted -= HandleQuestCompleted;
        }

        private void Start()
        {
            if (SaveManager.IsLoadingSavedGame)
            {
                return;
            }

            if (chapters.Count > 0)
            {
                StartChapter(0);
            }
        }

        private static List<StoryChapter> BuildDefaultChapters()
        {
            return new List<StoryChapter>
            {
                new StoryChapter
                {
                    id = "arrival",
                    title = "Глава I. Прибытие",
                    text =
                        "Кордон «Красный Ключ» молчит. Старший егерь исчез, " +
                        "а в тайге появились заражённые. У костра ждёт Сергей — " +
                        "единственный, кто ещё держится за этот участок периметра.",
                    completionSignal = "npc.talked",
                    completionSummary = "Сергей рассказал о пропавшем после смены и предупредил: ночью мутанты идут на свет.",
                    objectiveHint = "Поговорите с Сергеем у костра."
                },
                new StoryChapter
                {
                    id = "first_night",
                    title = "Глава II. Первая ночь",
                    text =
                        "Свет костра виден далеко в тайге. С наступлением темноты " +
                        "заражённые выходят на охоту. Удержите кордон до рассвета " +
                        "и не дайте им пробить периметр.",
                    completionSignal = "night.survived",
                    completionSummary = "Первый рассвет. Мутанты отступили в тайгу, но их становится больше.",
                    objectiveHint = "Переживите ночной штурм."
                },
                new StoryChapter
                {
                    id = "quarry",
                    title = "Глава III. Серные Штольни",
                    text =
                        "Сергей говорит, что старый егерь искал на Северном хребте " +
                        "янтарь. В штольнях остались следы его экспедиции. Найдите " +
                        "залежи — янтарь нужен для УФ-прожекторов.",
                    completionSignal = "quest.completed.scout_quarry",
                    completionSummary = "Следы егеря ведут к исправному радиомаяку. Возможно, он всё ещё в эфире.",
                    objectiveHint = "Дойдите до Северного хребта / Серных Штолен."
                },
                new StoryChapter
                {
                    id = "sos",
                    title = "Глава IV. Сигнал в эфир",
                    text =
                        "На хребте стоит старый радиомаяк. Если он ещё работает, " +
                        "сигнал уйдёт за периметр. Почините маяк и вызовите " +
                        "эвакуацию — но ответ придёт не сразу.",
                    completionSignal = "beacon.sos",
                    completionSummary = "SOS ушёл в эфир. Эвакуация подтвердила приём и идёт к Красному Ключу.",
                    objectiveHint = "Отремонтируйте радиомаяк и активируйте SOS."
                },
                new StoryChapter
                {
                    id = "last_stand",
                    title = "Глава V. До рассвета",
                    text =
                        "Эвакуация будет только через два рассвета. Заражённые " +
                        "почувствовали сигнал и стягиваются к кордону со всей тайги. " +
                        "Продержитесь две ночи.",
                    completionSignal = "quest.completed.last_stand",
                    completionSummary = "Последний штурм отбит. Над тайгой слышен гул винтов — это за вами.",
                    objectiveHint = "Выживите две ночи после передачи SOS."
                }
            };
        }

        private void HandleSignal(string key, float amount)
        {
            if (string.IsNullOrWhiteSpace(key) || endingReached) return;

            // Remember story milestones even if they fire before their chapter
            // becomes active. This prevents a soft-lock when the player does
            // things out of the intended order (e.g. sends the SOS early).
            if (storySignals.Contains(key))
            {
                firedSignals.Add(key);
            }

            if (currentChapter == null) return;
            if (string.IsNullOrWhiteSpace(currentChapter.completionSignal)) return;
            if (key != currentChapter.completionSignal) return;

            CompleteCurrentChapter();
        }

        private void HandleQuestCompleted(QuestDefinition quest)
        {
            if (quest == null || endingReached || currentChapter == null) return;

            string id = string.IsNullOrWhiteSpace(quest.questId)
                ? GameSignals.NormalizeId(quest.name)
                : quest.questId;
            string signal = GameSignals.QuestCompleted(id);

            if (storySignals.Contains(signal))
            {
                firedSignals.Add(signal);
            }

            if (currentChapter.completionSignal == signal)
            {
                CompleteCurrentChapter();
            }
        }

        public void StartChapter(int index)
        {
            if (endingReached) return;
            if (index < 0 || index >= chapters.Count) return;

            chapterIndex = index;
            currentChapter = chapters[index];

            GameSignals.Emit($"story.chapter.{GameSignals.NormalizeId(currentChapter.id)}", 1f);
            OnChapterStarted?.Invoke(currentChapter);
            Debug.Log($"[Story] Chapter started: {currentChapter.title}");

            // Catch up on a milestone that fired before this chapter opened.
            if (!string.IsNullOrWhiteSpace(currentChapter.completionSignal) &&
                firedSignals.Contains(currentChapter.completionSignal))
            {
                CompleteCurrentChapter();
            }
        }

        public void CompleteCurrentChapter()
        {
            if (currentChapter == null || endingReached) return;

            StoryChapter completed = currentChapter;
            if (!completedChapterIds.Contains(completed.id))
            {
                completedChapterIds.Add(completed.id);
            }

            GameSignals.Emit($"story.chapter.completed.{GameSignals.NormalizeId(completed.id)}", 1f);
            OnChapterCompleted?.Invoke(completed);
            Debug.Log($"[Story] Chapter completed: {completed.title}");

            int nextIndex = chapterIndex + 1;
            if (nextIndex >= chapters.Count)
            {
                ReachEnding();
                return;
            }

            StartChapter(nextIndex);
        }

        public void ForceChapter(int index)
        {
            StartChapter(index);
        }

        /// <summary>Shows a readable lore note in the story card UI.</summary>
        public void ShowLoreNote(string title, string text)
        {
            OnLoreNote?.Invoke(title, text);
        }

        private void ReachEnding()
        {
            if (endingReached) return;
            endingReached = true;
            currentChapter = null;

            QuestManager quests = QuestManager.Instance;
            int completedQuests = 0;
            if (quests != null)
            {
                foreach (QuestRuntimeState state in quests.GetAllQuestStates())
                {
                    if (state.status == QuestStatus.Completed) completedQuests++;
                }
            }

            StoryEndingInfo info = new StoryEndingInfo
            {
                title = "Кордон «Красный Ключ» держится",
                epilogue =
                    "Эвакуация села на площадку у реки. Вы удержали кордон " +
                    "и передали координаты заражённого сектора. Сергей и " +
                    "немногие выжившие уходят с вами. Красный Ключ остаётся " +
                    "за спиной — до следующей смены.",
                day = TimeManager.Instance != null ? TimeManager.Instance.CurrentDay : 1,
                level = ProgressionManager.Instance != null ? ProgressionManager.Instance.Level : 1,
                completedQuests = completedQuests,
                chaptersCompleted = completedChapterIds.Count
            };

            GameSignals.Emit("game.ended", 1f);
            OnEndingReached?.Invoke(info);
            Debug.Log("[Story] Ending reached: Red Key has held.");
        }

        #region Save / Load

        [Serializable]
        private class StorySaveData
        {
            public string currentChapterId;
            public int currentChapterIndex;
            public bool endingReached;
            public List<string> completedChapters = new List<string>();
            public List<string> firedSignals = new List<string>();
        }

        public string ExportStateJson()
        {
            StorySaveData data = new StorySaveData
            {
                currentChapterId = currentChapter != null ? currentChapter.id : string.Empty,
                currentChapterIndex = chapterIndex,
                endingReached = endingReached,
                completedChapters = new List<string>(completedChapterIds),
                firedSignals = new List<string>(this.firedSignals)
            };
            return JsonUtility.ToJson(data);
        }

        public void ImportStateJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;

            StorySaveData data = JsonUtility.FromJson<StorySaveData>(json);
            if (data == null) return;

            completedChapterIds.Clear();
            if (data.completedChapters != null)
            {
                foreach (string id in data.completedChapters)
                {
                    if (!string.IsNullOrWhiteSpace(id)) completedChapterIds.Add(id);
                }
            }

            firedSignals.Clear();
            if (data.firedSignals != null)
            {
                foreach (string signal in data.firedSignals)
                {
                    if (!string.IsNullOrWhiteSpace(signal)) firedSignals.Add(signal);
                }
            }

            endingReached = data.endingReached;
            chapterIndex = Mathf.Clamp(data.currentChapterIndex, 0, Mathf.Max(0, chapters.Count - 1));

            currentChapter = null;
            if (!endingReached && chapters.Count > 0)
            {
                if (!string.IsNullOrWhiteSpace(data.currentChapterId))
                {
                    int found = chapters.FindIndex(chapter => chapter.id == data.currentChapterId);
                    if (found >= 0) chapterIndex = found;
                }

                currentChapter = chapters[chapterIndex];
                OnChapterStarted?.Invoke(currentChapter);

                if (!string.IsNullOrWhiteSpace(currentChapter.completionSignal) &&
                    firedSignals.Contains(currentChapter.completionSignal))
                {
                    CompleteCurrentChapter();
                }
            }
        }

        #endregion
    }
}
