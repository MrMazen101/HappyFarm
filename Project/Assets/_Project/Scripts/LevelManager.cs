using System;
using UnityEngine;

namespace HappyFarm
{
    [Serializable]
    public class LevelGoal
    {
        public string title;
        public int crops, eggs, milk, chases;
        public LevelGoal(string title, int crops, int eggs, int milk, int chases)
        { this.title = title; this.crops = crops; this.eggs = eggs; this.milk = milk; this.chases = chases; }
    }

    /// <summary>Three progressive levels with a live quest checklist and level-up rewards.</summary>
    public class LevelManager : MonoBehaviour
    {
        public static LevelManager Instance { get; private set; }

        public LevelGoal[] levels =
        {
            new LevelGoal("Beginner Farmer", 3, 2, 1, 0),
            new LevelGoal("Farm Guardian", 5, 3, 2, 1),
            new LevelGoal("Master Farmer", 6, 4, 3, 2),
        };

        public int LevelIndex { get; private set; }
        public int LevelNumber => LevelIndex + 1;
        public LevelGoal Current => levels[Mathf.Clamp(LevelIndex, 0, levels.Length - 1)];

        public int Crops { get; private set; }
        public int Eggs { get; private set; }
        public int Milk { get; private set; }
        public int Chases { get; private set; }

        // Rewards
        public float GrowthMultiplier { get; private set; } = 1f;
        public int HealAmount { get; private set; } = 25;
        public float ThiefSpeedMultiplier { get; private set; } = 1f;

        public event Action<int> OnLevelUp;

        private bool finished;

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        public void RegisterHarvest() { Crops++; Check(); }
        public void RegisterEgg() { Eggs++; Check(); }
        public void RegisterMilk() { Milk++; Check(); }
        public void RegisterChase() { Chases++; Check(); }

        public bool CropsDone => Crops >= Current.crops;
        public bool EggsDone => Eggs >= Current.eggs;
        public bool MilkDone => Milk >= Current.milk;
        public bool ChasesDone => Chases >= Current.chases;

        private void Check()
        {
            if (finished) return;
            if (!(CropsDone && EggsDone && MilkDone && ChasesDone)) return;

            if (LevelIndex >= levels.Length - 1)
            {
                finished = true;
                if (GameManager.Instance != null) GameManager.Instance.Victory();
                return;
            }

            // Apply the reward for the level just completed.
            string reward;
            if (LevelIndex == 0)
            {
                GrowthMultiplier = 1.4f;
                if (PlayerController.Instance != null) PlayerController.Instance.RestoreFullHealth();
                reward = "Crops grow 40% faster  -  HP fully restored!";
            }
            else
            {
                HealAmount = 35;

                ThiefSpeedMultiplier = 1.25f;
                reward = "Eating heals +35 HP  -  but the fox is now faster!";
            }

            LevelIndex++;
            Crops = Eggs = Milk = Chases = 0;
            if (HUDController.Instance != null) HUDController.Instance.ShowBanner("LEVEL UP!", "Level " + LevelNumber + ": " + Current.title + "\n" + reward);
            if (AudioFX.Instance != null) AudioFX.Instance.Play(AudioFX.Sfx.LevelUp);
            OnLevelUp?.Invoke(LevelNumber);
        }

        public string BuildChecklist()
        {
            var g = Current;
            var sb = new System.Text.StringBuilder();
            Line(sb, "Harvest Crops", Crops, g.crops);
            Line(sb, "Collect Eggs", Eggs, g.eggs);
            Line(sb, "Milk Cows", Milk, g.milk);
            if (g.chases > 0) Line(sb, "Chase Thieves", Chases, g.chases);
            return sb.ToString().TrimEnd('\n');
        }

        private static void Line(System.Text.StringBuilder sb, string label, int have, int need)
        {
            bool done = have >= need;
            string col = done ? "#7CFF7C" : "#FFFFFF";
            sb.Append("<color=").Append(col).Append('>')
              .Append(done ? "[x] " : "[  ] ").Append(label).Append(": ")
              .Append(Mathf.Min(have, need)).Append('/').Append(need)
              .Append("</color>\n");
        }
    }
}
