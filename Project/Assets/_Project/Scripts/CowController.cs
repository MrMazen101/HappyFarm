using UnityEngine;

namespace HappyFarm
{
    /// <summary>Wandering cow with a milk cooldown. Boundary-clamped movement, no NavMesh needed.</summary>
    public class CowController : MonoBehaviour, IInteractable
    {
        public float walkSpeed = 1.1f;
        public float turnSpeed = 120f;
        public Vector2 idleTimeRange = new Vector2(2f, 5f);
        public float milkCooldown = 15f;
        public GameObject milkReadyIndicator;
        public ProceduralAnimator procAnim;
        public Animator animator;

        public bool MilkReady => milkTimer <= 0f;
        public Transform InteractTransform => transform;

        private Vector3 target;
        private float idleTimer;
        private float milkTimer;
        private bool moving;
        private float pauseTimer;
        private Vector3 indicatorBase;
        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
        private static readonly int InteractHash = Animator.StringToHash("Interact");
        private bool hasMovingParam, hasInteractParam;

        void Start()
        {
            milkTimer = Random.Range(0f, 4f);
            idleTimer = Random.Range(0.5f, 2f);
            target = transform.position;
            if (milkReadyIndicator != null) indicatorBase = milkReadyIndicator.transform.localPosition;
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                foreach (var p in animator.parameters)
                {
                    if (p.nameHash == IsMovingHash) hasMovingParam = true;
                    if (p.nameHash == InteractHash) hasInteractParam = true;
                }
            }
        }

        void OnEnable() { InteractableRegistry.Register(this); }
        void OnDisable() { InteractableRegistry.Unregister(this); }

        void Update()
        {
            float dt = Time.deltaTime;
            if (milkTimer > 0f) milkTimer -= dt;
            if (milkReadyIndicator != null)
            {
                milkReadyIndicator.SetActive(MilkReady);
                if (MilkReady)
                {
                    milkReadyIndicator.transform.localPosition = indicatorBase + Vector3.up * (Mathf.Sin(Time.time * 3f) * 0.15f);
                    milkReadyIndicator.transform.Rotate(0f, 80f * dt, 0f, Space.World);
                }
            }

            Wander(dt);

            if (procAnim != null) procAnim.SetMoveAmount(moving ? 1f : 0f);
            if (hasMovingParam) animator.SetBool(IsMovingHash, moving);
        }

        private void Wander(float dt)
        {
            if (pauseTimer > 0f) { pauseTimer -= dt; moving = false; return; }

            var area = FarmArea.Instance;
            Vector3 to = target - transform.position; to.y = 0f;
            if (to.magnitude < 0.3f)
            {
                moving = false;
                idleTimer -= dt;
                if (idleTimer <= 0f)
                {
                    idleTimer = Random.Range(idleTimeRange.x, idleTimeRange.y);
                    target = area != null ? FarmArea.RandomPointIn(area.cowZone) : transform.position + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
                    target.y = transform.position.y;
                }
                return;
            }

            Quaternion look = Quaternion.LookRotation(to.normalized);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * dt);
            // only walk once roughly facing the target: looks far more natural
            if (Quaternion.Angle(transform.rotation, look) < 35f)
            {
                moving = true;
                Vector3 next = transform.position + transform.forward * walkSpeed * dt;
                if (area != null) next = area.ClampInside(next, 1.2f);
                transform.position = next;
            }
            else moving = false;
        }

        public bool CanInteract(PlayerController player) => MilkReady;

        public string GetPrompt(PlayerController player)
        {
            return MilkReady ? "Press [E] to Milk Cow" : "Cow is resting... milk in " + Mathf.CeilToInt(milkTimer) + "s";
        }

        public void Interact(PlayerController player)
        {
            if (!MilkReady) return;
            milkTimer = milkCooldown;
            pauseTimer = 1.5f;
            moving = false;
            if (procAnim != null) procAnim.Pulse(0.12f);
            if (hasInteractParam) animator.SetTrigger(InteractHash);
            player.AddItem(ItemType.Milk, 1);
            player.PlayInteract();
            if (LevelManager.Instance != null) LevelManager.Instance.RegisterMilk();
            if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Moo);
            if (HUDController.Instance != null) HUDController.Instance.ShowToast("+1 Milk");
        }
    }
}
