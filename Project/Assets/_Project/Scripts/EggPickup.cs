using System.Collections.Generic;
using UnityEngine;

namespace HappyFarm
{
    public enum ItemType { Crop, Egg, Milk }

    /// <summary>Collectible on the ground. Normally an egg, but the thief can also drop a crop.</summary>
    public class EggPickup : MonoBehaviour, IInteractable
    {
        public static readonly List<EggPickup> All = new List<EggPickup>();
        public static int ActiveCount
        {
            get
            {
                int n = 0;
                foreach (var e in All) if (e != null && e.itemType == ItemType.Egg) n++;
                return n;
            }
        }

        public ItemType itemType = ItemType.Egg;
        public Transform visual;

        public bool ReservedByThief { get; set; }
        public Transform InteractTransform => transform;

        private float spawnT;
        private Vector3 visualBaseScale = Vector3.one;

        void Awake()
        {
            if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
            if (visual != null) visualBaseScale = visual.localScale;
        }

        void OnEnable() { All.Add(this); InteractableRegistry.Register(this); }
        void OnDisable() { All.Remove(this); InteractableRegistry.Unregister(this); }

        void Update()
        {
            if (visual == null) return;
            spawnT = Mathf.Min(1f, spawnT + Time.deltaTime * 2.5f);
            float pop = spawnT < 1f ? Mathf.Sin(spawnT * Mathf.PI) * 0.4f + spawnT : 1f;
            visual.localScale = visualBaseScale * pop * (1f + Mathf.Sin(Time.time * 4f + transform.position.x) * 0.04f);
        }

        public bool CanInteract(PlayerController player) => true;

        public string GetPrompt(PlayerController player)
        {
            return itemType == ItemType.Egg ? "Press [E] to Collect Egg" : "Press [E] to Pick Up " + itemType;
        }

        public void Interact(PlayerController player)
        {
            player.AddItem(itemType, 1);
            player.PlayInteract();
            if (itemType == ItemType.Egg && LevelManager.Instance != null) LevelManager.Instance.RegisterEgg();
            if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Collect);
            if (HUDController.Instance != null) HUDController.Instance.ShowToast("+1 " + itemType);
            Destroy(gameObject);
        }
    }
}
