using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;

using Newtonsoft.Json.Linq;

namespace FFXIVTataruHelper.Services.UI
{
    /// <summary>
    /// Custom build: how the copy over the game's dialogue box sets its text,
    /// read from %APPDATA%\TataruHelper\overlay_style.json so it can be tuned
    /// against the game while Tataru runs (checked about once a second; a
    /// change shows on the next line drawn). Sizes and margins are fractions of
    /// the box, so they follow the interface scale. Keys left out keep their
    /// defaults; a file that cannot be read leaves the last good style.
    /// </summary>
    internal sealed class DialogueOverlayStyle
    {
        public string FontFamily { get; private set; } = "Segoe UI";

        public FontWeight FontWeight { get; private set; } = FontWeights.Normal;

        /// <summary>Text size as a fraction of the box's height.</summary>
        public double TextSize { get; private set; } = 0.080;

        /// <summary>Smallest size the text may shrink to, to fit a long line.</summary>
        public double SmallestTextSize { get; private set; } = 0.060;

        /// <summary>Distance from one line to the next, as a multiple of the text size.</summary>
        public double LineSpacing { get; private set; } = 1.25;

        public Color TextColor { get; private set; } = Color.FromRgb(0x2A, 0x24, 0x1C);

        /// <summary>
        /// Whether the copy draws its own name plate. Off, the game's own name
        /// and the top of its frame show through: the frame picture is clear
        /// where the game draws the name, and the plate is what covers it.
        /// </summary>
        public bool ShowSpeaker { get; private set; } = true;

        public string SpeakerFontFamily { get; private set; } = string.Empty;

        public double SpeakerSize { get; private set; } = 0.098;

        public double MarginLeft { get; private set; } = 0.091;

        public double MarginTop { get; private set; } = 0.233;

        public double MarginRight { get; private set; } = 0.091;

        public double MarginBottom { get; private set; } = 0.207;

        public static string FilePath { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TataruHelper", "overlay_style.json");

        private static readonly object Gate = new object();
        private static DialogueOverlayStyle _current = new DialogueOverlayStyle();
        private static DateTime _checkedAt = DateTime.MinValue;
        private static DateTime _fileTime = DateTime.MinValue;

        public static DialogueOverlayStyle Current
        {
            get
            {
                lock (Gate)
                {
                    var now = DateTime.UtcNow;
                    if (now - _checkedAt < TimeSpan.FromSeconds(1))
                    {
                        return _current;
                    }

                    _checkedAt = now;
                    try
                    {
                        if (!File.Exists(FilePath))
                        {
                            return _current;
                        }

                        var written = File.GetLastWriteTimeUtc(FilePath);
                        if (written != _fileTime)
                        {
                            _current = Parse(File.ReadAllText(FilePath));
                            _fileTime = written;
                        }
                    }
                    catch (Exception)
                    {
                        // Half-written or invalid: keep the last good style.
                    }

                    return _current;
                }
            }
        }

        /// <summary>Reads a style; keys left out keep their defaults.</summary>
        public static DialogueOverlayStyle Parse(string json)
        {
            var o = JObject.Parse(json);
            var s = new DialogueOverlayStyle();
            s.FontFamily = Text(o, "fontFamily", s.FontFamily);
            s.FontWeight = Weight(Text(o, "fontWeight", "Normal"));
            s.TextSize = Number(o, "textSize", s.TextSize, 0.02, 0.3);
            s.SmallestTextSize = Number(o, "smallestTextSize", s.SmallestTextSize, 0.02, 0.3);
            s.LineSpacing = Number(o, "lineSpacing", s.LineSpacing, 0.8, 3);
            s.TextColor = Colour(Text(o, "textColor", null), s.TextColor);
            s.ShowSpeaker = Flag(o, "showSpeaker", s.ShowSpeaker);
            s.SpeakerFontFamily = Text(o, "speakerFontFamily", s.SpeakerFontFamily);
            s.SpeakerSize = Number(o, "speakerSize", s.SpeakerSize, 0.02, 0.3);
            s.MarginLeft = Number(o, "marginLeft", s.MarginLeft, 0, 0.45);
            s.MarginTop = Number(o, "marginTop", s.MarginTop, 0, 0.6);
            s.MarginRight = Number(o, "marginRight", s.MarginRight, 0, 0.45);
            s.MarginBottom = Number(o, "marginBottom", s.MarginBottom, 0, 0.6);
            return s;
        }

        private static string Text(JObject o, string key, string fallback)
        {
            var t = o[key];
            return t != null && t.Type == JTokenType.String ? ((string)t).Trim() : fallback;
        }

        private static bool Flag(JObject o, string key, bool fallback)
        {
            var t = o[key];
            return t != null && t.Type == JTokenType.Boolean ? t.Value<bool>() : fallback;
        }

        private static double Number(JObject o, string key, double fallback, double min, double max)
        {
            var t = o[key];
            if (t == null || (t.Type != JTokenType.Float && t.Type != JTokenType.Integer))
            {
                return fallback;
            }

            var v = t.Value<double>();
            return v < min ? min : v > max ? max : v;
        }

        private static FontWeight Weight(string name)
        {
            try
            {
                return (FontWeight)new FontWeightConverter().ConvertFromInvariantString(name);
            }
            catch (Exception)
            {
                return FontWeights.Normal;
            }
        }

        private static Color Colour(string text, Color fallback)
        {
            if (string.IsNullOrEmpty(text))
            {
                return fallback;
            }

            try
            {
                return (Color)ColorConverter.ConvertFromString(text);
            }
            catch (Exception)
            {
                return fallback;
            }
        }
    }
}
