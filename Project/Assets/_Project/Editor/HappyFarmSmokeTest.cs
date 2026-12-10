using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HappyFarm.EditorTools
{
    /// <summary>
    /// Automated play-mode smoke test that drives every core mechanic of GameScene.
    /// Menu: Tools > Happy Farm > Run Play-Mode Smoke Test
    /// CLI:  Unity -batchmode -projectPath . -executeMethod HappyFarm.EditorTools.HappyFarmSmokeTest.RunFromCommandLine
    /// </summary>
    [InitializeOnLoad]
    public static class HappyFarmSmokeTest
    {
        const string Flag = "HappyFarm_SmokeTest_Running";
        const string ExitFlag = "HappyFarm_SmokeTest_Exit";
        const string BatchFlag = "HappyFarm_SmokeTest_Batch";
        const string ResultKey = "HappyFarm_SmokeTest_Failures";

        static readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
        static readonly List<string> log = new List<string>();
        static int failures, errorsLogged;

        static HappyFarmSmokeTest()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            if (SessionState.GetBool(Flag, false) && EditorApplication.isPlaying) Begin();
        }

        [MenuItem("Tools/Happy Farm/Run Play-Mode Smoke Test", priority = 21)]
        public static void RunFromMenu() { Launch(false); }

        public static void RunFromCommandLine() { Launch(true); }

        static void Launch(bool batch)
        {
            SessionState.SetBool(Flag, true);
            SessionState.SetBool(BatchFlag, batch);
            SessionState.SetBool(ExitFlag, false);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/GameScene.unity", OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayModeChanged(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag, false)) Begin();
            if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitFlag, false))
            {
                SessionState.SetBool(ExitFlag, false);
                int f = SessionState.GetInt(ResultKey, 1);
                if (SessionState.GetBool(BatchFlag, false)) EditorApplication.Exit(f == 0 ? 0 : 1);
            }
        }

        static void Begin()
        {
            stack.Clear(); log.Clear(); failures = 0; errorsLogged = 0;
            Application.logMessageReceived += OnLog;
            stack.Push(Run());
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && !msg.StartsWith("[SmokeTest]") && !msg.Contains("Licensing"))
            {
                errorsLogged++;
                log.Add("  !! runtime " + type + ": " + msg.Split('\n')[0]);
            }
        }

        static void Tick()
        {
            if (stack.Count == 0) return;
            try
            {
                var top = stack.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator nested) stack.Push(nested); }
                else stack.Pop();
            }
            catch (Exception e)
            {
                failures++;
                log.Add("FAIL  exception in test: " + e);
                stack.Clear();
            }
            if (stack.Count == 0) Finish();
        }

        static void Finish()
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            if (errorsLogged > 0) { failures++; log.Add("FAIL  " + errorsLogged + " error(s) were logged during play"); }
            string summary = "[SmokeTest] " + (failures == 0 ? "ALL CHECKS PASSED" : failures + " FAILURE(S)") + "\n" + string.Join("\n", log);
            Debug.Log(summary);
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Logs", "SmokeTest.txt"), summary); } catch { }
            SessionState.SetInt(ResultKey, failures);
            SessionState.SetBool(Flag, false);
            SessionState.SetBool(ExitFlag, true);
            Time.timeScale = 1f;
            EditorApplication.ExitPlaymode();
        }

        static void Check(bool ok, string what)
        {
            if (!ok) failures++;
            log.Add((ok ? "PASS  " : "FAIL  ") + what);
        }

        static IEnumerator WaitFor(Func<bool> cond, float realSeconds)
        {
            double end = EditorApplication.timeSinceStartup + realSeconds;
            while (!cond() && EditorApplication.timeSinceStartup < end) yield return null;
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        static void Invoke(object target, string method)
        {
            var mi = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            mi.Invoke(target, null);
        }

        // ------------------------------------------------------------------ the actual test

        static IEnumerator Run()
        {
            yield return Frames(10);
            var gm = GameManager.Instance; var lm = LevelManager.Instance; var p = PlayerController.Instance;
            var hud = HUDController.Instance; var dn = DayNightCycle.Instance; var gate = FarmGate.Instance;
            var thief = ThiefAI.Instance; var area = FarmArea.Instance;
            Check(gm && lm && p && hud && dn && gate && thief && area, "All singletons present (GameManager, LevelManager, Player, HUD, DayNight, Gate, Thief, FarmArea)");
            if (!(gm && lm && p && hud && dn && gate && thief && area)) yield break;
            Check(p.HP == 100, "Player starts at 100/100 HP");
            Check(CropPlot.All.Count >= 6 && CropPlot.All.Count <= 8, "6-8 crop plots in scene (" + CropPlot.All.Count + ")");
            Check(InteractableRegistry.All.Count > 10, "Interactables registered (" + InteractableRegistry.All.Count + ")");
            Check(!dn.IsNight && gate.IsOpen, "Game starts in daytime with the gate open");
            Check(Camera.main != null && Camera.main.GetComponent<CameraFollow>() != null, "Follow camera present");

            Time.timeScale = 4f;

            // movement: push the player with the CharacterController
            Vector3 start = p.transform.position;
            var cc = p.GetComponent<CharacterController>();
            for (int i = 0; i < 20; i++) { cc.Move(Vector3.forward * 0.1f); yield return null; }
            Check((p.transform.position - start).magnitude > 1f, "Player CharacterController moves");

            // ---- tool rack
            var tools = new Dictionary<ToolType, FarmTool>();
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<FarmTool>()) tools[t.toolType] = t;
            Check(tools.ContainsKey(ToolType.Hoe) && tools.ContainsKey(ToolType.WateringBucket) && tools.ContainsKey(ToolType.Sickle), "Tool Rack has Hoe, Watering Bucket and Sickle");
            Check(p.toolHoldPoint != null && p.CurrentTool == ToolType.None, "Player has a ToolHoldPoint and starts empty-handed");
            Check(hud.toolText != null && hud.toolText.text.Contains("none"), "HUD shows equipped tool (none)");

            // ---- crops (need the right tool)
            var plot = CropPlot.All[0];
            p.transform.position = plot.transform.position + Vector3.back * 1.2f; Physics.SyncTransforms();
            yield return Frames(3);
            Check(p.CurrentInteractable == (IInteractable)plot, "Nearest interactable is the crop plot");
            Check(plot.GetPrompt(p) == "Need Hoe from Tool Rack!" && !plot.CanInteract(p), "Without a Hoe: 'Need Hoe from Tool Rack!'");
            tools[ToolType.Hoe].Interact(p);
            Check(p.CurrentTool == ToolType.Hoe && tools[ToolType.Hoe].visual.parent == p.toolHoldPoint, "E on the rack equips the Hoe to the ToolHoldPoint");
            yield return Frames(2);
            Check(hud.toolText.text.Contains("Hoe"), "HUD shows 'Tool: Hoe'");
            Check(plot.GetPrompt(p) == "Press [E] to Dig & Plant", "Hoe prompt: 'Press [E] to Dig & Plant'");
            plot.Interact(p);
            Check(plot.State == CropState.Growing, "Dig & Plant -> Growing");
            Check(plot.GetPrompt(p).StartsWith("Growing"), "Growing prompt without bucket");

            tools[ToolType.WateringBucket].Interact(p);
            Check(p.CurrentTool == ToolType.WateringBucket && tools[ToolType.Hoe].visual.parent == tools[ToolType.Hoe].slot && !tools[ToolType.Hoe].IsHeld,
                  "Equipping the bucket returns the Hoe to its exact rack slot");
            Check(plot.GetPrompt(p) == "Press [E] to Water Crop (2x Speed)", "Bucket prompt: 'Press [E] to Water Crop (2x Speed)'");
            float before = plot.Progress;
            yield return Frames(30);
            float dryRate = plot.Progress - before;
            plot.Interact(p);
            Check(plot.Watered && plot.soilRenderer.sharedMaterial == plot.soilWetMaterial, "Watering darkens the soil");
            before = plot.Progress;
            yield return Frames(30);
            float wetRate = plot.Progress - before;
            Check(wetRate > dryRate * 1.5f, "Watered crop grows ~2x faster (" + dryRate.ToString("0.0000") + " -> " + wetRate.ToString("0.0000") + ")");
            plot.baseGrowTime = 1f;
            yield return WaitFor(() => plot.State == CropState.ReadyToHarvest, 5f);
            Check(plot.State == CropState.ReadyToHarvest && plot.readyMarker.activeSelf, "Growing -> ReadyToHarvest (glow marker shown)");
            Check(plot.GetPrompt(p) == "Need Sickle from Tool Rack!" && !plot.CanInteract(p), "Ready crop without sickle: 'Need Sickle from Tool Rack!'");
            tools[ToolType.Sickle].Interact(p);
            Check(plot.GetPrompt(p) == "Press [E] to Harvest", "Sickle prompt: 'Press [E] to Harvest'");
            plot.Interact(p);
            Check(p.Crops == 1 && lm.Crops == 1 && plot.State == CropState.Empty, "Harvest with sickle gives +1 crop and counts for quest");
            p.ReturnTool(false);
            Check(p.CurrentTool == ToolType.None && tools[ToolType.Sickle].visual.parent == tools[ToolType.Sickle].slot, "G returns the held tool to the rack");
            tools[ToolType.Hoe].Interact(p); // keep holding a tool: other interactions must still work

            // ---- cows
            var cows = new List<CowController>();
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) cows.AddRange(root.GetComponentsInChildren<CowController>());
            Check(cows.Count >= 2 && cows.Count <= 3, "2-3 cows (" + cows.Count + ")");
            var cow = cows[0];
            yield return WaitFor(() => cow.MilkReady, 5f);
            Check(cow.MilkReady && cow.milkReadyIndicator.activeSelf, "Cow milk-ready indicator visible");
            cow.Interact(p);
            yield return Frames(2);
            Check(p.Milk == 1 && lm.Milk == 1 && !cow.MilkReady && !cow.milkReadyIndicator.activeSelf, "Milking gives +1 milk and starts cooldown");
            bool inside = true;
            foreach (var c in cows) inside &= area.IsInside(c.transform.position);
            Check(inside, "Cows stay inside the farm");

            // ---- chickens & eggs
            yield return WaitFor(() => EggPickup.All.Count > 0, 15f);
            Check(EggPickup.All.Count > 0, "Chickens lay eggs");
            var egg = EggPickup.All[0];
            Check(egg.GetPrompt(p) == "Press [E] to Collect Egg", "Egg prompt");
            egg.Interact(p);
            yield return null;
            Check(p.Eggs == 1 && lm.Eggs == 1, "Collecting egg gives +1 egg");

            // ---- eating
            p.TakeDamage(30, p.transform.position + Vector3.forward);
            Check(p.HP == 70, "Damage reduces HP (70)");
            Invoke(p, "TryEat");
            Check(p.HP == 95 && p.Crops == 0, "Q eats a crop first and heals +25");

            // ---- gate
            p.transform.position = gate.InteractTransform.position + Vector3.forward * 1.2f; Physics.SyncTransforms();
            yield return Frames(3);
            Check(p.CurrentInteractable == (IInteractable)gate && gate.GetPrompt(p) == "Press [E] to Close Gate", "Gate prompt near gate");
            gate.Interact(p);
            yield return WaitFor(() => Quaternion.Angle(gate.hinge.localRotation, Quaternion.identity) < 1f, 5f);
            Check(!gate.IsOpen && Quaternion.Angle(gate.hinge.localRotation, Quaternion.identity) < 1f, "Gate swings closed");
            p.transform.position = new Vector3(-6f, 0f, -2f); Physics.SyncTransforms();

            // ripe crop for the thief (stop egg laying so the crop is the only target)
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var ch in root.GetComponentsInChildren<ChickenController>()) ch.enabled = false;
            foreach (var e in EggPickup.All.ToArray()) if (e != null) UnityEngine.Object.Destroy(e.gameObject);
            var bait = CropPlot.All[1];
            bait.Plant(); bait.baseGrowTime = 0.5f;
            yield return WaitFor(() => bait.State == CropState.ReadyToHarvest, 5f);

            // ---- night + thief: break gate, steal, get beaten
            Time.timeScale = 6f;
            dn.nightDuration = 400f; // keep the night long enough for two full raids
            dn.SkipPhase();
            Check(dn.IsNight, "N / SkipPhase switches to night");
            yield return WaitFor(() => thief.IsActive, 10f);
            Check(thief.IsActive && !area.IsInside(thief.transform.position), "Thief spawns outside the fence at night");
            yield return WaitFor(() => thief.State == ThiefState.BreakingGate, 20f);
            Check(thief.State == ThiefState.BreakingGate && gate.BeingForced, "Closed gate -> thief breaks it");
            Check(hud.gateBarRoot.activeSelf, "HUD gate-break progress bar shown");
            yield return WaitFor(() => gate.IsOpen, 10f);
            Check(gate.IsOpen, "Thief forces the gate open after 5s");
            yield return WaitFor(() => thief.State == ThiefState.Stealing, 20f);
            Check(thief.State == ThiefState.Stealing && thief.progressBarRoot.gameObject.activeSelf, "Fox reaches ripe crop and starts stealing (progress bar)");

            // the fox fights back
            p.transform.position = thief.transform.position + Vector3.forward * 1.2f; Physics.SyncTransforms();
            int hpBefore = p.HP;
            yield return WaitFor(() => p.HP < hpBefore, 8f);
            Check(p.HP == hpBefore - 15, "Fox attacks the player for 15 HP");

            // shout from too far away -> only a hint
            Time.timeScale = 0.2f; // slow the world down so the fox stays put while we position the player
            gate.SetOpen(false);   // trap it: the flee must still get out through a closed gate
            p.transform.position = thief.transform.position + new Vector3(16f, 0f, 0f); Physics.SyncTransforms();
            yield return Frames(3);
            Check(!p.CanShoutAtFox && !hud.shoutPromptPanel.activeSelf, "Fox 16 m away: no shout prompt");
            Invoke(p, "TryShout");
            Check(thief.State == ThiefState.Stealing && hud.toastText.text.Contains("Get closer"), "Shout out of range -> 'Get closer to the Fox and press [F]!'");
            yield return WaitFor(() => false, 0.8f); // shout cooldown

            // shout within 12 m (XZ only - a height difference must not matter)
            p.transform.position = thief.transform.position + new Vector3(8f, 0f, 0f); Physics.SyncTransforms();
            yield return Frames(3);
            Check(p.CanShoutAtFox && hud.shoutPromptPanel.activeSelf && hud.shoutPromptText.text.Contains("[F]"), "Fox within 12 m: HUD shout prompt shown");
            int chasesBefore = lm.Chases;
            Invoke(p, "TryShout");
            Check(thief.State == ThiefState.Fleeing, "One shout -> fox enters the locked Fleeing state");
            Check(p.shoutSource != null && p.shoutSource.clip != null && p.shoutSource.clip.name == "sankar_no_swiping", "Shout AudioSource has the sankar_no_swiping clip");
            Check((p.shoutSource.isPlaying || Application.isBatchMode) && Mathf.Approximately(p.shoutSource.spatialBlend, 0f) && Mathf.Approximately(p.shoutSource.volume, 1f), "Shout clip plays as 2D at full volume");
            Check(hud.shoutBannerRoot.activeSelf && hud.shoutBannerSubText.text == "Swiper, no swiping!", "Shout banner shown");
            Check(!thief.progressBarRoot.gameObject.activeSelf && !bait.ReservedByThief && bait.State == CropState.ReadyToHarvest, "Stealing cancelled, crop left untouched");
            Check(lm.Chases == chasesBefore + 1 && gm.ThievesChased == 1, "Chase counted once");
            Check(!thief.ShoutedAt(thief.transform.position) && !thief.CanBeShouted, "Fleeing is locked (a second shout does nothing)");
            Check(lm.Chases == chasesBefore + 1, "Chase still counted exactly once");
            Time.timeScale = 1f;
            float fleeStart = Time.time;
            ThiefState seen = thief.State; bool interrupted = false;
            while (thief.IsActive && Time.time - fleeStart < 8f) { if (thief.State != ThiefState.Fleeing) interrupted = true; yield return null; }
            Check(!interrupted, "Fleeing was never interrupted");
            Check(!thief.IsActive && Time.time - fleeStart <= 6.2f, "Fox exits and despawns within the 6 s safety window (" + (Time.time - fleeStart).ToString("0.0") + " s)");
            Check(gate.IsOpen, "Fleeing fox opened the closed gate instead of getting stuck");
            Time.timeScale = 6f;

            // ---- second raid: fox escapes with loot -> stolen count
            p.transform.position = new Vector3(-12f, 0f, 8.5f); Physics.SyncTransforms();
            foreach (var e in EggPickup.All.ToArray()) if (e != null) UnityEngine.Object.Destroy(e.gameObject);
            var bait2 = CropPlot.All[2]; bait2.Plant(); bait2.baseGrowTime = 0.3f;
            yield return WaitFor(() => bait2.State == CropState.ReadyToHarvest, 5f);
            yield return WaitFor(() => thief.IsActive, 25f);
            Check(thief.IsActive, "Fox comes back for another raid during the night");
            yield return WaitFor(() => thief.State == ThiefState.FleeWithLoot, 30f);
            Check(thief.State == ThiefState.FleeWithLoot && (bait.State == CropState.Empty || bait2.State == CropState.Empty), "Steal completes after 3s and the crop is removed");
            yield return WaitFor(() => gm.StolenCount == 1, 40f);
            Check(gm.StolenCount == 1, "Fox escaping with loot -> Stolen 1/5");
            _ = seen;

            // ---- dawn
            dn.SkipPhase();
            yield return Frames(5);
            Check(!dn.IsNight, "Day returns");

            // ---- levels
            p.transform.position = new Vector3(0f, 0f, -4f); Physics.SyncTransforms();
            Check(lm.LevelNumber == 1, "Still level 1 before quests done");
            for (int i = 0; i < 3; i++) lm.RegisterHarvest();
            for (int i = 0; i < 2; i++) lm.RegisterEgg();
            Check(lm.LevelNumber == 2 && Mathf.Approximately(lm.GrowthMultiplier, 1.4f) && p.HP == 100, "Level 1 complete -> Level 2, growth +40%, HP restored");
            Check(hud.bannerRoot.activeSelf, "LEVEL UP banner shown");
            Check(lm.HealAmount == 25, "Heal still 25 on level 2 start");
            for (int i = 0; i < 5; i++) lm.RegisterHarvest();
            for (int i = 0; i < 3; i++) lm.RegisterEgg();
            for (int i = 0; i < 2; i++) lm.RegisterMilk();
            lm.RegisterChase();
            Check(lm.LevelNumber == 3 && lm.HealAmount == 35 && lm.ThiefSpeedMultiplier > 1f, "Level 2 complete -> Level 3, heal +35, faster fox");

            // ---- pause
            gm.Pause();
            Check(gm.State == GameState.Paused && Time.timeScale == 0f && hud.pausePanel.activeSelf, "Pause stops time and shows menu");
            gm.Resume();
            Check(gm.State == GameState.Playing && Time.timeScale == 1f && !hud.pausePanel.activeSelf, "Resume");

            // ---- victory
            for (int i = 0; i < 6; i++) lm.RegisterHarvest();
            for (int i = 0; i < 4; i++) lm.RegisterEgg();
            for (int i = 0; i < 3; i++) lm.RegisterMilk();
            for (int i = 0; i < 2; i++) lm.RegisterChase();
            Check(gm.State == GameState.Victory && hud.victoryPanel.activeSelf && hud.victoryStats.text.Length > 20, "Level 3 complete -> Victory screen with stats");

            // ---- game over (fresh state check via direct call)
            yield return null;
            log.Add("INFO  Victory stats:\n" + hud.victoryStats.text);
            Check(hud.questText.text.Contains("Harvest Crops"), "HUD quest checklist text: " + hud.questText.text.Split('\n')[0]);
        }
    }
}
