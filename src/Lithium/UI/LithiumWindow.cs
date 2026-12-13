using Lithium.Core;
using Lithium.Game;
using Lithium.Metrics;
using Lithium.Optimizations;
using UnityEngine;

namespace Lithium.UI
{
    // Only enabled while open, so nothing runs when it's closed.
    internal sealed class LithiumWindow : MonoBehaviour
    {
        private enum Page
        {
            Overview,
            Optimizations,
            Performance,
            Settings,
            About
        }

        private const int WindowId = 0x4C69;
        private const float Width = 900f;
        private const float Height = 600f;
        private const float RailWidth = 190f;
        private const float RefreshSeconds = 0.25f;
        private const string Unavailable = "Unavailable";

        private static readonly Page[] Pages = { Page.Overview, Page.Optimizations, Page.Performance, Page.Settings, Page.About };
        private static readonly Preset[] Presets = { Preset.Balanced, Preset.Performance, Preset.LowEnd, Preset.Custom };

        private LithiumConfig config;
        private OptimizationManager optimizations;
        private FrameProfiler profiler;
        private GpuTimer gpu;
        private SystemMetrics system;
        private ComparisonRunner comparison;

        private Theme theme;
        private Rect area;
        private bool placed;
        private Page page;
        private Vector2 scroll;
        private float nextRefresh;
        private bool justOpened;
        private Coroutine comparisonRoutine;

        private CursorLockMode previousLock;
        private bool previousVisible;

        private float? pendingScale;
        private int? pendingIdleFps;
        private bool confirmRestore;
        private string message;
        private bool messageIsError;

        // refreshed every RefreshSeconds so the numbers are readable
        private float frameMs;
        private float workMs;
        private float slowMs;
        private float? gpuMs;
        private readonly float[] stageMs = new float[FrameProfiler.StageCount];

        public void Initialize(LithiumConfig config, OptimizationManager optimizations, FrameProfiler profiler,
            GpuTimer gpu, SystemMetrics system, ComparisonRunner comparison)
        {
            this.config = config;
            this.optimizations = optimizations;
            this.profiler = profiler;
            this.gpu = gpu;
            this.system = system;
            this.comparison = comparison;
        }

        private void OnEnable()
        {
            // AddComponent calls this before Initialize
            if (config == null)
                return;

            previousLock = Cursor.lockState;
            previousVisible = Cursor.visible;
            message = null;
            confirmRestore = false;
            nextRefresh = Time.unscaledTime + 0.5f;
            justOpened = true;
            profiler.Install();
            gpu.Start();
            system.Start();
        }

        private void OnDisable()
        {
            if (config == null)
                return;

            if (comparisonRoutine != null)
                StopCoroutine(comparisonRoutine);
            comparisonRoutine = null;
            if (comparison.IsRunning)
                comparison.Stop();

            profiler.Uninstall();
            gpu.Dispose();
            system.Dispose();
            Cursor.lockState = previousLock;
            Cursor.visible = previousVisible;
        }

        private void Update()
        {
            if (Cursor.lockState != CursorLockMode.None)
                Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            system.EveryFrame();
            if (Time.unscaledTime < nextRefresh)
                return;

            nextRefresh = Time.unscaledTime + RefreshSeconds;
            if (justOpened)
            {
                // skip the hitch from opening the window
                justOpened = false;
                profiler.Clear();
            }

            system.Sample();
            gpuMs = gpu.Read();
            // comparisons clear the history every round, keep the old numbers up
            if (comparison.IsRunning || profiler.Frames.Count < 10)
                return;

            frameMs = profiler.Frames.Average();
            workMs = profiler.Work.Average();
            slowMs = profiler.Frames.SlowestOnePercent();
            for (int i = 0; i < stageMs.Length; i++)
                stageMs[i] = profiler.StageHistory((Stage)i).Average();
        }

        private void OnGUI()
        {
            if (theme == null)
                theme = new Theme();

            GUISkin previousSkin = GUI.skin;
            Matrix4x4 previousMatrix = GUI.matrix;
            int previousDepth = GUI.depth;

            float fit = Mathf.Min(Screen.width / (Width + 20f), Screen.height / (Height + 20f));
            float scale = Mathf.Min(Mathf.Max(1f, Screen.height / 1080f), fit);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.depth = -1000;
            GUI.skin = theme.Skin;

            float screenWidth = Screen.width / scale;
            float screenHeight = Screen.height / scale;
            if (!placed)
            {
                area = new Rect((screenWidth - Width) / 2f, (screenHeight - Height) / 2f, Width, Height);
                placed = true;
            }

            area = GUI.Window(WindowId, area, DrawWindow, GUIContent.none, theme.Window);
            area.x = Mathf.Clamp(area.x, 100f - Width, screenWidth - 100f);
            area.y = Mathf.Clamp(area.y, 0f, Mathf.Max(0f, screenHeight - 60f));
            GUI.matrix = previousMatrix;
            GUI.depth = previousDepth;
            GUI.skin = previousSkin;
        }

