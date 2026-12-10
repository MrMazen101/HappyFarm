using UnityEngine;

namespace HappyFarm
{
    public enum ThiefState { Hidden, ApproachGate, BreakingGate, EnterFarm, SeekTarget, Stealing, FleeWithLoot, Fleeing }

    /// <summary>
    /// Night-time thief (the fox). Waypoint-based state machine (no NavMesh):
    /// ApproachGate -> (BreakingGate) -> EnterFarm -> SeekTarget -> Stealing -> FleeWithLoot.
    /// When the player shouts "سنكر لا تسرق!" (F) the fox enters a LOCKED Fleeing state that nothing can
    /// interrupt: it drops its loot, opens the gate if needed, runs out at 1.8x speed and despawns
    /// (with a 6 second safety timeout so it can never get stuck).
    /// </summary>
    public class ThiefAI : MonoBehaviour
    {
        public static ThiefAI Instance { get; private set; }

        [Header("References")]
        public GameObject visualRoot;
        public ProceduralAnimator procAnim;
        public Animator animator;
        public Transform progressBarRoot;
        public Transform progressBarFill;
        public GameObject lootVisual;
        public EggPickup droppedEggPrefab;
        public EggPickup droppedCropPrefab;

        [Header("Tuning")]
        public float baseSpeed = 3.0f;
        public float fleeWithLootSpeed = 3.6f;
        public float fleeSpeedMultiplier = 1.8f;
        public float fleeSafetyTimeout = 6f;
        public float gateBreakTime = 5f;
        public float stealTime = 3f;
        public float attackRange = 1.8f;
        public float attackCooldown = 1.6f;
        public int attackDamage = 15;
        public float respawnDelay = 8f;
        public float firstSpawnDelay = 2.5f;
        [Tooltip("Max horizontal distance from which the player's shout scares the fox.")]
        public float shoutRange = 12f;

        public ThiefState State { get; private set; } = ThiefState.Hidden;
        public bool IsActive => State != ThiefState.Hidden;
        /// <summary>True while a shout would still chase the fox away.</summary>
        public bool CanBeShouted => IsActive && State != ThiefState.Fleeing;
        public bool IsFleeing => State == ThiefState.Fleeing;
        public bool IsBreakingGate => State == ThiefState.BreakingGate;
        public float BreakProgress => Mathf.Clamp01(stateTimer / gateBreakTime);

        // kept for API compatibility (HUD / older code); the shout now replaces multi-hit combat
        public int HitsTaken { get; private set; }
        public int HitsToDefeat => 1;

        private float stateTimer;
        private float spawnTimer = -1f;
        private float attackTimer;
        private float seekTimer;
        private int exitStage;
        private bool carrying;
        private bool chasedThisRaid;
        private ItemType carriedType;
        private CropPlot targetCrop;
        private EggPickup targetEgg;
        private Vector3 wanderPoint;
        private bool moving;
        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
        private bool hasMovingParam;

        private FarmArea Area => FarmArea.Instance;
        private FarmGate Gate => FarmGate.Instance;

        void Awake()
        {
            Instance = this;
            SetVisible(false);
        }

        void Start()
        {
            if (DayNightCycle.Instance != null)
            {
                DayNightCycle.Instance.OnNightStarted += HandleNight;
                DayNightCycle.Instance.OnDayStarted += HandleDay;
            }
            if (animator != null && animator.runtimeAnimatorController != null)
                foreach (var p in animator.parameters) if (p.nameHash == IsMovingHash) hasMovingParam = true;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (DayNightCycle.Instance != null)
            {
                DayNightCycle.Instance.OnNightStarted -= HandleNight;
                DayNightCycle.Instance.OnDayStarted -= HandleDay;
            }
        }

        private void HandleNight() { if (State == ThiefState.Hidden) spawnTimer = firstSpawnDelay; }

        private void HandleDay()
        {
            spawnTimer = -1f;
            if (State == ThiefState.Hidden || State == ThiefState.Fleeing) return;
            if (State == ThiefState.FleeWithLoot) return; // let it finish escaping with what it grabbed
            BeginFlee(false);
            if (HUDController.Instance != null) HUDController.Instance.ShowAlert("Dawn! The fox is running away.", new Color(1f, 0.85f, 0.3f), 2.5f);
        }

        void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;
            float dt = Time.deltaTime;
            moving = false;

            if (State == ThiefState.Hidden)
            {
                if (spawnTimer > 0f)
                {
                    spawnTimer -= dt;
                    if (spawnTimer <= 0f) Spawn();
                }
                return;
            }

            attackTimer -= dt;
            float speed = baseSpeed * (LevelManager.Instance != null ? LevelManager.Instance.ThiefSpeedMultiplier : 1f);

