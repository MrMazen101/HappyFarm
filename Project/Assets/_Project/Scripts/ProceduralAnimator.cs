using System.Collections.Generic;
using UnityEngine;

namespace HappyFarm
{
    /// <summary>
    /// Code-driven animation layer: walk bob and tilt, scale pulse, crouch, lunge and colour flashes.
    /// Put it on a "Visual" child so it never fights gameplay movement on the root.
    /// </summary>
    public class ProceduralAnimator : MonoBehaviour
    {
        [Header("Walk")]
        public float bobHeight = 0.08f;
        public float bobFrequency = 9f;
        public float tiltAngle = 6f;
        [Tooltip("Disable bob when a real Animator drives the walk cycle.")]
        public bool enableWalkBob = true;

        [Header("Idle")]
        public float idleBreath = 0.015f;

        private Vector3 basePos, baseScale;
        private Quaternion baseRot;
        private float moveAmount, moveAmountSmoothed, walkPhase;
        private float pulseT = 1f, pulseStrength = 0.15f;
        private float lungeT = 1f;
        private float crouch, crouchTarget;
        private float flashT = 1f, flashDuration = 0.35f;
        private Color flashColor = Color.red;

        private struct RendColor { public Renderer r; public int matIndex; public int prop; public Color baseColor; }
        private readonly List<RendColor> colorSlots = new List<RendColor>();
        private MaterialPropertyBlock mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int GltfColorId = Shader.PropertyToID("baseColorFactor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        void Awake()
        {
            basePos = transform.localPosition;
            baseScale = transform.localScale;
            baseRot = transform.localRotation;
            mpb = new MaterialPropertyBlock();
            CacheRenderers();
        }

        public void CacheRenderers()
        {
            colorSlots.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null) continue;
                    int prop = mat.HasProperty(BaseColorId) ? BaseColorId : mat.HasProperty(GltfColorId) ? GltfColorId : mat.HasProperty(ColorId) ? ColorId : 0;
                    if (prop == 0) continue;
                    colorSlots.Add(new RendColor { r = r, matIndex = m, prop = prop, baseColor = mat.GetColor(prop) });
                }
            }
        }

        public void SetMoveAmount(float amount01) { moveAmount = Mathf.Clamp01(amount01); }
        public void Pulse(float strength = 0.15f) { pulseStrength = strength; pulseT = 0f; }
        public void Lunge() { lungeT = 0f; }
        public void SetCrouch(bool on) { crouchTarget = on ? 1f : 0f; }

        public void Flash(Color c, float duration = 0.35f)
        {
            flashColor = c; flashDuration = Mathf.Max(0.05f, duration); flashT = 0f;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            moveAmountSmoothed = Mathf.MoveTowards(moveAmountSmoothed, moveAmount, dt * 6f);
            walkPhase += dt * bobFrequency * Mathf.Lerp(0.3f, 1f, moveAmountSmoothed);
            crouch = Mathf.MoveTowards(crouch, crouchTarget, dt * 4f);

            Vector3 pos = basePos;
            Quaternion rot = baseRot;
            Vector3 scale = baseScale;

            if (enableWalkBob)
            {
                pos.y += Mathf.Abs(Mathf.Sin(walkPhase)) * bobHeight * moveAmountSmoothed;
                rot = Quaternion.Euler(moveAmountSmoothed * tiltAngle * 0.5f, 0f, Mathf.Sin(walkPhase) * tiltAngle * moveAmountSmoothed) * rot;
            }
            // idle breathing
            float breath = 1f + Mathf.Sin(Time.time * 2.2f) * idleBreath * (1f - moveAmountSmoothed);
            scale = new Vector3(scale.x, scale.y * breath, scale.z);

            // crouch (steal): squash and lean forward
            if (crouch > 0f)
            {
                scale = new Vector3(scale.x * (1f + 0.12f * crouch), scale.y * (1f - 0.3f * crouch), scale.z * (1f + 0.12f * crouch));
                rot = Quaternion.Euler(25f * crouch, 0f, Mathf.Sin(Time.time * 14f) * 3f * crouch) * rot;
            }

            // pulse (milk / eat / interact)
            if (pulseT < 1f)
            {
                pulseT += dt / 0.35f;
                float p = Mathf.Sin(Mathf.Clamp01(pulseT) * Mathf.PI) * pulseStrength;
                scale *= 1f + p;
            }

            // lunge (attack)
            if (lungeT < 1f)
            {
                lungeT += dt / 0.4f;
                float l = Mathf.Sin(Mathf.Clamp01(lungeT) * Mathf.PI);
                pos += Vector3.forward * (0.6f * l);
                rot = Quaternion.Euler(20f * l, 0f, 0f) * rot;
            }

            transform.localPosition = pos;
            transform.localRotation = rot;
            transform.localScale = scale;

            UpdateFlash(dt);
        }

        private void UpdateFlash(float dt)
        {
            if (flashT >= 1f) return;
            flashT += dt / flashDuration;
            float k = 1f - Mathf.Clamp01(flashT);
            foreach (var s in colorSlots)
            {
                if (s.r == null) continue;
                s.r.GetPropertyBlock(mpb, s.matIndex);
                if (k <= 0f) mpb.Clear(); else mpb.SetColor(s.prop, Color.Lerp(s.baseColor, flashColor, k));
                s.r.SetPropertyBlock(mpb, s.matIndex);
            }
        }
    }
}
