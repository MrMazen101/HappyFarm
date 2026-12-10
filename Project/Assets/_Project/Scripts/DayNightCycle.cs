using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace HappyFarm
{
    /// <summary>Day / night timer with smooth lighting transitions.</summary>
    public class DayNightCycle : MonoBehaviour
    {
        public static DayNightCycle Instance { get; private set; }

        public Light sun;
        [Tooltip("Optional moon/fill light that only shines at night.")]
        public Light moon;
        public float dayDuration = 120f;
        public float nightDuration = 70f;
        public float transitionSeconds = 3f;

        [Header("Day look")]
        public Color dayLightColor = new Color(1f, 0.95f, 0.84f);
        public float dayIntensity = 1.25f;
        public Color dayAmbient = new Color(0.62f, 0.68f, 0.75f);
        public Vector3 daySunEuler = new Vector3(50f, -35f, 0f);

        [Header("Night look")]
        public Color nightLightColor = new Color(0.45f, 0.55f, 1f);
        public float nightIntensity = 0.25f;
        public Color nightAmbient = new Color(0.12f, 0.14f, 0.26f);
        public Vector3 nightSunEuler = new Vector3(25f, 140f, 0f);

        public bool IsNight { get; private set; }
        public float TimeRemaining => Mathf.Max(0f, (IsNight ? nightDuration : dayDuration) - phaseTimer);
        public int DayNumber { get; private set; } = 1;

        public event Action OnNightStarted;
        public event Action OnDayStarted;

        private float phaseTimer;
        private float blend; // 0 = day, 1 = night
        private Material skyInstance;
        private float skyBaseExposure = 1.3f;
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");

        void Awake()
        {
            Instance = this;
            RenderSettings.ambientMode = AmbientMode.Flat;
            if (RenderSettings.skybox != null)
            {
                skyInstance = new Material(RenderSettings.skybox);
                if (skyInstance.HasProperty(ExposureId)) skyBaseExposure = skyInstance.GetFloat(ExposureId);
                RenderSettings.skybox = skyInstance;
            }
            Apply(0f);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (skyInstance != null) Destroy(skyInstance);
        }

        void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;
            phaseTimer += Time.deltaTime;
            if (phaseTimer >= (IsNight ? nightDuration : dayDuration)) SkipPhase();

            float target = IsNight ? 1f : 0f;
            blend = Mathf.MoveTowards(blend, target, Time.deltaTime / Mathf.Max(0.01f, transitionSeconds));
            Apply(blend);
        }

        /// <summary>Jump straight to the next phase (also used by the N debug key).</summary>
        public void SkipPhase()
        {
            phaseTimer = 0f;
            IsNight = !IsNight;
            if (IsNight) OnNightStarted?.Invoke();
            else { DayNumber++; OnDayStarted?.Invoke(); }
        }

        private void Apply(float t)
        {
            float s = Mathf.SmoothStep(0f, 1f, t);
            if (sun != null)
            {
                sun.color = Color.Lerp(dayLightColor, nightLightColor, s);
                sun.intensity = Mathf.Lerp(dayIntensity, nightIntensity, s);
                sun.transform.rotation = Quaternion.Slerp(Quaternion.Euler(daySunEuler), Quaternion.Euler(nightSunEuler), s);
            }
            if (moon != null)
            {
                moon.intensity = Mathf.Lerp(0f, 0.35f, s);
                moon.enabled = s > 0.01f;
            }
            RenderSettings.ambientLight = Color.Lerp(dayAmbient, nightAmbient, s);
            if (skyInstance != null && skyInstance.HasProperty(ExposureId))
                skyInstance.SetFloat(ExposureId, Mathf.Lerp(skyBaseExposure, 0.12f, s));
        }
    }
}
