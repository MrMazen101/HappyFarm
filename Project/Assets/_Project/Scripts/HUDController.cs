using UnityEngine;
using UnityEngine.UI;

namespace HappyFarm
{
    /// <summary>In-game HUD plus Pause / Victory / Game Over screens. All references are wired by the project builder.</summary>
    public class HUDController : MonoBehaviour
    {
        public static HUDController Instance { get; private set; }

        [Header("Status")]
        public RectTransform hpFill;
        public Image hpFillImage;
        public Text hpText;
        public Text levelText;
        public Text questText;
        public Text inventoryText;
        public Text stolenText;
        public Text dayText;
        public Image dayIcon;

        [Header("Prompt / messages")]
        public GameObject promptPanel;
        public Text promptText;
        public Text alertText;
        public Text toastText;
        public GameObject bannerRoot;
        public Text bannerTitle;
        public Text bannerSubtitle;

        [Header("Thief / gate")]
        public GameObject gateBarRoot;
        public RectTransform gateBarFill;
        public Text thiefText;

        [Header("Shout / tools")]
        public GameObject shoutPromptPanel;
        public Text shoutPromptText;
        public GameObject shoutBannerRoot;
        public Text shoutBannerText;
        public Text shoutBannerSubText;
        public Text toolText;

        [Header("Overlays")]
        public Image damageOverlay;
        public Image healOverlay;
        public Image nightOverlay;

        [Header("Screens")]
        public GameObject pausePanel;
        public GameObject victoryPanel;
        public Text victoryStats;
        public GameObject gameOverPanel;
        public Text gameOverReason;
        public Text gameOverStats;

        private float alertTimer;
        private Color alertColor = Color.white;
        private float toastTimer;
        private float bannerTimer;
        private float shoutTimer;
        private string shoutPromptCache;
        private float damageAlpha, healAlpha;

        void Awake()
        {
            Instance = this;
            if (pausePanel != null) pausePanel.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (bannerRoot != null) bannerRoot.SetActive(false);
            if (gateBarRoot != null) gateBarRoot.SetActive(false);
            if (shoutBannerRoot != null) shoutBannerRoot.SetActive(false);
            if (shoutPromptPanel != null) shoutPromptPanel.SetActive(false);
            shoutPromptCache = ArabicText.Fix("Press [F] to shout \"سنكر لا تسرق!\"");
            if (alertText != null) alertText.text = "";
            if (toastText != null) toastText.text = "";
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            var p = PlayerController.Instance;
            var lm = LevelManager.Instance;
            var gm = GameManager.Instance;
            var dn = DayNightCycle.Instance;
            var thief = ThiefAI.Instance;

            if (p != null)
            {
                float pct = Mathf.Clamp01(p.HP / (float)p.maxHP);
                if (hpFill != null) hpFill.anchorMax = new Vector2(Mathf.Lerp(hpFill.anchorMax.x, pct, 1f - Mathf.Exp(-12f * dt)), 1f);
                if (hpFillImage != null) hpFillImage.color = Color.Lerp(new Color(0.9f, 0.2f, 0.2f), new Color(0.3f, 0.85f, 0.35f), pct);
                if (hpText != null) hpText.text = "HP  " + p.HP + " / " + p.maxHP;
                if (inventoryText != null) inventoryText.text = "Crops: " + p.Crops + "     Eggs: " + p.Eggs + "     Milk: " + p.Milk;
            }
            if (lm != null)
            {
                if (levelText != null) levelText.text = "LEVEL " + lm.LevelNumber + " - " + lm.Current.title.ToUpper();
                if (questText != null) questText.text = lm.BuildChecklist();
            }
            if (gm != null && stolenText != null)
            {
                stolenText.text = "Stolen: " + gm.StolenCount + "/" + gm.maxStolen;
                stolenText.color = gm.StolenCount >= gm.maxStolen - 1 ? new Color(1f, 0.35f, 0.3f) : Color.white;
            }
            if (dn != null)
            {
                int t = Mathf.CeilToInt(dn.TimeRemaining);
                if (dayText != null) dayText.text = (dn.IsNight ? "NIGHT " : "DAY ") + dn.DayNumber + "   " + (t / 60) + ":" + (t % 60).ToString("00") + (dn.IsNight ? "  until dawn" : "  until night");
                if (dayIcon != null) dayIcon.color = Color.Lerp(dayIcon.color, dn.IsNight ? new Color(0.6f, 0.7f, 1f) : new Color(1f, 0.85f, 0.25f), 1f - Mathf.Exp(-4f * dt));
                if (nightOverlay != null)
                {
                    Color c = nightOverlay.color;
                    c.a = Mathf.MoveTowards(c.a, dn.IsNight ? 0.18f : 0f, dt * 0.2f);
                    nightOverlay.color = c;
                }
            }

            // prompt
            bool showPrompt = p != null && p.CurrentInteractable != null && (gm == null || gm.IsPlaying);
            string prompt = showPrompt ? p.CurrentInteractable.GetPrompt(p) : null;
            if (promptPanel != null) promptPanel.SetActive(!string.IsNullOrEmpty(prompt));
            if (promptText != null && !string.IsNullOrEmpty(prompt)) promptText.text = prompt;

            // thief status
            if (thief != null)
            {
                bool breaking = thief.IsBreakingGate;
                if (gateBarRoot != null) gateBarRoot.SetActive(breaking);
                if (breaking && gateBarFill != null) gateBarFill.anchorMax = new Vector2(thief.BreakProgress, 1f);
                if (thiefText != null)
                    thiefText.text = thief.IsActive ? "FOX: " + StateLabel(thief.State) : "";
            }

            // shout prompt when the fox is within 12 m (XZ)
            bool canShout = p != null && (gm == null || gm.IsPlaying) && p.CanShoutAtFox;
            if (shoutPromptPanel != null) shoutPromptPanel.SetActive(canShout);
            if (canShout && shoutPromptText != null) shoutPromptText.text = shoutPromptCache;

            // equipped tool
            if (toolText != null && p != null)
                toolText.text = p.CurrentTool == ToolType.None
                    ? "Tool: none  (take one from the Tool Rack)"
                    : "Tool: " + FarmTool.DisplayName(p.CurrentTool) + "   [G] return";

            UpdateMessages(dt);
            UpdateOverlays(dt);
        }

