using System.Collections.Generic;
using UnityEngine;

namespace HappyFarm
{
    public interface IInteractable
    {
        Transform InteractTransform { get; }
        /// <summary>True when pressing E would do something right now.</summary>
        bool CanInteract(PlayerController player);
        /// <summary>Text shown on screen. Return null/empty to show nothing.</summary>
        string GetPrompt(PlayerController player);
        void Interact(PlayerController player);
    }

    /// <summary>Global list of interactables so we never need scene-wide Find calls.</summary>
    public static class InteractableRegistry
    {
        public static readonly List<IInteractable> All = new List<IInteractable>();

        public static void Register(IInteractable i) { if (!All.Contains(i)) All.Add(i); }
        public static void Unregister(IInteractable i) { All.Remove(i); }

        public static IInteractable FindBest(Vector3 pos, float radius, PlayerController player)
        {
            IInteractable best = null;
            float bestScore = float.MaxValue;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var it = All[i];
                if (it == null || (it as Object) == null) { All.RemoveAt(i); continue; }
                Vector3 d = it.InteractTransform.position - pos; d.y = 0f;
                float dist = d.magnitude;
                if (dist > radius) continue;
                // Prefer things you can actually use right now.
                float score = dist + (it.CanInteract(player) ? 0f : 100f);
                if (score < bestScore) { bestScore = score; best = it; }
            }
            return best;
        }
    }
}
