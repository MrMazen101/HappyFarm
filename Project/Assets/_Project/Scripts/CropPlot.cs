using UnityEngine;

namespace HappyFarm
{
    public enum CropState { Empty, Growing, ReadyToHarvest }

    /// <summary>A soil plot: Empty -> Growing (scales up) -> ReadyToHarvest (glowing).</summary>
    public class CropPlot : MonoBehaviour, IInteractable
    {
        public static readonly System.Collections.Generic.List<CropPlot> All = new System.Collections.Generic.List<CropPlot>();

        public Transform plant;
        public Renderer[] plantRenderers;
        public Renderer soilRenderer;
        public Material growingMaterial;
        public Material readyMaterial;
        public Material soilDryMaterial;
        public Material soilWetMaterial;
        [Tooltip("Soil after digging & planting (before watering). Falls back to the dry soil.")]
        public Material soilTilledMaterial;
        public GameObject readyMarker;
        public ParticleSystem waterParticles;
        public float baseGrowTime = 18f;
        public float waterGrowthMultiplier = 2f;

        public CropState State { get; private set; } = CropState.Empty;
        public float Progress { get; private set; }
        public bool Watered { get; private set; }
        /// <summary>The thief currently busy stealing this crop (so two thieves never pick the same one).</summary>
        public bool ReservedByThief { get; set; }

        public Transform InteractTransform => transform;

        private Vector3 plantFullScale = Vector3.one;
        private float popT = 1f;

        void Awake()
        {
            if (plant != null) plantFullScale = plant.localScale;
            ApplyState();
        }

        void OnEnable() { All.Add(this); InteractableRegistry.Register(this); }
        void OnDisable() { All.Remove(this); InteractableRegistry.Unregister(this); }

        void Update()
        {
            if (State == CropState.Growing)
            {
                float mult = LevelManager.Instance != null ? LevelManager.Instance.GrowthMultiplier : 1f;
                if (Watered) mult *= waterGrowthMultiplier;
                Progress += Time.deltaTime * mult / Mathf.Max(1f, baseGrowTime);
                if (Progress >= 1f)
                {
                    Progress = 1f;
                    State = CropState.ReadyToHarvest;
                    ApplyState();
                    popT = 0f;
                }
            }

            if (plant != null)
            {
                float s;
                if (State == CropState.Growing) s = Mathf.Lerp(0.15f, 0.85f, Mathf.SmoothStep(0f, 1f, Progress));
                else if (State == CropState.ReadyToHarvest)
                {
                    s = 1f + Mathf.Sin(Time.time * 3f) * 0.04f;
                    if (popT < 1f) { popT += Time.deltaTime * 3f; s += Mathf.Sin(popT * Mathf.PI) * 0.25f; }
                }
                else s = 0f;
                plant.localScale = plantFullScale * s;
                // gentle sway
                plant.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.7f + transform.position.x) * 4f, 0f, Mathf.Cos(Time.time * 1.3f + transform.position.z) * 4f);
            }

            if (readyMarker != null && readyMarker.activeSelf)
            {
                readyMarker.transform.localPosition = new Vector3(0f, 1.3f + Mathf.Sin(Time.time * 3f) * 0.12f, 0f);
                readyMarker.transform.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
            }
        }

        private void ApplyState()
        {
            if (plant != null) plant.gameObject.SetActive(State != CropState.Empty);
            var mat = State == CropState.ReadyToHarvest ? readyMaterial : growingMaterial;
            if (plantRenderers != null && mat != null)
                foreach (var r in plantRenderers) if (r != null) r.sharedMaterial = mat;
            if (soilRenderer != null)
            {
                Material soil;
                if (State == CropState.Empty) soil = soilDryMaterial;
                else if (Watered) soil = soilWetMaterial;                       // watered soil is darker
                else soil = soilTilledMaterial != null ? soilTilledMaterial : soilDryMaterial;
                if (soil != null) soilRenderer.sharedMaterial = soil;
            }
            if (readyMarker != null) readyMarker.SetActive(State == CropState.ReadyToHarvest);
        }

        public void Plant()
        {
            State = CropState.Growing;
            Progress = 0f;
            Watered = false;
            ApplyState();
        }

        /// <summary>Waters a growing crop: darker soil, droplet effect, 2x growth speed.</summary>
        public bool Water()
        {
            if (State != CropState.Growing || Watered) return false;
            Watered = true;
            ApplyState();
            if (waterParticles != null) waterParticles.Play();
            return true;
        }

        /// <summary>Clears the plot. Returns true if there was a ripe crop.</summary>
        public bool TakeCrop()
        {
            bool had = State == CropState.ReadyToHarvest;
            State = CropState.Empty;
            Progress = 0f;
            Watered = false;
            ReservedByThief = false;
            ApplyState();
            return had;
        }

        private static ToolType Tool(PlayerController p) => p != null ? p.CurrentTool : ToolType.None;

        public bool CanInteract(PlayerController player)
        {
            switch (State)
            {
                case CropState.Empty: return Tool(player) == ToolType.Hoe;
                case CropState.Growing: return Tool(player) == ToolType.WateringBucket && !Watered;
                default: return Tool(player) == ToolType.Sickle;
            }
        }

        public string GetPrompt(PlayerController player)
        {
            var tool = Tool(player);
            switch (State)
            {
                case CropState.Empty:
                    return tool == ToolType.Hoe ? "Press [E] to Dig & Plant" : "Need Hoe from Tool Rack!";
                case CropState.Growing:
                    if (tool == ToolType.WateringBucket && !Watered) return "Press [E] to Water Crop (2x Speed)";
                    return "Growing... " + Mathf.RoundToInt(Progress * 100f) + "%" + (Watered ? "  (watered, 2x speed)" : "  -  water it for 2x speed");
                default:
                    return tool == ToolType.Sickle ? "Press [E] to Harvest" : "Need Sickle from Tool Rack!";
            }
        }

        public void Interact(PlayerController player)
        {
            if (!CanInteract(player)) return;
            if (State == CropState.Empty)
            {
                Plant();
                player.PlayToolUse();
                if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Plant);
                if (HUDController.Instance != null) HUDController.Instance.ShowToast("Dug the soil and planted seeds!");
            }
            else if (State == CropState.Growing)
            {
                if (Water())
                {
                    player.PlayToolUse();
                    if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Heal);
                    if (HUDController.Instance != null) HUDController.Instance.ShowToast("Crop watered - growing 2x faster!");
                }
            }
            else if (State == CropState.ReadyToHarvest)
            {
                TakeCrop();
                player.AddItem(ItemType.Crop, 1);
                player.PlayToolUse();
                if (LevelManager.Instance != null) LevelManager.Instance.RegisterHarvest();
                if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Collect);
                if (HUDController.Instance != null) HUDController.Instance.ShowToast("+1 Crop");
            }
        }
    }
}
