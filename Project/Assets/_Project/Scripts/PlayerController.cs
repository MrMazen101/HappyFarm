using UnityEngine;

namespace HappyFarm
{
    /// <summary>Player movement, interaction, combat, eating, health and inventory.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        [Header("Movement")]
        public float moveSpeed = 5.5f;
        public float turnSpeed = 720f;
        public float gravity = -20f;
        public Transform cameraTransform;

        [Header("Interaction / Shout")]
        public float interactRadius = 2.4f;
        [Tooltip("Max horizontal (XZ) distance for the shout to scare the fox.")]
        public float shoutRange = 12f;
        public float attackCooldown = 0.6f;
        [Tooltip("2D AudioSource that plays the shout clip.")]
        public AudioSource shoutSource;
        public AudioClip shoutClip;

        [Header("Tools")]
        [Tooltip("Where an equipped tool is attached (right hand / side).")]
        public Transform toolHoldPoint;

        [Header("Health")]
        public int maxHP = 100;

        [Header("Visuals")]
        public ProceduralAnimator procAnim;
        public Animator animator;
        public ParticleSystem healParticles;
        public ParticleSystem hitParticles;

        public int HP { get; private set; }
        public int Crops { get; private set; }
        public int Eggs { get; private set; }
        public int Milk { get; private set; }
        public IInteractable CurrentInteractable { get; private set; }
        public FarmTool HeldTool { get; private set; }
        public ToolType CurrentTool => HeldTool != null ? HeldTool.toolType : ToolType.None;

        /// <summary>True when the fox is raiding, not fleeing, and within shout range (XZ distance).</summary>
        public bool CanShoutAtFox
        {
            get
            {
                var t = ThiefAI.Instance;
                return t != null && t.CanBeShouted && t.HorizontalDistance(transform.position) <= shoutRange;
            }
        }

        private CharacterController cc;
        private Quaternion holdBaseRot = Quaternion.identity;
        private float toolUseT = 1f;
        private ToolType toolUseType;
        private float verticalVel;
        private float attackTimer;
        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
        private static readonly int InteractHash = Animator.StringToHash("Interact");
        private bool hasMovingParam, hasInteractParam;

