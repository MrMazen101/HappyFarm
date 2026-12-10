using UnityEngine;

namespace HappyFarm
{
    public enum ToolType { None, Hoe, WateringBucket, Sickle }

    /// <summary>
    /// One tool hanging on the wooden Tool Rack. Press E to equip it (the previously held tool goes back
    /// to its own slot automatically); press G to return the held tool.
    /// </summary>
    public class FarmTool : MonoBehaviour, IInteractable
    {
        public ToolType toolType = ToolType.Hoe;
        [Tooltip("Rack slot the tool rests on (also the interaction point).")]
        public Transform slot;
        [Tooltip("The tool model (its pivot is the grip).")]
        public Transform visual;
        [Tooltip("Local rotation applied while the tool is held in the player's hand.")]
        public Vector3 heldEuler = Vector3.zero;
        public Vector3 heldOffset = Vector3.zero;

        public bool IsHeld { get; private set; }
        public Transform InteractTransform => slot != null ? slot : transform;

        public static string DisplayName(ToolType t)
        {
            switch (t)
            {
                case ToolType.Hoe: return "Hoe";
                case ToolType.WateringBucket: return "Watering Bucket";
                case ToolType.Sickle: return "Sickle";
                default: return "None";
            }
        }

        void Awake() { ReturnToSlot(); }
        void OnEnable() { InteractableRegistry.Register(this); }
        void OnDisable() { InteractableRegistry.Unregister(this); }

        public bool CanInteract(PlayerController player) => !IsHeld;

        public string GetPrompt(PlayerController player)
        {
            if (IsHeld) return DisplayName(toolType) + " is in your hand  -  [G] to return it";
            return "Press [E] to take the " + DisplayName(toolType);
        }

        public void Interact(PlayerController player)
        {
            if (IsHeld) return;
            player.EquipTool(this);
        }

        /// <summary>Attach to the player's ToolHoldPoint.</summary>
        public void AttachTo(Transform holdPoint)
        {
            if (visual == null || holdPoint == null) return;
            IsHeld = true;
            visual.SetParent(holdPoint, false);
            visual.localPosition = heldOffset;
            visual.localRotation = Quaternion.Euler(heldEuler);
            visual.localScale = Vector3.one;
        }

        /// <summary>Put the tool back exactly on its rack slot.</summary>
        public void ReturnToSlot()
        {
            IsHeld = false;
            if (visual == null || slot == null) return;
            visual.SetParent(slot, false);
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one;
        }
    }
}
