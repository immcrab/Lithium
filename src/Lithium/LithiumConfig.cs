using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using Lithium.Core;
using UnityEngine;

namespace Lithium
{
    internal sealed class LithiumConfig
    {
        private const int BackupsKept = 10;

        public readonly ConfigEntry<Preset> Preset;
        public readonly ConfigEntry<KeyboardShortcut> MenuKey;
        public readonly ConfigEntry<float> RenderScale;
        public readonly ConfigEntry<int> IdleFps;

        private readonly ConfigFile file;
        private readonly Dictionary<string, ConfigEntry<bool>> enabled = new Dictionary<string, ConfigEntry<bool>>();
        private readonly string dataFolder = Path.Combine(Paths.ConfigPath, "Lithium");
        private bool backedUp;

        public LithiumConfig(ConfigFile file)
        {
            this.file = file;
            Preset = file.Bind("General", "Preset", Core.Preset.Balanced, "Changing a single setting in the menu switches this to Custom.");
            MenuKey = file.Bind("General", "MenuKey", new KeyboardShortcut(KeyCode.F8), "Opens the Lithium window.");

            PresetDefinition defaults = PresetDefinition.For(Core.Preset.Balanced);
            foreach (string id in OptimizationIds.All)
                enabled[id] = file.Bind("Optimizations", id, defaults.Enabled.Contains(id), "");

            RenderScale = file.Bind("Values", "RenderScale", defaults.RenderScale, new ConfigDescription(
                "Used by the RenderScale optimization. The game's own value is 0.95.",
                new AcceptableValueRange<float>(SettingsSnapshot.MinRenderScale, SettingsSnapshot.MaxRenderScale)));
            IdleFps = file.Bind("Values", "IdleFps", 30, new ConfigDescription(
                "Frame rate used by the IdleCap optimization.",
                new AcceptableValueRange<int>(SettingsSnapshot.MinIdleFps, SettingsSnapshot.MaxIdleFps)));

            // in case someone edited the cfg by hand
            if (PresetDefinition.For(Preset.Value) != null && !MatchesPreset(Preset.Value))
            {
                Plugin.Log.LogInfo($"Settings no longer match the {Preset.Value} preset, so it is now Custom.");
                Preset.Value = Core.Preset.Custom;
            }
        }

        public event Action Changed;

        public string DataFolder => dataFolder;

        public bool IsEnabled(string id) => enabled[id].Value;

        public void SetEnabled(string id, bool value) => Change(() =>
        {
            enabled[id].Value = value;
            Preset.Value = Core.Preset.Custom;
        });

        public void SetRenderScale(float value) => Change(() =>
        {
            RenderScale.Value = value;
            Preset.Value = Core.Preset.Custom;
        });

        public void SetIdleFps(int value) => Change(() => IdleFps.Value = value);

        public void UsePreset(Preset preset) => Change(() => WritePreset(preset));

        public void RestoreDefaults()
        {
            Backup();
            Change(() =>
            {
                MenuKey.Value = (KeyboardShortcut)MenuKey.DefaultValue;
                IdleFps.Value = (int)IdleFps.DefaultValue;
                WritePreset(Core.Preset.Balanced);
            });
        }

        public string Export()
        {
            string text = SettingsText.Write(Snapshot());
            Directory.CreateDirectory(dataFolder);
            string path = Path.Combine(dataFolder, "export.txt");
            File.WriteAllText(path, text);
            GUIUtility.systemCopyBuffer = text;
            return path;
        }

        // returns an error, or null if it worked
        public string Import(string text)
        {
            if (!SettingsText.TryRead(text, out SettingsSnapshot settings, out string error))
                return error;

            Backup();
            Change(() =>
            {
                foreach (string id in OptimizationIds.All)
                    enabled[id].Value = settings.Enabled[id];
                RenderScale.Value = settings.RenderScale;
                IdleFps.Value = settings.IdleFps;
                Preset.Value = MatchesPreset(settings.Preset) ? settings.Preset : Core.Preset.Custom;
            });
            return null;
        }

        private SettingsSnapshot Snapshot()
        {
            var settings = new SettingsSnapshot
            {
                Preset = Preset.Value,
                RenderScale = RenderScale.Value,
                IdleFps = IdleFps.Value
            };
            foreach (string id in OptimizationIds.All)
                settings.Enabled[id] = enabled[id].Value;
            return settings;
        }

        private void WritePreset(Preset preset)
        {
            PresetDefinition definition = PresetDefinition.For(preset);
            if (definition != null)
            {
                foreach (string id in OptimizationIds.All)
                    enabled[id].Value = definition.Enabled.Contains(id);
                RenderScale.Value = definition.RenderScale;
            }

            Preset.Value = preset;
        }

        private bool MatchesPreset(Preset preset)
        {
            PresetDefinition definition = PresetDefinition.For(preset);
            if (definition == null)
                return false;

            return OptimizationIds.All.All(id => enabled[id].Value == definition.Enabled.Contains(id)) &&
                   Mathf.Approximately(RenderScale.Value, definition.RenderScale);
        }

        private void Change(Action change)
        {
            if (!backedUp)
                Backup();

            file.SaveOnConfigSet = false;
            try
            {
                change();
            }
            finally
            {
                file.SaveOnConfigSet = true;
            }

            try
            {
                file.Save();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Plugin.Log.LogWarning($"Settings could not be saved and will be lost on exit: {e.Message}");
            }

            Changed?.Invoke();
        }

        private void Backup()
        {
            backedUp = true;
            if (!File.Exists(file.ConfigFilePath))
                return;

            try
            {
                string folder = Path.Combine(dataFolder, "backups");
                Directory.CreateDirectory(folder);
                File.Copy(file.ConfigFilePath, Path.Combine(folder, $"lithium-{DateTime.Now:yyyyMMdd-HHmmss-fff}.cfg"), true);

                // oldest first
                string[] backups = Directory.GetFiles(folder, "lithium-*.cfg").OrderBy(f => f, StringComparer.Ordinal).ToArray();
                for (int i = 0; i < backups.Length - BackupsKept; i++)
                    File.Delete(backups[i]);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Plugin.Log.LogWarning($"Settings could not be backed up: {e.Message}");
            }
        }
    }
}