        private void DrawWindow(int id)
        {
            DrawRail();
            GUILayout.BeginArea(new Rect(RailWidth + 24f, 20f, Width - RailWidth - 44f, Height - 36f));
            GUILayout.BeginHorizontal();
            GUILayout.Label(page.ToString(), theme.Title);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close", theme.Button))
                enabled = false;
            GUILayout.EndHorizontal();
            GUILayout.Space(12f);

            scroll = GUILayout.BeginScrollView(scroll);
            switch (page)
            {
                case Page.Overview: DrawOverview(); break;
                case Page.Optimizations: DrawOptimizations(); break;
                case Page.Performance: DrawPerformance(); break;
                case Page.Settings: DrawSettings(); break;
                case Page.About: DrawAbout(); break;
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
            GUI.DragWindow(new Rect(0f, 0f, Width, 56f));
        }

        private void DrawRail()
        {
            GUI.DrawTexture(new Rect(18f, 20f, 36f, 36f), theme.Logo);
            GUI.Label(new Rect(64f, 23f, 120f, 30f), Plugin.Name, theme.Title);
            Theme.Fill(new Rect(RailWidth, 0f, 1f, Height), Theme.Line);

            for (int i = 0; i < Pages.Length; i++)
            {
                var row = new Rect(0f, 84f + i * 38f, RailWidth, 36f);
                bool selected = page == Pages[i];
                if (GUI.Button(row, Pages[i].ToString(), selected ? theme.NavSelected : theme.Nav) && !selected)
                {
                    page = Pages[i];
                    scroll = Vector2.zero;
                    message = null;
                    confirmRestore = false;
                }

                if (selected)
                    Theme.Fill(new Rect(0f, row.y, 3f, row.height), Theme.Accent);
            }

            GUI.Label(new Rect(18f, Height - 54f, RailWidth - 24f, 20f), $"{optimizations.ActiveCount} active", theme.Small);
            GUI.Label(new Rect(18f, Height - 34f, RailWidth - 24f, 20f), "Version " + Plugin.Version, theme.Small);
        }

        private void DrawOverview()
        {
            if (Compatibility.Level != Support.Tested)
            {
                Colored(Compatibility.Message, theme.Body, Theme.Warning);
                GUILayout.Space(10f);
            }

            GUILayout.Label("Preset", theme.Heading);
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            GUI.enabled = !comparison.IsRunning;
            foreach (Preset preset in Presets)
            {
                string label = preset == Preset.LowEnd ? "Low-End" : preset.ToString();
                if (GUILayout.Button(label, config.Preset.Value == preset ? theme.ButtonSelected : theme.Button) && config.Preset.Value != preset)
                    config.UsePreset(preset);
            }

            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            GUILayout.Label(PresetDefinition.For(config.Preset.Value)?.Summary ?? "Your own mix. Change it on the Optimizations page.", theme.Small);
            GUILayout.Space(16f);

            GUILayout.BeginHorizontal();
            Metric("Frame rate", frameMs > 0f ? $"{1000f / frameMs:0} FPS" : null, slowMs > 0f ? $"Slowest 1%: {1000f / slowMs:0} FPS" : "");
            Metric("Frame time", frameMs > 0f ? $"{frameMs:0.0} ms" : null, $"Working: {workMs:0.0} ms");
            Metric("Graphics card", gpuMs.HasValue ? $"{gpuMs:0.0} ms" : null, "Per frame");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            Metric("Processor", system.CpuPercent.HasValue ? $"{system.CpuPercent:0.0}%" : null, $"Of all {SystemInfo.processorCount} threads");
            Metric("Memory", system.MemoryMb.HasValue ? $"{system.MemoryMb / 1024f:0.0} GB" : null, "Used by the game");
            Metric("Textures", system.TextureMb > 0f ? $"{system.TextureMb:0} MB" : null, "Graphics memory");
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("Status", theme.Heading);
            GUILayout.Space(6f);
            foreach (var opt in optimizations.All)
            {
                if (!config.IsEnabled(opt.Id))
                    continue;

                GUILayout.BeginHorizontal();
                Rect dot = GUILayoutUtility.GetRect(18f, 20f, GUILayout.ExpandWidth(false));
                Theme.Fill(new Rect(dot.x, dot.y + 6f, 8f, 8f), opt.IsActive ? Theme.Good : Theme.Muted);
                GUILayout.Label(opt.Name, theme.Body, GUILayout.Width(250f));
                GUILayout.Label((opt.IsActive ? "On. " : "Not running. ") + opt.Note, theme.Small);
                GUILayout.EndHorizontal();
                GUILayout.Space(4f);
            }
        }

        private void Metric(string name, string value, string detail)
        {
            GUILayout.BeginVertical(theme.Card, GUILayout.Width(205f), GUILayout.Height(92f));
            GUILayout.Label(name, theme.Small);
            if (value != null)
                GUILayout.Label(value, theme.Number);
            else
                Colored(Unavailable, theme.Heading, Theme.Muted);
            GUILayout.Label(value != null ? detail : "Not reported on this setup", theme.Small);
            GUILayout.EndVertical();
            GUILayout.Space(10f);
        }

        private void DrawOptimizations()
        {
            if (optimizations.All.Count == 0)
            {
                Colored(Compatibility.Message, theme.Body, Theme.Warning);
                return;
            }

            GUI.enabled = !comparison.IsRunning;
            foreach (var opt in optimizations.All)
            {
                bool on = config.IsEnabled(opt.Id);
                GUILayout.BeginVertical(theme.Card);
                GUILayout.BeginHorizontal();
                GUILayout.Label(opt.Name, theme.Heading);
                GUILayout.FlexibleSpace();
                if (Switch(on))
                    config.SetEnabled(opt.Id, !on);
                GUILayout.EndHorizontal();
                GUILayout.Space(4f);
                GUILayout.Label(opt.Description, theme.Body);
                GUILayout.Space(4f);
                GUILayout.Label("Measured: " + opt.Evidence + ".", theme.Small);

                if (opt.Id == OptimizationIds.RenderScale)
                    DrawRenderScale();
                else if (opt.Id == OptimizationIds.IdleCap)
                    DrawIdleFps();

                if (on && !string.IsNullOrEmpty(opt.Note))
                    Colored(opt.Note, theme.Small, opt.IsActive ? Theme.Good : Theme.Warning);
                GUILayout.EndVertical();
            }

            GUI.enabled = true;
        }

        private void DrawRenderScale()
        {
            float shown = pendingScale ?? config.RenderScale.Value;
            float picked = Slider("Resolution", $"{shown * 100f:0}%", shown, SettingsSnapshot.MinRenderScale, SettingsSnapshot.MaxRenderScale);
            picked = Mathf.Round(picked * 20f) / 20f;
            if (Mathf.Abs(picked - shown) > 0.02f)
                pendingScale = picked;

            // save on release, not on every drag step
            if (pendingScale.HasValue && GUIUtility.hotControl == 0)
            {
                config.SetRenderScale(pendingScale.Value);
                pendingScale = null;
            }
        }

        private void DrawIdleFps()
        {
            int shown = pendingIdleFps ?? config.IdleFps.Value;
            float slider = Slider("Frame rate", $"{shown} FPS", shown, SettingsSnapshot.MinIdleFps, SettingsSnapshot.MaxIdleFps);
            int picked = Mathf.RoundToInt(slider / 5f) * 5;
            if (Mathf.Abs(slider - shown) > 1f && picked != shown)
                pendingIdleFps = picked;
            if (pendingIdleFps.HasValue && GUIUtility.hotControl == 0)
            {
                config.SetIdleFps(pendingIdleFps.Value);
                pendingIdleFps = null;
            }
        }

        private float Slider(string name, string value, float current, float min, float max)
        {
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, theme.Body, GUILayout.Width(90f));
            Rect track = GUILayoutUtility.GetRect(300f, 20f, GUILayout.ExpandWidth(false));
            Theme.Fill(new Rect(track.x, track.y + 8f, track.width, 4f), Theme.Line);
            float result = GUI.HorizontalSlider(new Rect(track.x, track.y + 3f, track.width, 14f), current, min, max, GUIStyle.none, theme.SliderThumb);
            GUILayout.Space(14f);
            GUILayout.Label(value, theme.Body);
            GUILayout.EndHorizontal();
            return result;
        }

