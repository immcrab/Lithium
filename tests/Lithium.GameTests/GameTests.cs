using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using Lithium.Core;
using Lithium.Game;
using Lithium.Metrics;
using Lithium.Optimizations;
using Lithium.UI;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lithium.GameTests
{
    // Runs in the actual game. Results go to BepInEx/LithiumTests. Don't leave this installed.
    [BepInPlugin("dev.lithium.gametests", "Lithium Game Tests", "1.0.0")]
    [BepInDependency(Plugin.Id)]
    internal sealed class GameTests : BaseUnityPlugin
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private static string folder;

        private void Awake()
        {
            folder = Path.Combine(Paths.BepInExRootPath, "LithiumTests");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "results.txt"), "");
            var host = new GameObject("Lithium tests") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(host);
            host.AddComponent<Runner>();
        }

        private static void Write(string line) => File.AppendAllText(Path.Combine(folder, "results.txt"), line + "\n");

        private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Private).GetValue(owner);

        private sealed class Runner : MonoBehaviour
        {
            private LithiumRuntime runtime;
            private LithiumConfig config;
            private OptimizationManager manager;
            private LithiumWindow window;
            private UniversalRenderPipelineAsset pipeline;
            private int failed;

            private void Check(bool passed, string name)
            {
                if (!passed)
                    failed++;
                Write((passed ? "ok    " : "FAIL  ") + name);
            }

            private Optimization Get(string id) => manager.All.First(o => o.Id == id);

            private string State()
            {
                string cameras = string.Join(",", Resources.FindObjectsOfTypeAll<Camera>().Where(c => c.gameObject.scene.IsValid())
                    .OrderBy(c => c.GetInstanceID()).Select(c => c.GetInstanceID() + ":" + c.enabled + ":" + c.cullingMask));
                return $"{pipeline.renderScale}|{pipeline.supportsCameraOpaqueTexture}|{pipeline.supportsCameraDepthTexture}|" +
                       $"{QualitySettings.globalTextureMipmapLimit}|{Application.targetFrameRate}|{Time.fixedDeltaTime}|{cameras}";
            }

            private static string Loop() => string.Join(",", PlayerLoop.GetCurrentPlayerLoop().subSystemList
                .Select(s => s.type?.Name + "(" + string.Join(" ", (s.subSystemList ?? Array.Empty<PlayerLoopSystem>()).Select(x => x.type?.Name)) + ")"));

            private void DisableAll()
            {
                foreach (string id in OptimizationIds.All)
                    config.SetEnabled(id, false);
            }

            private IEnumerator Start()
            {
                runtime = Resources.FindObjectsOfTypeAll<LithiumRuntime>().Single();
                config = Field<LithiumConfig>(runtime, "config");
                manager = Field<OptimizationManager>(runtime, "optimizations");
                window = Field<LithiumWindow>(runtime, "window");
                pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;

                while (!GameBridge.IsReady)
                    yield return null;
                yield return new WaitForSecondsRealtime(25f);

                Write($"Gorilla Tag {Application.version}, VR {GameBridge.IsVr}, {Compatibility.Level}");
                Write("First start: " + string.Join("; ", manager.All.Select(o => $"{o.Id} active={o.IsActive} ({o.Note})")));
                Check(config.Preset.Value == Preset.Balanced, "a new install starts on Balanced");

                DisableAll();
                yield return null;
                string baseline = State();
                Write("Baseline: " + baseline.Substring(0, baseline.IndexOf("|", baseline.IndexOf("|0.0", StringComparison.Ordinal) + 1, StringComparison.Ordinal)));

                yield return TestEach(baseline);
                TestConflict(baseline);
                TestIdleCap(baseline);
                TestConfig();
                yield return TestWindow();
                yield return TestComparison();
                TestOverhead();

                config.RestoreDefaults();
                Write(failed == 0 ? "ALL PASSED" : failed + " FAILED");
                Write("DONE");
            }

            private IEnumerator TestEach(string baseline)
            {
                foreach (Optimization optimization in manager.All)
                {
                    config.SetEnabled(optimization.Id, true);
                    yield return new WaitForSecondsRealtime(1.5f);
                    Write($"      {optimization.Id}: active={optimization.IsActive} note={optimization.Note}");
                    if (optimization.IsActive)
                        yield return CheckApplied(optimization.Id, baseline);
                    else
                        Check(!string.IsNullOrEmpty(optimization.Note), optimization.Id + " explains why it is not running");

                    config.SetEnabled(optimization.Id, false);
                    yield return null;
                    Check(!optimization.IsActive && State() == baseline, optimization.Id + " is fully undone");
                }
            }

            private IEnumerator CheckApplied(string id, string baseline)
            {
                switch (id)
                {
                    case OptimizationIds.HiddenCameras:
                        Camera main = Camera.main;
                        int maskInScripts = main.cullingMask;
                        int maskWhileDrawing = -1;
                        var drawn = new List<string>();
                        void OnCamera(ScriptableRenderContext context, Camera camera)
                        {
                            if (camera == main)
                                maskWhileDrawing = camera.cullingMask;
                            if (camera.cullingMask != 0)
                                drawn.Add(camera.name);
                        }

                        RenderPipelineManager.beginCameraRendering += OnCamera;
                        yield return null;
                        yield return null;
                        RenderPipelineManager.beginCameraRendering -= OnCamera;
                        Check(maskWhileDrawing == 0 && maskInScripts != 0 && drawn.Count > 0, $"{id} blanks the covered camera only while drawing (still drawn: {string.Join(",", drawn.Distinct())})");
                        yield return Screenshot("hidden-cameras-on");
                        config.SetEnabled(id, false);
                        yield return null;
                        yield return Screenshot("hidden-cameras-off");
                        config.SetEnabled(id, true);
                        break;
                    case OptimizationIds.SpectatorCamera:
                        Check(!GameBridge.SpectatorCamera.enabled, id + " turns the spectator camera off");
                        yield return Screenshot("spectator-off");
                        break;
                    case OptimizationIds.ScreenCopies:
                        Check(!pipeline.supportsCameraOpaqueTexture && !pipeline.supportsCameraDepthTexture, id + " restores the game's setting");
                        break;
                    case OptimizationIds.RenderScale:
                        Check(Mathf.Approximately(pipeline.renderScale, config.RenderScale.Value), id + " sets the resolution");
                        config.SetRenderScale(0.6f);
                        Check(Mathf.Approximately(pipeline.renderScale, 0.6f), id + " follows the slider at once");
                        break;
                    case OptimizationIds.HalfTextures:
                        ulong before = Texture.currentTextureMemory;
                        Check(QualitySettings.globalTextureMipmapLimit == 1, id + " lowers texture size");
                        config.SetEnabled(id, false);
                        yield return new WaitForSecondsRealtime(2f);
                        Write($"      texture memory {before / 1048576} MB on, {Texture.currentTextureMemory / 1048576} MB off");
                        Check(before < Texture.currentTextureMemory, id + " uses less texture memory");
                        break;
                    case OptimizationIds.ZonePreRead:
                        yield return new WaitForSecondsRealtime(5f);
                        manager.Sync();
                        Write("      " + Get(id).Note);
                        Check(Get(id).Note.StartsWith("Done") && !Get(id).Note.Contains(" 0 MB"), id + " finishes reading");
                        break;
                    case OptimizationIds.IdleCap:
                        Check(Application.isFocused == State().Equals(baseline), id + " only acts in the background");
                        break;
                }
            }

            private void TestConflict(string baseline)
            {
                Optimization scale = Get(OptimizationIds.RenderScale);
                config.SetEnabled(scale.Id, true);
                for (int i = 0; i < ValueOverride<float>.ConflictLimit; i++)
                {
                    pipeline.renderScale = 0.9f;
                    manager.Sync();
                }

                Check(!scale.IsActive && Mathf.Approximately(pipeline.renderScale, 0.9f) && scale.Note.Contains("stepped aside"), "steps aside when another mod fights over a setting");
                config.SetEnabled(scale.Id, false);
                pipeline.renderScale = 0.95f;
                Check(State() == baseline, "conflict leaves nothing behind");
                config.SetEnabled(scale.Id, true);
                Check(scale.IsActive, "switching off and on again clears a conflict");
                config.SetEnabled(scale.Id, false);
            }

            private void TestIdleCap(string baseline)
            {
                Optimization idle = Get(OptimizationIds.IdleCap);
                config.SetEnabled(idle.Id, true);
                if (!idle.IsActive)
                {
                    Check(GameBridge.IsVr, "idle cap never runs in VR");
                    config.SetEnabled(idle.Id, false);
                    return;
                }

                MethodInfo update = typeof(IdleCap).GetMethod("Update", Private);
                update.Invoke(idle, new object[] { false });
                Check(Application.targetFrameRate == config.IdleFps.Value, "idle cap lowers the frame rate in the background");
                update.Invoke(idle, new object[] { true });
                config.SetEnabled(idle.Id, false);
                Check(State() == baseline, "idle cap gives the frame rate back, physics timing untouched");
            }

            private void TestConfig()
            {
                string clipboard = GUIUtility.systemCopyBuffer;
                config.UsePreset(Preset.LowEnd);
                Check(config.IsEnabled(OptimizationIds.HalfTextures) && Mathf.Approximately(config.RenderScale.Value, 0.7f), "Low-End preset applies");
                string text = File.ReadAllText(config.Export());
                string copied = GUIUtility.systemCopyBuffer;
                Write($"      clipboard {copied.Length} characters, file {text.Length}, focused {Application.isFocused}");
                Check(SettingsText.TryRead(copied, out _, out _), "export reaches the clipboard");
                config.UsePreset(Preset.Balanced);
                Check(config.Import(text) == null && config.Preset.Value == Preset.LowEnd && config.IsEnabled(OptimizationIds.HalfTextures), "import restores an export");
                GUIUtility.systemCopyBuffer = clipboard;
                Check(config.Import("nonsense") != null && config.Preset.Value == Preset.LowEnd, "bad import changes nothing");
                config.SetEnabled(OptimizationIds.HalfTextures, false);
                Check(config.Preset.Value == Preset.Custom, "changing one setting switches to Custom");
                config.RestoreDefaults();
                Check(config.Preset.Value == Preset.Balanced && !config.IsEnabled(OptimizationIds.RenderScale), "restore defaults works");
                Check(Directory.GetFiles(Path.Combine(config.DataFolder, "backups"), "*.cfg").Length >= 2, "backups were written");
            }

            private IEnumerator TestWindow()
            {
                string loopBefore = Loop();
                window.enabled = true;
                var profiler = Field<FrameProfiler>(window, "profiler");
                yield return new WaitForSecondsRealtime(3f);
                profiler.Clear();
                float start = Time.realtimeSinceStartup;
                int frames = 0;
                while (frames < 500)
                {
                    yield return null;
                    frames++;
                }

                float expected = (Time.realtimeSinceStartup - start) * 1000f / frames;
                float frame = profiler.Frames.Average();
                Write($"      frame {frame:0.00} ms, work {profiler.Work.Average():0.00} ms, by the clock {expected:0.00} ms, gpu {Field<GpuTimer>(window, "gpu").Read()}");
                var system = Field<SystemMetrics>(window, "system");
                Write($"      cpu {system.CpuPercent}% memory {system.MemoryMb} MB heap {system.ManagedHeapMb} MB garbage {system.GarbageMbPerSecond} MB/s textures {system.TextureMb} MB");
                Check(Mathf.Abs(frame - expected) < expected * 0.03f, "frame time agrees with the clock");

                FieldInfo page = typeof(LithiumWindow).GetField("page", Private);
                FieldInfo scroll = typeof(LithiumWindow).GetField("scroll", Private);
                foreach (object value in Enum.GetValues(page.FieldType))
                {
                    page.SetValue(window, value);
                    scroll.SetValue(window, Vector2.zero);
                    yield return null;
                    yield return Screenshot("page-" + value);
                }

                scroll.SetValue(window, new Vector2(0f, 9999f));
                page.SetValue(window, Enum.Parse(page.FieldType, "Optimizations"));
                yield return null;
                yield return Screenshot("page-Optimizations-end");
                window.enabled = false;
                yield return null;
                Check(Loop() == loopBefore, "closing the window removes every timestamp from the game loop");
            }

            private IEnumerator TestComparison()
            {
                config.UsePreset(Preset.Performance);
                window.enabled = true;
                yield return new WaitForSecondsRealtime(2f);
                var comparison = Field<ComparisonRunner>(window, "comparison");
                typeof(LithiumWindow).GetMethod("StartComparison", Private).Invoke(window, null);
                while (comparison.IsRunning)
                    yield return null;
                Write($"      off/on with {string.Join(", ", comparison.Compared)}: cpu {Line(comparison.Cpu)} gpu {Line(comparison.Gpu)} fps {Line(comparison.Fps)}");
                Check(comparison.HasResult && !manager.Suspended && manager.ActiveCount == comparison.Compared.Count, "comparison finishes and turns everything back on");
                typeof(LithiumWindow).GetField("page", Private).SetValue(window, Enum.ToObject(typeof(LithiumWindow).GetField("page", Private).FieldType, 2));
                typeof(LithiumWindow).GetField("scroll", Private).SetValue(window, Vector2.zero);
                yield return new WaitForSecondsRealtime(1f);
                yield return Screenshot("comparison");

                typeof(LithiumWindow).GetMethod("StartComparison", Private).Invoke(window, null);
                yield return new WaitForSecondsRealtime(1f);
                window.enabled = false;
                Check(!manager.Suspended && manager.ActiveCount > 0, "closing the window mid-comparison leaves optimizations on");
            }

            private static string Line(PairedComparison c) => $"{c.Before:0.000}>{c.After:0.000} {c.ChangePercent:0.0}% {c.Verdict}";

            private void TestOverhead()
            {
                MethodInfo method = typeof(LithiumRuntime).GetMethod("Update", Private);
                var update = (Action)Delegate.CreateDelegate(typeof(Action), runtime, method);
                update();
                const int calls = 10000;
                long heap = GC.GetTotalMemory(false);
                var watch = Stopwatch.StartNew();
                for (int i = 0; i < calls; i++)
                    update();
                double micro = watch.Elapsed.TotalMilliseconds * 1000 / calls;
                watch.Restart();
                manager.Sync();
                Write($"      closed window: {micro:0.00} us per frame, about {(GC.GetTotalMemory(false) - heap) / (double)calls:0} bytes per frame, sync {watch.Elapsed.TotalMilliseconds:0.000} ms once a second");
                Check(micro < 20, "idle overhead is negligible");
            }

            private static IEnumerator Screenshot(string name)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
                yield return null;
                yield return null;
            }
        }
    }
}
