using UnityEngine;

namespace HappyFarm
{
    /// <summary>Wandering chicken that lays eggs (capped globally).</summary>
    public class ChickenController : MonoBehaviour
    {
        public float walkSpeed = 1.6f;
        public Vector2 layIntervalRange = new Vector2(10f, 18f);
        public int maxActiveEggs = 6;
        public EggPickup eggPrefab;
        public ProceduralAnimator procAnim;

        private Vector3 target;
        private float idleTimer;
        private float layTimer;
        private float peckTimer;
        private bool moving;

        void Start()
        {
            target = transform.position;
            layTimer = Random.Range(4f, layIntervalRange.y);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var area = FarmArea.Instance;

            layTimer -= dt;
            if (layTimer <= 0f)
            {
                layTimer = Random.Range(layIntervalRange.x, layIntervalRange.y);
                TryLayEgg();
            }

            Vector3 to = target - transform.position; to.y = 0f;
            if (to.magnitude < 0.2f)
            {
                moving = false;
                idleTimer -= dt;
                peckTimer -= dt;
                if (peckTimer <= 0f && procAnim != null) { procAnim.Pulse(0.06f); peckTimer = Random.Range(0.5f, 1.5f); }
                if (idleTimer <= 0f)
                {
                    idleTimer = Random.Range(1f, 3.5f);
                    target = area != null ? FarmArea.RandomPointIn(area.chickenZone) : transform.position + new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f));
                    target.y = transform.position.y;
                }
            }
            else
            {
                moving = true;
                Quaternion look = Quaternion.LookRotation(to.normalized);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 360f * dt);
                Vector3 next = Vector3.MoveTowards(transform.position, target, walkSpeed * dt);
                if (area != null) next = area.ClampInside(next, 0.8f);
                transform.position = next;
            }
            if (procAnim != null) procAnim.SetMoveAmount(moving ? 1f : 0f);
        }

        private void TryLayEgg()
        {
            if (eggPrefab == null || EggPickup.ActiveCount >= maxActiveEggs) return;
            if (FarmArea.Instance != null && !FarmArea.Instance.IsInside(transform.position, 0.8f)) return;
            Vector3 pos = transform.position - transform.forward * 0.35f;
            pos.y = 0f;
            Instantiate(eggPrefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (procAnim != null) procAnim.Pulse(0.2f);
            if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Cluck);
        }
    }
}
