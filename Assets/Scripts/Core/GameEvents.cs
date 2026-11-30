using System;
using UnityEngine;

namespace EchoesOfTheDeep.Core
{
    public static class GameEvents
    {
        public static event Action<GameMode> OnGameModeChanged;
        public static event Action<int> OnIslandReached;

        // Sự kiện hiển thị thông điệp cốt truyện / lời thoại kinh dị (ở giữa màn hình)
        public static event Action<string, float> OnNarrativeDisplayed;
        public static event Action OnNarrativeCleared;

        // Sự kiện hiển thị phím bấm tương tác [E]
        public static event Action<string> OnInteractionPromptChanged;
        public static event Action OnInteractionPromptCleared;

        // Sự kiện hoàn thành ghép tờ giấy (trả về độ chính xác 0f -> 1f)
        public static event Action<float> OnPaperAssembled;
        public static event Action<float> OnDreadChanged;

        public static void TriggerGameModeChanged(GameMode mode) => OnGameModeChanged?.Invoke(mode);
        public static void TriggerIslandReached(int islandIndex) => OnIslandReached?.Invoke(islandIndex);

        public static void TriggerNarrativeDisplayed(string message, float duration = 7f)
        {
            OnNarrativeDisplayed?.Invoke(message, duration);
        }

        public static void TriggerNarrativeCleared()
        {
            OnNarrativeCleared?.Invoke();
        }

        public static void TriggerInteractionPromptChanged(string prompt)
        {
            OnInteractionPromptChanged?.Invoke(prompt);
        }

        public static void TriggerInteractionPromptCleared()
        {
            OnInteractionPromptCleared?.Invoke();
        }

        public static void TriggerPaperAssembled(float accuracy)
        {
            OnPaperAssembled?.Invoke(Mathf.Clamp01(accuracy));
        }

        public static void TriggerDreadChanged(float dreadLevel)
        {
            OnDreadChanged?.Invoke(Mathf.Clamp01(dreadLevel));
        }
    }
}
