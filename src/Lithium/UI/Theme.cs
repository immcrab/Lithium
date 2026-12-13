using System.IO;
using System.Reflection;
using UnityEngine;

namespace Lithium.UI
{
    internal sealed class Theme
    {
        public static readonly Color Ink = new Color32(0xE9, 0xEA, 0xEC, 0xFF);
        public static readonly Color Muted = new Color32(0xA3, 0xA8, 0xB0, 0xFF);
        public static readonly Color Accent = new Color32(0xE5, 0x40, 0x5E, 0xFF);
        public static readonly Color Good = new Color32(0x6C, 0xC2, 0x94, 0xFF);
        public static readonly Color Warning = new Color32(0xE3, 0xB3, 0x41, 0xFF);
        public static readonly Color Line = new Color32(0x33, 0x36, 0x3C, 0xFF);

        private static readonly Color Background = new Color32(0x16, 0x17, 0x1A, 0xFF);
        private static readonly Color Panel = new Color32(0x1F, 0x21, 0x25, 0xFF);
        private static readonly Color Control = new Color32(0x2F, 0x33, 0x39, 0xFF);
        private static readonly Color ControlHover = new Color32(0x3D, 0x41, 0x49, 0xFF);

        private readonly Font font;

        public readonly GUISkin Skin;
        public readonly Texture2D Logo;
        public readonly GUIStyle Window;
        public readonly GUIStyle Card;
        public readonly GUIStyle Title;
        public readonly GUIStyle Heading;
        public readonly GUIStyle Body;
        public readonly GUIStyle Small;
        public readonly GUIStyle Number;
        public readonly GUIStyle Button;
        public readonly GUIStyle ButtonSelected;
        public readonly GUIStyle Nav;
        public readonly GUIStyle NavSelected;
        public readonly GUIStyle SwitchOff;
        public readonly GUIStyle SwitchOn;
        public readonly GUIStyle Knob;
        public readonly GUIStyle SliderThumb;

        public Theme()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial" }, 14);
            font.hideFlags = HideFlags.HideAndDontSave;

            Logo = LoadLogo();
            Window = Box(Background, 8);
            Card = Box(Panel, 6);
            Card.padding = new RectOffset(14, 14, 12, 12);
            Card.margin = new RectOffset(0, 0, 0, 10);

            Title = Text(22, Ink, FontStyle.Bold);
            Heading = Text(15, Ink, FontStyle.Bold);
            Body = Text(14, Ink);
            Small = Text(13, Muted);
            Number = Text(24, Ink, FontStyle.Bold);

            Button = Clickable(Control, ControlHover, Ink);
            ButtonSelected = Clickable(Ink, Ink, Background);

            Nav = Text(14, Muted);
            Nav.padding = new RectOffset(18, 8, 8, 8);
            Nav.hover.textColor = ForText(Ink);
            Nav.hover.background = Rounded(Panel, 0);
            NavSelected = new GUIStyle(Nav) { fontStyle = FontStyle.Bold };
            NavSelected.normal.textColor = ForText(Ink);
            NavSelected.normal.background = Nav.hover.background;

            SwitchOff = Box(Control, 9);
            SwitchOn = Box(Accent, 9);
            Knob = Box(Ink, 7);

            SliderThumb = Box(Ink, 7);
            SliderThumb.fixedWidth = SliderThumb.fixedHeight = 14f;

            // copy, or the scrollbar shows up in other mods' windows
            Skin = Object.Instantiate(GUI.skin);
            Skin.hideFlags = HideFlags.HideAndDontSave;
            Skin.verticalScrollbar = new GUIStyle { fixedWidth = 8f, margin = new RectOffset(8, 0, 0, 0) };
            Skin.verticalScrollbarThumb = Box(ControlHover, 4);
            Skin.verticalScrollbarThumb.fixedWidth = 8f;
            Skin.verticalScrollbarUpButton = Skin.verticalScrollbarDownButton = GUIStyle.none;
        }

        public static void Fill(Rect area, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        // IMGUI text comes out too dark in linear color space
        public static Color ForText(Color color) => QualitySettings.activeColorSpace == ColorSpace.Linear ? color.gamma : color;

        private GUIStyle Text(int size, Color color, FontStyle weight = FontStyle.Normal)
        {
            var style = new GUIStyle { font = font, fontSize = size, fontStyle = weight, wordWrap = true, alignment = TextAnchor.UpperLeft };
            style.normal.textColor = ForText(color);
            return style;
        }

        private static GUIStyle Box(Color color, int radius)
        {
            var style = new GUIStyle { border = new RectOffset(radius, radius, radius, radius) };
            style.normal.background = Rounded(color, radius);
            return style;
        }

        private GUIStyle Clickable(Color normal, Color hover, Color text)
        {
            GUIStyle style = Text(14, text, FontStyle.Bold);
            style.alignment = TextAnchor.MiddleCenter;
            style.wordWrap = false;
            style.padding = new RectOffset(14, 14, 7, 8);
            style.margin = new RectOffset(0, 8, 0, 0);
            style.border = new RectOffset(5, 5, 5, 5);
            style.normal.background = Rounded(normal, 5);
            style.hover.background = style.active.background = Rounded(hover, 5);
            style.hover.textColor = style.active.textColor = ForText(text);
            return style;
        }

        private static Texture2D Rounded(Color color, int radius)
        {
            int size = radius * 2 + 2;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };

            float center = (size - 1) / 2f;
            float straight = size / 2f - radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x - center) - straight, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y - center) - straight, 0f);
                    float coverage = radius == 0 ? 1f : Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    texture.SetPixel(x, y, new Color(color.r, color.g, color.b, coverage));
                }
            }

            texture.Apply();
            return texture;
        }

        private static Texture2D LoadLogo()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Lithium.logo.png"))
            using (var bytes = new MemoryStream())
            {
                stream.CopyTo(bytes);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave };
                texture.LoadImage(bytes.ToArray());
                return texture;
            }
        }
    }
}
