using UnityEngine;

namespace HappyFarm
{
    /// <summary>Interactive farm gate that swings smoothly around its hinge.</summary>
    public class FarmGate : MonoBehaviour, IInteractable
    {
        public static FarmGate Instance { get; private set; }

        [Tooltip("The transform that rotates (placed on the hinge post).")]
        public Transform hinge;
        public float openAngle = 100f;
        public float swingSpeed = 3.5f;
        public bool startOpen = true;
        [Tooltip("Point the player must be near to use the gate (centre of the opening).")]
        public Transform interactPoint;

        public bool IsOpen { get; private set; }
        /// <summary>True while the thief is forcing the gate.</summary>
        public bool BeingForced { get; set; }

        private float currentAngle;
        private Quaternion closedRotation;

        public Transform InteractTransform => interactPoint != null ? interactPoint : transform;

        void Awake()
        {
            Instance = this;
            if (hinge == null) hinge = transform;
            closedRotation = hinge.localRotation;
            IsOpen = startOpen;
            currentAngle = IsOpen ? openAngle : 0f;
            hinge.localRotation = closedRotation * Quaternion.Euler(0f, currentAngle, 0f);
        }

        void OnEnable() { InteractableRegistry.Register(this); }
        void OnDisable() { InteractableRegistry.Unregister(this); }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            float target = IsOpen ? openAngle : 0f;
            currentAngle = Mathf.Lerp(currentAngle, target, 1f - Mathf.Exp(-swingSpeed * Time.deltaTime));
            if (Mathf.Abs(currentAngle - target) < 0.05f) currentAngle = target;
            hinge.localRotation = closedRotation * Quaternion.Euler(0f, currentAngle, 0f);
        }

        public void SetOpen(bool open)
        {
            if (IsOpen == open) return;
            IsOpen = open;
            if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Gate);
        }

        public void Toggle() { SetOpen(!IsOpen); }

        public bool CanInteract(PlayerController player) => !BeingForced;

        public string GetPrompt(PlayerController player)
        {
            if (BeingForced) return "The thief is forcing the gate! Hit him with [F]!";
            return IsOpen ? "Press [E] to Close Gate" : "Press [E] to Open Gate";
        }

        public void Interact(PlayerController player)
        {
            if (BeingForced) return;
            Toggle();
            if (HUDController.Instance != null)
                HUDController.Instance.ShowToast(IsOpen ? "Gate opened" : "Gate closed - the farm is safer at night!");
        }
    }
}