        private bool Switch(bool on)
        {
            Rect track = GUILayoutUtility.GetRect(36f, 18f, GUILayout.ExpandWidth(false));
            bool clicked = GUI.Button(track, GUIContent.none, on ? theme.SwitchOn : theme.SwitchOff);
            GUI.Box(new Rect(on ? track.xMax - 16f : track.x + 2f, track.y + 2f, 14f, 14f), GUIContent.none, theme.Knob);
            return clicked;
        }

        private void DrawPerformance()
        {
            DrawComparison();

            GUILayout.BeginVertical(theme.Card);
            GUILayout.Label("Where each frame goes", theme.Heading);
            GUILayout.Space(4f);
            GUILayout.Label(Bottleneck.Describe(frameMs, stageMs[(int)Stage.Waiting], gpuMs,
                stageMs[(int)Stage.Physics], stageMs[(int)Stage.Scripts], stageMs[(int)Stage.Rendering]), theme.Body);
            GUILayout.Space(8f);
            StageBar("Physics", Stage.Physics, Theme.Accent);
            StageBar("Scripts", Stage.Scripts, Theme.Accent);
            StageBar("Preparing graphics", Stage.Rendering, Theme.Accent);
            StageBar("Other", Stage.Other, Theme.Accent);
            StageBar("Waiting", Stage.Waiting, Theme.Muted);
            GUILayout.EndVertical();

            GUILayout.BeginVertical(theme.Card);
            GUILayout.Label("Script memory", theme.Heading);
            GUILayout.Space(4f);
            string garbage = system.GarbageMbPerSecond.HasValue ? $"about {system.GarbageMbPerSecond:0.0} MB per second" : "measuring";
            GUILayout.Label($"In use: {system.ManagedHeapMb:0} MB. New allocations: {garbage}.", theme.Body);
            GUILayout.Label("Allocations are estimated from memory growth and include this window.", theme.Small);
            GUILayout.EndVertical();
        }

