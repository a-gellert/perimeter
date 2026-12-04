using UnityEngine;
using Perimeter.Core;

namespace Perimeter.Interaction
{
    /// <summary>
    /// A readable lore note. The first read grants a small amount of experience
    /// and shows the note in the story card UI; later reads simply repeat the text.
    /// </summary>
    public class StoryNote : MonoBehaviour, IInteractable
    {
        [SerializeField] private string noteId = "note";
        [SerializeField] private string title = "Запись";
        [TextArea(3, 10)]
        [SerializeField] private string text = string.Empty;
        [SerializeField] private int experienceReward = 25;

        private bool read;

        public string GetInteractionPrompt()
        {
            return read ? "[E] Перечитать запись" : "[E] Прочитать запись";
        }

        public bool CanInteract(GameObject player)
        {
            return true;
        }

        public void Interact(GameObject player)
        {
            bool firstRead = !read;
            read = true;

            if (StoryDirector.Instance != null)
            {
                StoryDirector.Instance.ShowLoreNote(title, text);
            }

            if (firstRead && experienceReward > 0 && ProgressionManager.Instance != null)
            {
                ProgressionManager.Instance.AddExperience(experienceReward, $"note:{noteId}");
            }

            GameSignals.Emit($"story.note.read.{GameSignals.NormalizeId(noteId)}", 1f);
        }
    }
}
