using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Perimeter.Mobile;
using Perimeter.Quests;
using Perimeter.Events;

namespace Perimeter.UI
{
    /// <summary>
    /// Small, display-only quest tracker and world-event toast.
    /// Subscribes to QuestManager / WorldEventManager static events, so it stays
    /// decoupled from the quest/event runtime and needs no per-quest code.
    /// </summary>
    public class QuestHUD : MonoBehaviour
    {
        [Header("Quest Tracker")]
        [SerializeField] private GameObject trackerPanel;
        [SerializeField] private Text trackerHeaderText;
        [SerializeField] private Text questListText;
        [Tooltip("Long quest lists are truncated to keep the tracker readable.")]
        [SerializeField] private int maxVisibleQuests = 4;

        [Header("World Event Toast")]
        [SerializeField] private GameObject eventToastPanel;
        [SerializeField] private Text eventTitleText;
        [SerializeField] private Text eventMessageText;
        [SerializeField] private float toastDuration = 5f;

        private readonly Queue<ToastMessage> toastQueue = new Queue<ToastMessage>();
        private Coroutine toastRoutine;
        private bool toastActive;
        private bool hiddenByChapter;

        private struct ToastMessage
        {
            public string Title;
            public string Message;
        }

        private void OnEnable()
        {
            QuestManager.OnQuestsChanged += RefreshTracker;
            QuestManager.OnQuestCompleted += HandleQuestCompleted;
            WorldEventManager.OnWorldEventTriggered += HandleWorldEvent;
        }

        private void OnDisable()
        {
            QuestManager.OnQuestsChanged -= RefreshTracker;
            QuestManager.OnQuestCompleted -= HandleQuestCompleted;
            WorldEventManager.OnWorldEventTriggered -= HandleWorldEvent;

            if (toastRoutine != null)
            {
                StopCoroutine(toastRoutine);
                toastRoutine = null;
            }

            toastActive = false;
            toastQueue.Clear();
        }

        private void Start()
        {
            if (trackerHeaderText != null)
            {
                trackerHeaderText.text = "АКТИВНЫЕ ЗАДАНИЯ";
            }

            // Keep a toast that may have been shown by an event fired before Start.
            if (eventToastPanel != null && toastRoutine == null)
            {
                eventToastPanel.SetActive(false);
            }

            RefreshTracker();
        }

        private void Update()
        {
            if (!PerimeterInput.IsMobile) return;

            bool hide = GameUIRoot.Instance != null && GameUIRoot.Instance.IsChapterVisible;
            if (hide == hiddenByChapter) return;

            hiddenByChapter = hide;
            if (hide)
            {
                if (trackerPanel != null) trackerPanel.SetActive(false);
            }
            else
            {
                RefreshTracker();
            }
        }

        private void RefreshTracker()
        {
            if (trackerPanel == null || questListText == null) return;

            if (hiddenByChapter)
            {
                trackerPanel.SetActive(false);
                return;
            }

            if (toastActive)
            {
                trackerPanel.SetActive(false);
                return;
            }

            if (QuestManager.Instance == null)
            {
                trackerPanel.SetActive(false);
                return;
            }

            var activeQuests = QuestManager.Instance.GetActiveQuestStates();
            if (activeQuests.Count == 0)
            {
                trackerPanel.SetActive(false);
                return;
            }

            trackerPanel.SetActive(true);

            StringBuilder builder = new StringBuilder();
            int lineCount = 0;
            int limit = maxVisibleQuests > 0 ? maxVisibleQuests : 4;
            int visibleCount = Mathf.Clamp(limit, 1, activeQuests.Count);

            for (int questIndex = 0; questIndex < visibleCount; questIndex++)
            {
                QuestRuntimeState state = activeQuests[questIndex];
                QuestDefinition definition = state.definition;

                builder.Append("<b>");
                builder.Append(state.Title);
                builder.Append("</b>");
                lineCount++;

                if (definition != null && definition.objectives != null && definition.objectives.Length > 0)
                {
                    builder.AppendLine();
                    for (int i = 0; i < definition.objectives.Length; i++)
                    {
                        QuestObjectiveDefinition objective = definition.objectives[i];
                        if (objective == null) continue;

                        bool completed = state.IsObjectiveComplete(i);
                        int progress = state.GetProgress(i);

                        builder.Append(completed ? "  <color=#8FE38F>✓</color> " : "  • ");
                        builder.Append(objective.description);
                        builder.Append("  ");
                        builder.Append(progress);
                        builder.Append('/');
                        builder.Append(objective.requiredAmount);

                        if (objective.optional)
                        {
                            builder.Append(" <i>(необяз.)</i>");
                        }

                        builder.AppendLine();
                        lineCount++;
                    }
                }
                else
                {
                    builder.AppendLine();
                    lineCount++;
                }

                if (questIndex < visibleCount - 1)
                {
                    builder.AppendLine();
                    lineCount++;
                }
            }

            if (activeQuests.Count > visibleCount)
            {
                builder.Append($"<i>…и ещё {activeQuests.Count - visibleCount}</i>");
                lineCount++;
            }

            questListText.text = builder.ToString();
            FitTrackerHeight(lineCount);
        }

        private void FitTrackerHeight(int lineCount)
        {
            if (trackerPanel == null) return;

            RectTransform rect = trackerPanel.GetComponent<RectTransform>();
            if (rect == null) return;

            // Adaptive height: never clip objectives, never cover the weapon
            // panel on short screens.
            float targetHeight = Mathf.Clamp(48f + lineCount * 14.5f, 150f, 340f);
            Vector2 size = rect.sizeDelta;
            size.y = targetHeight;
            rect.sizeDelta = size;
        }

        private void HandleQuestCompleted(QuestDefinition quest)
        {
            if (quest == null) return;

            string message = string.IsNullOrWhiteSpace(quest.completionMessage)
                ? quest.title
                : $"{quest.title} — {quest.completionMessage}";

            ShowToast("ЗАДАНИЕ ВЫПОЛНЕНО", message);
        }

        private void HandleWorldEvent(WorldEventDefinition worldEvent)
        {
            if (worldEvent == null) return;
            ShowToast(worldEvent.title, worldEvent.message);
        }

        private void ShowToast(string title, string message)
        {
            if (eventToastPanel == null) return;
            if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(message)) return;

            toastQueue.Enqueue(new ToastMessage { Title = title, Message = message });

            if (toastRoutine == null)
            {
                toastRoutine = StartCoroutine(ProcessToastQueue());
            }
        }

        private IEnumerator ProcessToastQueue()
        {
            while (toastQueue.Count > 0)
            {
                ToastMessage toast = toastQueue.Dequeue();

                if (eventTitleText != null) eventTitleText.text = toast.Title;
                if (eventMessageText != null) eventMessageText.text = toast.Message;
                if (eventToastPanel != null) eventToastPanel.SetActive(true);

                // The toast shares the top-right/banner space with the quest
                // tracker. Hide the tracker while a message is on screen so the
                // two panels never overlap.
                toastActive = true;
                if (trackerPanel != null) trackerPanel.SetActive(false);

                yield return new WaitForSecondsRealtime(toastDuration);
            }

            if (eventToastPanel != null) eventToastPanel.SetActive(false);
            toastActive = false;
            toastRoutine = null;
            RefreshTracker();
        }
    }
}
