using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Lithium.Core
{
    public sealed class SettingsSnapshot
    {
        public const float MinRenderScale = 0.5f;
        public const float MaxRenderScale = 0.95f;
        public const int MinIdleFps = 15;
        public const int MaxIdleFps = 60;

        public Preset Preset;
        public float RenderScale;
        public int IdleFps;
        public readonly Dictionary<string, bool> Enabled = new Dictionary<string, bool>();
    }

    // Nothing is applied unless the whole text parses.
    public static class SettingsText
    {
        private const string Header = "# Lithium settings v1";

        public static string Write(SettingsSnapshot settings)
        {
            var text = new StringBuilder();
            text.AppendLine(Header);
            text.AppendLine("Preset=" + settings.Preset);
            text.AppendLine("RenderScaleValue=" + settings.RenderScale.ToString("0.00", CultureInfo.InvariantCulture));
            text.AppendLine("IdleFps=" + settings.IdleFps.ToString(CultureInfo.InvariantCulture));
            foreach (string id in OptimizationIds.All)
                text.AppendLine(id + "=" + (settings.Enabled[id] ? "on" : "off"));
            return text.ToString();
        }

        public static bool TryRead(string text, out SettingsSnapshot settings, out string error)
        {
            settings = null;
            string[] lines = (text ?? "").Split('\n');
            if (lines[0].Trim() != Header)
            {
                error = "That is not a Lithium settings export.";
                return false;
            }

            var values = new Dictionary<string, string>();
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#')
                    continue;

                int split = line.IndexOf('=');
                if (split <= 0)
                {
                    error = $"Line {i + 1} is not a setting.";
                    return false;
                }

                string key = line.Substring(0, split).Trim();
                if (values.ContainsKey(key))
                {
                    error = $"'{key}' appears twice.";
                    return false;
                }

                values[key] = line.Substring(split + 1).Trim();
            }

            var result = new SettingsSnapshot();
            if (!values.TryGetValue("Preset", out string presetText) ||
                !Enum.TryParse(presetText, out result.Preset) || !Enum.IsDefined(typeof(Preset), result.Preset))
            {
                error = "The preset is missing or unknown.";
                return false;
            }

            if (!values.TryGetValue("RenderScaleValue", out string scaleText) ||
                !float.TryParse(scaleText, NumberStyles.Float, CultureInfo.InvariantCulture, out result.RenderScale) ||
                !(result.RenderScale >= SettingsSnapshot.MinRenderScale && result.RenderScale <= SettingsSnapshot.MaxRenderScale))
            {
                error = "The render scale is missing or out of range.";
                return false;
            }

            if (!values.TryGetValue("IdleFps", out string idleText) ||
                !int.TryParse(idleText, NumberStyles.Integer, CultureInfo.InvariantCulture, out result.IdleFps) ||
                result.IdleFps < SettingsSnapshot.MinIdleFps || result.IdleFps > SettingsSnapshot.MaxIdleFps)
            {
                error = "The idle frame rate is missing or out of range.";
                return false;
            }

            foreach (string id in OptimizationIds.All)
            {
                if (!values.TryGetValue(id, out string state) || (state != "on" && state != "off"))
                {
                    error = $"'{id}' is missing or is not on/off.";
                    return false;
                }

                result.Enabled[id] = state == "on";
            }

            settings = result;
            error = null;
            return true;
        }
    }
}