            switch (State)
            {
                case ThiefState.ApproachGate: UpdateApproach(speed); break;
                case ThiefState.BreakingGate: UpdateBreaking(dt); break;
                case ThiefState.EnterFarm: UpdateEnter(speed); break;
                case ThiefState.SeekTarget: UpdateSeek(speed, dt); break;
                case ThiefState.Stealing: UpdateStealing(dt); break;
                case ThiefState.FleeWithLoot: UpdateExit(fleeWithLootSpeed * (speed / baseSpeed)); break;
                case ThiefState.Fleeing: UpdateFleeing(speed * fleeSpeedMultiplier, dt); break;
            }

            // The fox only attacks while raiding; never while forcing the gate (busy, gate in between) or fleeing.
            if (State != ThiefState.Fleeing && State != ThiefState.BreakingGate && State != ThiefState.Hidden) UpdateCombat();

            if (procAnim != null)
            {
                procAnim.SetMoveAmount(moving ? 1f : 0f);
                procAnim.SetCrouch(State == ThiefState.Stealing || State == ThiefState.BreakingGate);
            }
            if (hasMovingParam) animator.SetBool(IsMovingHash, moving);
            UpdateProgressBar();
        }

        // ---------------------------------------------------------------- spawning

        private void Spawn()
        {
            if (Area == null || Area.thiefSpawnPoint == null) return;
            transform.position = Area.thiefSpawnPoint.position;
            HitsTaken = 0;
            carrying = false;
            chasedThisRaid = false;
            if (lootVisual != null) lootVisual.SetActive(false);
            SetVisible(true);
            ChangeState(ThiefState.ApproachGate);
            if (HUDController.Instance != null) HUDController.Instance.ShowAlert("THE FOX IS COMING! Defend the farm!", new Color(1f, 0.3f, 0.25f), 3f);
            if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Alarm);
        }

        private void Despawn()
        {
            ReleaseTargets();
            if (Gate != null) Gate.BeingForced = false;
            SetVisible(false);
            ChangeState(ThiefState.Hidden);
            var dn = DayNightCycle.Instance;
            spawnTimer = (dn != null && dn.IsNight && dn.TimeRemaining > respawnDelay + 12f) ? respawnDelay : -1f;
        }

        private void SetVisible(bool v)
        {
            if (visualRoot != null) visualRoot.SetActive(v);
            if (progressBarRoot != null) progressBarRoot.gameObject.SetActive(false);
        }

        private void ChangeState(ThiefState s)
        {
            State = s;
            stateTimer = 0f;
            exitStage = 0;
        }

        // ---------------------------------------------------------------- shout -> locked flee

        /// <summary>
        /// Called when the player shouts within range. Returns true if the fox was scared off.
        /// </summary>
        public bool ShoutedAt(Vector3 fromPosition)
        {
            if (!CanBeShouted) return false;
            if (HorizontalDistance(fromPosition) > shoutRange) return false;
            // startled flinch + turn away from the player
            if (procAnim != null) { procAnim.Flash(new Color(1f, 0.9f, 0.3f), 0.5f); procAnim.Pulse(0.25f); }
            Vector3 away = transform.position - fromPosition; away.y = 0f;
            if (away.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(away.normalized);
            BeginFlee(true);
            return true;
        }

        public float HorizontalDistance(Vector3 p)
        {
            Vector3 d = transform.position - p; d.y = 0f;
            return d.magnitude;
        }

        private void BeginFlee(bool countsAsChase)
        {
            // cancel stealing / gate forcing cleanly
            ReleaseTargets();
            if (Gate != null) Gate.BeingForced = false;
            if (progressBarRoot != null) progressBarRoot.gameObject.SetActive(false);

            // drop whatever was stolen so the player can pick it up again
            if (carrying)
            {
                var prefab = carriedType == ItemType.Egg ? droppedEggPrefab : droppedCropPrefab;
                if (prefab != null)
                {
                    Vector3 p = transform.position; p.y = 0f;
                    if (Area != null && Area.IsInside(transform.position, -0.5f)) p = Area.ClampInside(p, 1f);
                    Instantiate(prefab, p, Quaternion.identity);
                }
                carrying = false;
                if (lootVisual != null) lootVisual.SetActive(false);
            }

            if (countsAsChase && !chasedThisRaid)
            {
                chasedThisRaid = true;
                if (LevelManager.Instance != null) LevelManager.Instance.RegisterChase();
                if (GameManager.Instance != null) GameManager.Instance.ThievesChased++;
                if (HUDController.Instance != null) HUDController.Instance.ShowAlert("The fox ran away!", new Color(0.4f, 1f, 0.4f), 2.5f);
            }
            ChangeState(ThiefState.Fleeing);
        }

        private void UpdateFleeing(float speed, float dt)
        {
            stateTimer += dt;
            if (stateTimer >= fleeSafetyTimeout) { Despawn(); return; } // can never get stuck

            if (exitStage == 0)
            {
                if (!Area.IsInside(transform.position, -0.5f)) exitStage = 2;
                else if (MoveTo(Area.gateInsidePoint.position, speed)) exitStage = 1;
                return;
            }
            if (exitStage == 1)
            {
                // open the gate instead of getting stuck on it
                if (Gate != null && !Gate.IsOpen) Gate.SetOpen(true);
                if (MoveTo(Area.gateOutsidePoint.position, speed)) exitStage = 2;
                return;
            }
            // a point a few metres past the gate, towards the escape point (well within the safety timeout)
            Vector3 outside = Area.gateOutsidePoint.position;
            Vector3 dir = Area.thiefEscapePoint.position - outside; dir.y = 0f;
            Vector3 fleeTarget = outside + (dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.back) * 9f;
            if (MoveTo(fleeTarget, speed)) Despawn();
        }

        // ---------------------------------------------------------------- raid states

        private void UpdateApproach(float speed)
        {
            if (MoveTo(Area.gateOutsidePoint.position, speed))
            {
                if (Gate != null && !Gate.IsOpen) StartBreaking();
                else ChangeState(ThiefState.EnterFarm);
            }
        }

        private void StartBreaking()
        {
            ChangeState(ThiefState.BreakingGate);
            if (Gate != null) Gate.BeingForced = true;
            if (HUDController.Instance != null) HUDController.Instance.ShowAlert("The fox is breaking the gate!", new Color(1f, 0.35f, 0.2f), gateBreakTime);
        }

        private void UpdateBreaking(float dt)
        {
            stateTimer += dt;
            if (Gate != null) FaceTowards(Gate.InteractTransform.position);
            if (procAnim != null && Mathf.Repeat(stateTimer, 0.6f) < dt) { procAnim.Lunge(); if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Bang); }
            if (stateTimer >= gateBreakTime)
            {
                if (Gate != null) { Gate.BeingForced = false; Gate.SetOpen(true); }
                if (HUDController.Instance != null) HUDController.Instance.ShowAlert("The gate was forced open!", new Color(1f, 0.35f, 0.2f), 2f);
                if (carrying) { ChangeState(ThiefState.FleeWithLoot); exitStage = 1; }
                else ChangeState(ThiefState.EnterFarm);
            }
        }

        private void UpdateEnter(float speed)
        {
            if (Gate != null && !Gate.IsOpen && !Area.IsInside(transform.position, 0.2f)) { StartBreaking(); return; }
            if (MoveTo(Area.gateInsidePoint.position, speed)) ChangeState(ThiefState.SeekTarget);
        }

        private void UpdateSeek(float speed, float dt)
        {
            if (targetCrop != null && targetCrop.State != CropState.ReadyToHarvest) { targetCrop.ReservedByThief = false; targetCrop = null; }

            seekTimer -= dt;
            if (targetCrop == null && targetEgg == null && seekTimer <= 0f)
            {
                seekTimer = 0.75f;
                FindTarget();
                if (targetCrop == null && targetEgg == null) wanderPoint = Area.RandomInteriorPoint(2f);
            }

            Vector3? dest = null;
            if (targetCrop != null) dest = targetCrop.transform.position;
            else if (targetEgg != null) dest = targetEgg.transform.position;

            if (dest.HasValue)
            {
                if (MoveTo(dest.Value, speed, 0.8f)) ChangeState(ThiefState.Stealing);
                return;
            }

            var player = PlayerController.Instance;
            if (player != null && Area.IsInside(player.transform.position))
                MoveTo(player.transform.position, speed, attackRange * 0.8f);
            else if (MoveTo(wanderPoint, speed * 0.7f))
                wanderPoint = Area.RandomInteriorPoint(2f);
        }

        private void FindTarget()
        {
            float best = float.MaxValue;
            CropPlot bestCrop = null; EggPickup bestEgg = null;
            foreach (var c in CropPlot.All)
            {
                if (c == null || c.State != CropState.ReadyToHarvest || c.ReservedByThief) continue;
                float d = (c.transform.position - transform.position).sqrMagnitude;
                if (d < best) { best = d; bestCrop = c; bestEgg = null; }
            }
            foreach (var e in EggPickup.All)
            {
                if (e == null || e.ReservedByThief || !Area.IsInside(e.transform.position)) continue;
                float d = (e.transform.position - transform.position).sqrMagnitude;
                if (d < best) { best = d; bestEgg = e; bestCrop = null; }
            }
            targetCrop = bestCrop; targetEgg = bestEgg;
            if (targetCrop != null) targetCrop.ReservedByThief = true;
            if (targetEgg != null) targetEgg.ReservedByThief = true;
        }

        private void ReleaseTargets()
        {
            if (targetCrop != null) targetCrop.ReservedByThief = false;
            if (targetEgg != null) targetEgg.ReservedByThief = false;
            targetCrop = null; targetEgg = null;
        }

        private void UpdateStealing(float dt)
        {
            bool valid = (targetCrop != null && targetCrop.State == CropState.ReadyToHarvest) || targetEgg != null;
            if (!valid) { ReleaseTargets(); ChangeState(ThiefState.SeekTarget); return; }

            FaceTowards(targetCrop != null ? targetCrop.transform.position : targetEgg.transform.position);
            stateTimer += dt;
            if (stateTimer < stealTime) return;

            if (targetCrop != null) { targetCrop.TakeCrop(); carriedType = ItemType.Crop; }
            else { carriedType = targetEgg.itemType; Destroy(targetEgg.gameObject); }
            targetCrop = null; targetEgg = null;
            carrying = true;
            if (lootVisual != null) lootVisual.SetActive(true);
            ChangeState(ThiefState.FleeWithLoot);
            if (HUDController.Instance != null) HUDController.Instance.ShowAlert("The fox stole a " + carriedType + "! Shout at it with [F]!", new Color(1f, 0.4f, 0.2f), 2.5f);
            if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Steal);
        }

        /// <summary>Normal escape with loot: gate inside -> (gate must be open, else break it) -> gate outside -> escape point.</summary>
        private void UpdateExit(float speed)
        {
            if (exitStage == 0)
            {
                if (!Area.IsInside(transform.position, -0.5f)) exitStage = 2;
                else if (MoveTo(Area.gateInsidePoint.position, speed)) exitStage = 1;
                return;
            }
            if (exitStage == 1)
            {
                if (Gate != null && !Gate.IsOpen) { StartBreaking(); return; }
                if (MoveTo(Area.gateOutsidePoint.position, speed)) exitStage = 2;
                return;
            }
            if (MoveTo(Area.thiefEscapePoint.position, speed))
            {
                if (carrying)
                {
                    carrying = false;
                    if (lootVisual != null) lootVisual.SetActive(false);
                    if (GameManager.Instance != null) GameManager.Instance.RegisterStolen(carriedType);
                }
                Despawn();
            }
        }

        // ---------------------------------------------------------------- combat

        private void UpdateCombat()
        {
            var player = PlayerController.Instance;
            if (player == null || attackTimer > 0f) return;
            if (HorizontalDistance(player.transform.position) > attackRange) return;
            attackTimer = attackCooldown;
            FaceTowards(player.transform.position);
            if (procAnim != null) procAnim.Lunge();
            if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Swing);
            player.TakeDamage(attackDamage, transform.position);
        }

        /// <summary>Legacy hit API: a hit now simply scares the fox the same way a shout does.</summary>
        public void TakeHit(Vector3 fromPosition)
        {
            if (!CanBeShouted) return;
            HitsTaken++;
            ShoutedAt(transform.position);
        }

        // ---------------------------------------------------------------- helpers

        private bool MoveTo(Vector3 dest, float speed, float stopDistance = 0.25f)
        {
            Vector3 to = dest - transform.position; to.y = 0f;
            if (to.magnitude <= stopDistance) return true;
            moving = true;
            FaceTowards(dest);
            transform.position += to.normalized * Mathf.Min(speed * Time.deltaTime, to.magnitude);
            return false;
        }

        private void FaceTowards(Vector3 p)
        {
            Vector3 d = p - transform.position; d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d.normalized), 720f * Time.deltaTime);
        }

        private void UpdateProgressBar()
        {
            if (progressBarRoot == null) return;
            bool show = State == ThiefState.Stealing || State == ThiefState.BreakingGate;
            progressBarRoot.gameObject.SetActive(show);
            if (!show) return;
            float p = State == ThiefState.Stealing ? Mathf.Clamp01(stateTimer / stealTime) : BreakProgress;
            if (progressBarFill != null)
            {
                progressBarFill.localScale = new Vector3(Mathf.Max(0.001f, p), 1f, 1f);
                progressBarFill.localPosition = new Vector3(-0.5f + p * 0.5f, 0f, -0.01f);
            }
            var cam = Camera.main;
            if (cam != null) progressBarRoot.rotation = cam.transform.rotation;
        }
    }
}