        void Awake()
        {
            Instance = this;
            cc = GetComponent<CharacterController>();
            HP = maxHP;
            if (toolHoldPoint != null) holdBaseRot = toolHoldPoint.localRotation;
            if (shoutSource != null)
            {
                shoutSource.playOnAwake = false;
                shoutSource.spatialBlend = 0f;
                shoutSource.volume = 1f;
                if (shoutClip != null) shoutSource.clip = shoutClip;
            }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                foreach (var p in animator.parameters)
                {
                    if (p.nameHash == IsMovingHash) hasMovingParam = true;
                    if (p.nameHash == InteractHash) hasInteractParam = true;
                }
            }
        }

        void Update()
        {
            bool playing = GameManager.Instance == null || GameManager.Instance.IsPlaying;
            float dt = Time.deltaTime;
            attackTimer -= dt;

            Vector2 input = playing ? GameInput.Move() : Vector2.zero;
            Vector3 move = new Vector3(input.x, 0f, input.y);
            if (cameraTransform != null)
            {
                Vector3 f = cameraTransform.forward; f.y = 0f; f.Normalize();
                Vector3 r = cameraTransform.right; r.y = 0f; r.Normalize();
                move = f * input.y + r * input.x;
            }

            if (move.sqrMagnitude > 0.001f)
            {
                Quaternion look = Quaternion.LookRotation(move.normalized);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * dt);
            }

            verticalVel = cc.isGrounded ? -2f : verticalVel + gravity * dt;
            Vector3 vel = move * moveSpeed + Vector3.up * verticalVel;
            if (cc.enabled) cc.Move(vel * dt);

            bool isMoving = move.sqrMagnitude > 0.01f;
            if (procAnim != null) procAnim.SetMoveAmount(isMoving ? 1f : 0f);
            if (hasMovingParam) animator.SetBool(IsMovingHash, isMoving);

            if (!playing) { CurrentInteractable = null; return; }

            CurrentInteractable = InteractableRegistry.FindBest(transform.position, interactRadius, this);
            if (GameInput.InteractDown() && CurrentInteractable != null && CurrentInteractable.CanInteract(this))
                CurrentInteractable.Interact(this);

            if (GameInput.AttackDown()) TryShout();
            if (GameInput.EatDown()) TryEat();
            if (GameInput.ReturnToolDown()) ReturnTool(true);
        }

        void LateUpdate()
        {
            // procedural tool-use animation on the hold point: swing (hoe / sickle) or pour tilt (bucket)
            if (toolHoldPoint == null) return;
            if (toolUseT < 1f)
            {
                toolUseT += Time.deltaTime / 0.55f;
                float k = Mathf.Sin(Mathf.Clamp01(toolUseT) * Mathf.PI);
                Quaternion use = toolUseType == ToolType.WateringBucket
                    ? Quaternion.Euler(0f, 0f, -80f * Mathf.Clamp01(k * 1.6f))           // tip the bucket forward/sideways
                    : Quaternion.Euler(95f * k, 0f, toolUseType == ToolType.Sickle ? -35f * k : 0f); // chop / slash
                toolHoldPoint.localRotation = holdBaseRot * use;
            }
            else toolHoldPoint.localRotation = Quaternion.Slerp(toolHoldPoint.localRotation, holdBaseRot, 1f - Mathf.Exp(-12f * Time.deltaTime));
        }

        // ------------------------------------------------------------------ tools

        public void EquipTool(FarmTool tool)
        {
            if (tool == null || tool == HeldTool) return;
            if (HeldTool != null) HeldTool.ReturnToSlot(); // previous tool goes back to its own slot
            HeldTool = tool;
            tool.AttachTo(toolHoldPoint);
            PlayInteract();
            if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Plant);
            if (HUDController.Instance != null) HUDController.Instance.ShowToast("Equipped: " + FarmTool.DisplayName(tool.toolType) + "   ([G] to return)");
        }

        public void ReturnTool(bool showMessage)
        {
            if (HeldTool == null)
            {
                if (showMessage && HUDController.Instance != null) HUDController.Instance.ShowToast("You are not holding a tool.");
                return;
            }
            var name = FarmTool.DisplayName(HeldTool.toolType);
            HeldTool.ReturnToSlot();
            HeldTool = null;
            if (showMessage && HUDController.Instance != null) HUDController.Instance.ShowToast(name + " returned to the Tool Rack");
        }

        /// <summary>Plays the swing / pour animation for the held tool.</summary>
        public void PlayToolUse()
        {
            toolUseType = CurrentTool;
            toolUseT = 0f;
            PlayInteract();
        }

        // ------------------------------------------------------------------ shout

        private void TryShout()
        {
            if (attackTimer > 0f) return;
            var thief = ThiefAI.Instance;
            if (thief == null || !thief.CanBeShouted) return; // nothing to shout at (fleeing / not raiding)

            if (thief.HorizontalDistance(transform.position) > shoutRange)
            {
                // only a hint - does not use up the shout cooldown
                if (HUDController.Instance != null) HUDController.Instance.ShowToast("Get closer to the Fox and press [F]!");
                return;
            }
            attackTimer = attackCooldown;

            // face the fox, shout, play the voice clip at full volume (2D)
            Vector3 d = thief.transform.position - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d.normalized);
            if (procAnim != null) { procAnim.Lunge(); procAnim.Pulse(0.12f); }
            if (shoutSource != null)
            {
                var clip = shoutClip != null ? shoutClip : shoutSource.clip;
                if (clip != null) { shoutSource.Stop(); shoutSource.clip = clip; shoutSource.volume = 1f; shoutSource.Play(); }
            }
            if (HUDController.Instance != null) HUDController.Instance.ShowShout("سنكر لا تسرق!", "Swiper, no swiping!");
            thief.ShoutedAt(transform.position);
        }

        public void PlayInteract()
        {
            if (procAnim != null) procAnim.Pulse(0.1f);
            if (hasInteractParam) animator.SetTrigger(InteractHash);
        }

        public void AddItem(ItemType type, int amount)
        {
            switch (type)
            {
                case ItemType.Crop: Crops += amount; break;
                case ItemType.Egg: Eggs += amount; break;
                case ItemType.Milk: Milk += amount; break;
            }
        }

        private void TryEat()
        {
            if (HP >= maxHP)
            {
                if (HUDController.Instance != null) HUDController.Instance.ShowToast("You're already at full health!");
                return;
            }
            ItemType? food = null;
            if (Crops > 0) { Crops--; food = ItemType.Crop; }
            else if (Eggs > 0) { Eggs--; food = ItemType.Egg; }
            else if (Milk > 0) { Milk--; food = ItemType.Milk; }

            if (food == null)
            {
                if (HUDController.Instance != null) HUDController.Instance.ShowToast("Nothing to eat! Harvest, collect eggs or milk a cow.");
                return;
            }
            int heal = LevelManager.Instance != null ? LevelManager.Instance.HealAmount : 25;
            Heal(heal);
            if (HUDController.Instance != null) HUDController.Instance.ShowToast("Ate 1 " + food.Value + "  +" + heal + " HP");
        }

        public void Heal(int amount)
        {
            HP = Mathf.Min(maxHP, HP + amount);
            if (procAnim != null) { procAnim.Flash(new Color(0.2f, 1f, 0.3f), 0.6f); procAnim.Pulse(0.15f); }
            if (healParticles != null) healParticles.Play();
            if (HUDController.Instance != null) HUDController.Instance.FlashHeal();
            if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Heal);
        }

        public void RestoreFullHealth()
        {
            HP = maxHP;
            if (procAnim != null) procAnim.Flash(new Color(0.2f, 1f, 0.3f), 0.8f);
            if (healParticles != null) healParticles.Play();
        }

        public void TakeDamage(int amount, Vector3 from)
        {
            if (HP <= 0) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;
            HP = Mathf.Max(0, HP - amount);
            if (procAnim != null) procAnim.Flash(Color.red, 0.45f);
            if (HUDController.Instance != null) HUDController.Instance.FlashDamage();
            if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Hurt);
            // small knockback
            Vector3 push = transform.position - from; push.y = 0f;
            if (push.sqrMagnitude > 0.001f && cc.enabled) cc.Move(push.normalized * 0.6f);
            if (HP <= 0 && GameManager.Instance != null)
                GameManager.Instance.GameOver("You were defeated by the thief! (HP reached 0)");
        }
    }
}
