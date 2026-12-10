using UnityEngine;
using UnityEngine.SceneManagement;

namespace HappyFarm
{
    /// <summary>Main menu buttons: Play, How to Play, Quit.</summary>
    public class MainMenuUI : MonoBehaviour
    {
        public string gameSceneName = "GameScene";
        public GameObject howToPlayPanel;
        public RectTransform titleRoot;
        public RectTransform[] floatingDecor;

        private Vector2 titleBase;
        private Vector2[] decorBase;

        void Start()
        {
            Time.timeScale = 1f;
            if (howToPlayPanel != null) howToPlayPanel.SetActive(false);
            if (titleRoot != null) titleBase = titleRoot.anchoredPosition;
            if (floatingDecor != null)
            {
                decorBase = new Vector2[floatingDecor.Length];
                for (int i = 0; i < floatingDecor.Length; i++) if (floatingDecor[i] != null) decorBase[i] = floatingDecor[i].anchoredPosition;
            }
        }

        void Update()
        {
            float t = Time.unscaledTime;
            if (titleRoot != null)
            {
                titleRoot.anchoredPosition = titleBase + new Vector2(0f, Mathf.Sin(t * 1.5f) * 8f);
                titleRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.9f) * 1.5f);
            }
            if (floatingDecor != null && decorBase != null)
                for (int i = 0; i < floatingDecor.Length; i++)
                    if (floatingDecor[i] != null)
                        floatingDecor[i].anchoredPosition = decorBase[i] + new Vector2(Mathf.Sin(t * 0.6f + i) * 12f, Mathf.Cos(t * 0.8f + i * 1.7f) * 10f);

            if (howToPlayPanel != null && howToPlayPanel.activeSelf && GameInput.PauseDown()) howToPlayPanel.SetActive(false);
        }

        public void Play()
        {
            SceneManager.LoadScene(gameSceneName);
        }

        public void ToggleHowToPlay()
        {
            if (howToPlayPanel != null) howToPlayPanel.SetActive(!howToPlayPanel.activeSelf);
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