        private static string StateLabel(ThiefState s)
        {
            switch (s)
            {
                case ThiefState.ApproachGate: return "approaching the gate";
                case ThiefState.BreakingGate: return "breaking the gate!";
                case ThiefState.EnterFarm: return "entering the farm";
                case ThiefState.SeekTarget: return "looking for loot";
                case ThiefState.Stealing: return "STEALING!";
                case ThiefState.FleeWithLoot: return "escaping with loot!  Shout [F]!";
                case ThiefState.Fleeing: return "running away!";
                default: return "";
            }
        }

        private void UpdateMessages(float dt)
        {
            if (alertText != null)
            {
                if (alertTimer > 0f)
                {
                    alertTimer -= dt;
                    float blink = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f));
                    float fade = Mathf.Clamp01(alertTimer / 0.4f);
                    alertText.color = new Color(alertColor.r, alertColor.g, alertColor.b, blink * fade);
                }
                else alertText.text = "";
            }
            if (toastText != null)
            {
                if (toastTimer > 0f)
                {
                    toastTimer -= dt;
                    toastText.color = new Color(1f, 1f, 1f, Mathf.Clamp01(toastTimer / 0.4f));
                }
                else toastText.text = "";
            }
            if (bannerRoot != null && bannerRoot.activeSelf)
            {
                bannerTimer -= dt;
                float t = 3.5f - bannerTimer;
                float s = t < 0.3f ? Mathf.Lerp(0.4f, 1.1f, t / 0.3f) : Mathf.Lerp(1.1f, 1f, Mathf.Clamp01((t - 0.3f) / 0.2f));
                bannerRoot.transform.localScale = Vector3.one * s;
                if (bannerTimer <= 0f) bannerRoot.SetActive(false);
            }
            if (shoutBannerRoot != null && shoutBannerRoot.activeSelf)
            {
                shoutTimer -= dt;
                float t = 3f - shoutTimer;
                float s = t < 0.2f ? Mathf.Lerp(0.5f, 1.15f, t / 0.2f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((t - 0.2f) / 0.2f));
                shoutBannerRoot.transform.localScale = Vector3.one * s;
                shoutBannerRoot.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 30f) * 3f * Mathf.Clamp01(1f - t));
                if (shoutTimer <= 0f) shoutBannerRoot.SetActive(false);
            }
        }

        private void UpdateOverlays(float dt)
        {
            damageAlpha = Mathf.MoveTowards(damageAlpha, 0f, dt * 1.5f);
            healAlpha = Mathf.MoveTowards(healAlpha, 0f, dt * 1.2f);
            if (damageOverlay != null) damageOverlay.color = new Color(1f, 0f, 0f, damageAlpha);
            if (healOverlay != null) healOverlay.color = new Color(0.2f, 1f, 0.3f, healAlpha);
        }

        public void ShowAlert(string msg, Color color, float duration)
        {
            if (alertText == null) return;
            alertText.text = msg;
            alertColor = color;
            alertTimer = Mathf.Max(0.5f, duration);
        }

        public void ShowToast(string msg)
        {
            if (toastText == null) return;
            toastText.text = msg;
            toastTimer = 2f;
        }

        public void ShowBanner(string title, string subtitle)
        {
            if (bannerRoot == null) return;
            bannerRoot.SetActive(true);
            if (bannerTitle != null) bannerTitle.text = title;
            if (bannerSubtitle != null) bannerSubtitle.text = subtitle;
            bannerTimer = 3.5f;
        }

        /// <summary>Big shout banner shown for 3 seconds. Arabic text is shaped for legacy UI Text.</summary>
        public void ShowShout(string arabic, string english)
        {
            if (shoutBannerRoot == null) return;
            shoutBannerRoot.SetActive(true);
            if (shoutBannerText != null) shoutBannerText.text = ArabicText.Fix(arabic);
            if (shoutBannerSubText != null) shoutBannerSubText.text = english;
            shoutTimer = 3f;
        }

        public void FlashDamage() { damageAlpha = 0.35f; }
        public void FlashHeal() { healAlpha = 0.25f; }

        public void ShowPause(bool show) { if (pausePanel != null) pausePanel.SetActive(show); }

        public void ShowVictory(string stats)
        {
            if (victoryPanel != null) victoryPanel.SetActive(true);
            if (victoryStats != null) victoryStats.text = stats;
        }

        public void ShowGameOver(string reason, string stats)
        {
            if (gameOverPanel != null) gameOverPanel.SetActive(true);
            if (gameOverReason != null) gameOverReason.text = reason;
            if (gameOverStats != null) gameOverStats.text = stats;
        }

        // Button hooks (wired by the builder)
        public void OnResumeButton() { if (GameManager.Instance != null) GameManager.Instance.Resume(); }
        public void OnRestartButton() { if (GameManager.Instance != null) GameManager.Instance.Restart(); }
        public void OnMainMenuButton() { if (GameManager.Instance != null) GameManager.Instance.GoToMainMenu(); }
    }
}
