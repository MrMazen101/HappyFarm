using UnityEngine;
using UnityEngine.SceneManagement;

namespace HappyFarm
{
    public enum GameState { Playing, Paused, Victory, GameOver }

    /// <summary>Owns game state, pause, win/lose, stolen counter and scene flow.</summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public string mainMenuScene = "MainMenu";
        public int maxStolen = 5;

        public GameState State { get; private set; } = GameState.Playing;
        public bool IsPlaying => State == GameState.Playing;
        public int StolenCount { get; private set; }
        public int ThievesChased { get; set; }
        public float PlayTime { get; private set; }

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            var dn = DayNightCycle.Instance;
            if (dn != null)
            {
                dn.OnNightStarted += () =>
                {
                    if (HUDController.Instance != null)
                        HUDController.Instance.ShowAlert("NIGHT HAS FALLEN!  Close the gate and guard your farm!", new Color(0.55f, 0.7f, 1f), 3.5f);
                };
                dn.OnDayStarted += () =>
                {
                    if (HUDController.Instance != null)
                        HUDController.Instance.ShowAlert("Good morning! Day " + dn.DayNumber, new Color(1f, 0.9f, 0.4f), 2.5f);
                };
            }
            if (HUDController.Instance != null)
                HUDController.Instance.ShowAlert("Welcome to Happy Farm! Complete your quests before nightfall.", new Color(1f, 0.95f, 0.6f), 4f);
        }

        void Update()
        {
            if (State == GameState.Playing) PlayTime += Time.deltaTime;

            if (GameInput.PauseDown())
            {
                if (State == GameState.Playing) Pause();
                else if (State == GameState.Paused) Resume();
            }

            if (State == GameState.Playing && GameInput.SkipTimeDown() && DayNightCycle.Instance != null)
            {
                DayNightCycle.Instance.SkipPhase();
                if (HUDController.Instance != null) HUDController.Instance.ShowToast("[N] Time skipped (debug)");
            }
        }

        public void RegisterStolen(ItemType type)
        {
            if (State != GameState.Playing) return;
            StolenCount++;
            if (HUDController.Instance != null)
                HUDController.Instance.ShowAlert("The fox escaped with a " + type + "!  Stolen: " + StolenCount + "/" + maxStolen, new Color(1f, 0.3f, 0.25f), 3f);
            if (StolenCount >= maxStolen)
                GameOver("The fox escaped with " + maxStolen + " stolen items! (Stolen: " + maxStolen + "/" + maxStolen + ")");
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            State = GameState.Paused;
            Time.timeScale = 0f;
            if (HUDController.Instance != null) HUDController.Instance.ShowPause(true);
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            State = GameState.Playing;
            Time.timeScale = 1f;
            if (HUDController.Instance != null) HUDController.Instance.ShowPause(false);
        }

        public void Victory()
        {
            if (State == GameState.Victory || State == GameState.GameOver) return;
            State = GameState.Victory;
            Time.timeScale = 0f;
            if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Victory);
            if (HUDController.Instance != null) HUDController.Instance.ShowVictory(BuildStats());
        }

        public void GameOver(string reason)
        {
            if (State == GameState.Victory || State == GameState.GameOver) return;
            State = GameState.GameOver;
            Time.timeScale = 0f;
            if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.Lose);
            if (HUDController.Instance != null) HUDController.Instance.ShowGameOver(reason, BuildStats());
        }

        public string BuildStats()
        {
            var p = PlayerController.Instance;
            var lm = LevelManager.Instance;
            int mins = Mathf.FloorToInt(PlayTime / 60f), secs = Mathf.FloorToInt(PlayTime % 60f);
            string s = "Level reached: " + (lm != null ? lm.LevelNumber + " - " + lm.Current.title : "-") + "\n";
            s += "Foxes chased away: " + ThievesChased + "\n";
            s += "Items stolen: " + StolenCount + "/" + maxStolen + "\n";
            if (p != null) s += "Inventory left: " + p.Crops + " crops, " + p.Eggs + " eggs, " + p.Milk + " milk\n";
            s += "Days survived: " + (DayNightCycle.Instance != null ? DayNightCycle.Instance.DayNumber : 1) + "\n";
            s += "Play time: " + mins.ToString("00") + ":" + secs.ToString("00");
            return s;
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void GoToMainMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(mainMenuScene);
        }
    }
}