        private void StageBar(string name, Stage stage, Color color)
        {
            float milliseconds = stageMs[(int)stage];
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, theme.Body, GUILayout.Width(140f));
            Rect bar = GUILayoutUtility.GetRect(380f, 20f, GUILayout.ExpandWidth(false));
            Theme.Fill(new Rect(bar.x, bar.y + 6f, bar.width, 8f), Theme.Line);
            if (frameMs > 0f)
                Theme.Fill(new Rect(bar.x, bar.y + 6f, bar.width * Mathf.Clamp01(milliseconds / frameMs), 8f), color);
            GUILayout.Space(14f);
            GUILayout.Label($"{milliseconds:0.00} ms", theme.Body);
            GUILayout.EndHorizontal();
        }

        private void DrawComparison()
        {
            GUILayout.BeginVertical(theme.Card);
            GUILayout.Label("Before and after", theme.Heading);
            GUILayout.Space(4f);

            if (comparison.IsRunning)
            {
                GUILayout.Label($"Measuring, {comparison.Progress * 100f:0}% done. Stand still and keep this window open.", theme.Body);
                GUILayout.EndVertical();
                return;
            }

            GUILayout.Label("Turns your active optimizations off and on six times and compares them. Takes about 25 seconds.", theme.Body);
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            GUI.enabled = optimizations.ActiveCount > 0;
            if (GUILayout.Button("Run comparison", theme.Button))
                StartComparison();
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            if (comparison.HasResult)
            {
                GUILayout.Space(10f);
                GUILayout.BeginHorizontal();
                Cell("", theme.Small);
                Cell("Off", theme.Small);
                Cell("On", theme.Small);
                Cell("Result", theme.Small);
                GUILayout.EndHorizontal();
                ResultRow("Processor time", comparison.Cpu, " ms", true);
                ResultRow("Graphics card time", comparison.Gpu, " ms", true);
                ResultRow("Frame rate", comparison.Fps, " FPS", false);
                GUILayout.Space(6f);
                GUILayout.Label($"Finished at {comparison.FinishedAt:HH:mm}, with: {string.Join(", ", comparison.Compared)}. The frame rate cannot go above the limit set by the game or headset, so look at the times first.", theme.Small);
            }

            GUILayout.EndVertical();
        }

        private void StartComparison() => comparisonRoutine = StartCoroutine(comparison.Run());

        private void ResultRow(string name, PairedComparison result, string unit, bool lowerIsBetter)
        {
            GUILayout.BeginHorizontal();
            Cell(name, theme.Body);
            if (result.Verdict == Verdict.Unavailable)
            {
                Cell(Unavailable, theme.Small);
                GUILayout.EndHorizontal();
                return;
            }

            string format = lowerIsBetter ? "0.00" : "0";
            Cell(result.Before.ToString(format) + unit, theme.Body);
            Cell(result.After.ToString(format) + unit, theme.Body);
            if (result.Verdict == Verdict.NoClearDifference)
            {
                Cell("No clear difference", theme.Small);
            }
            else
            {
                bool better = (result.Verdict == Verdict.Lower) == lowerIsBetter;
                string change = $"{Mathf.Abs((float)result.ChangePercent):0}% {(result.Verdict == Verdict.Lower ? "less" : "more")}";
                Colored(change, theme.Body, better ? Theme.Good : Theme.Warning);
            }

            GUILayout.EndHorizontal();
        }

        private static void Cell(string text, GUIStyle style) => GUILayout.Label(text, style, GUILayout.Width(150f));

        private void DrawSettings()
        {
            if (message != null)
            {
                Colored(message, theme.Body, messageIsError ? Theme.Warning : Theme.Good);
                GUILayout.Space(10f);
            }

            GUI.enabled = !comparison.IsRunning;
            GUILayout.BeginVertical(theme.Card);
            GUILayout.Label("Share settings", theme.Heading);
            GUILayout.Space(4f);
            GUILayout.Label("Export copies your settings to the clipboard and saves them to a file. Import reads them from the clipboard.", theme.Body);
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Export", theme.Button))
                Export();
            if (GUILayout.Button("Import from clipboard", theme.Button))
            {
                string error = config.Import(GUIUtility.systemCopyBuffer);
                Show(error ?? "Settings imported.", error != null);
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.BeginVertical(theme.Card);
            GUILayout.Label("Restore defaults", theme.Heading);
            GUILayout.Space(4f);
            GUILayout.Label("Goes back to the Balanced preset and resets every value. Your current settings are backed up first.", theme.Body);
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (!confirmRestore)
            {
                if (GUILayout.Button("Restore defaults", theme.Button))
                    confirmRestore = true;
            }
            else
            {
                if (GUILayout.Button("Yes, restore", theme.ButtonSelected))
                {
                    config.RestoreDefaults();
                    confirmRestore = false;
                    Show("Defaults restored.", false);
                }

                if (GUILayout.Button("Cancel", theme.Button))
                    confirmRestore = false;
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUI.enabled = true;

            GUILayout.BeginVertical(theme.Card);
            GUILayout.Label("Files", theme.Heading);
            GUILayout.Space(4f);
            GUILayout.Label($"This window opens with {config.MenuKey.Value}. Change the key in BepInEx/config/{Plugin.Id}.cfg.", theme.Body);
            GUILayout.Label("Exports and backups: " + config.DataFolder, theme.Small);
            GUILayout.EndVertical();
        }

        private void Export()
        {
            try
            {
                Show("Copied to the clipboard and saved to " + config.Export(), false);
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is System.UnauthorizedAccessException)
            {
                Show("The file could not be saved: " + e.Message, true);
            }
        }

        private void DrawAbout()
        {
            GUILayout.BeginHorizontal();
            Rect logo = GUILayoutUtility.GetRect(72f, 72f, GUILayout.ExpandWidth(false));
            GUI.DrawTexture(logo, theme.Logo);
            GUILayout.Space(16f);
            GUILayout.BeginVertical();
            GUILayout.Space(8f);
            GUILayout.Label(Plugin.Name + " " + Plugin.Version, theme.Title);
            GUILayout.Label(Plugin.Tagline, theme.Body);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(16f);

            GUILayout.BeginVertical(theme.Card);
            GUILayout.Label("This game", theme.Heading);
            GUILayout.Space(4f);
            Colored(Compatibility.Message, theme.Body, Compatibility.Level == Support.Tested ? Theme.Good : Theme.Warning);
            GUILayout.Label($"Unity {Application.unityVersion}, {SystemInfo.graphicsDeviceName}, {(GameBridge.IsVr ? "VR" : "no headset")}.", theme.Small);
            GUILayout.EndVertical();

            GUILayout.BeginVertical(theme.Card);
            GUILayout.Label("What Lithium does not do", theme.Heading);
            GUILayout.Space(4f);
            GUILayout.Label("It does not change movement, physics, tagging or networking. It never edits game files, and it leaves the game's log alone because the anti-cheat reads it. Every change is undone when you switch it off.", theme.Body);
            GUILayout.EndVertical();

            GUILayout.Label("Not affiliated with Another Axiom. Released under the MIT License.", theme.Small);
        }

        private void Show(string text, bool isError)
        {
            message = text;
            messageIsError = isError;
        }

        private static void Colored(string text, GUIStyle style, Color color)
        {
            Color previous = style.normal.textColor;
            style.normal.textColor = Theme.ForText(color);
            GUILayout.Label(text, style);
            style.normal.textColor = previous;
        }
    }
}
