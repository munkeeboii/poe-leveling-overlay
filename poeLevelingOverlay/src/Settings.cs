using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PoeLevelingOverlay
{
    class Binding
    {
        public OverlayAction Action;
        public Hotkey Hotkey;
    }

    /// <summary>One thing a hotkey can do: its name in config.ini, its default keys and its label in the hotkey editor.</summary>
    class ActionInfo
    {
        public readonly OverlayAction Action;
        public readonly string IniName;
        public readonly string DefaultKeys;
        public readonly string Label;

        public ActionInfo(OverlayAction action, string iniName, string defaultKeys, string label)
        {
            Action = action;
            IniName = iniName;
            DefaultKeys = defaultKeys;
            Label = label;
        }
    }

    static class Ini
    {
        /// <summary>Reads "key=value" lines. Comments (; or #) and [section] headers are skipped.</summary>
        public static Dictionary<string, string> Read(string path)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path)) return map;

            try
            {
                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            return map;
        }

        public static int GetInt(Dictionary<string, string> map, string key, int fallback, int min, int max)
        {
            string s;
            int v;
            if (map.TryGetValue(key, out s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                return Math.Max(min, Math.Min(max, v));
            return fallback;
        }

        public static float GetFloat(Dictionary<string, string> map, string key, float fallback, float min, float max)
        {
            string s;
            float v;
            if (map.TryGetValue(key, out s) && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                return Math.Max(min, Math.Min(max, v));
            return fallback;
        }

        public static bool GetBool(Dictionary<string, string> map, string key, bool fallback)
        {
            string s;
            if (!map.TryGetValue(key, out s)) return fallback;
            s = s.ToLowerInvariant();
            if (s == "1" || s == "true" || s == "yes" || s == "on") return true;
            if (s == "0" || s == "false" || s == "no" || s == "off") return false;
            return fallback;
        }

        public static string GetString(Dictionary<string, string> map, string key, string fallback)
        {
            string s;
            return map.TryGetValue(key, out s) ? s : fallback;
        }
    }

    /// <summary>
    /// Settings from config.ini. Appearance and behaviour are edited by hand;
    /// hotkeys can also be changed from the overlay's cog, which rewrites only the hotkey lines.
    /// </summary>
    class Config
    {
        public static readonly ActionInfo[] Actions =
        {
            new ActionInfo(OverlayAction.Next, "Next", "Add, Oemplus", "Cross off step / next"),
            new ActionInfo(OverlayAction.Back, "Back", "Subtract, OemMinus", "Back one step"),
            new ActionInfo(OverlayAction.Move, "Move", "Ctrl+Alt+M", "Move overlay (unlock / lock)"),
            new ActionInfo(OverlayAction.OpacityUp, "OpacityUp", "Ctrl+Alt+Up", "More opaque"),
            new ActionInfo(OverlayAction.OpacityDown, "OpacityDown", "Ctrl+Alt+Down", "More transparent"),
            new ActionInfo(OverlayAction.NextAct, "NextAct", "Ctrl+Alt+Right", "Next act"),
            new ActionInfo(OverlayAction.PrevAct, "PrevAct", "Ctrl+Alt+Left", "Previous act"),
            new ActionInfo(OverlayAction.Hide, "Hide", "Ctrl+Alt+H", "Hide / show overlay"),
        };

        public const string DefaultFont = "Segoe UI";
        public const int MinWidth = 200, MaxWidth = 3000;
        public const int MinFontSize = 6, MaxFontSize = 48;
        public const int MinRows = 1, MaxRows = 40;

        public int Width;
        public string FontName;
        public float FontSize;
        public int VisibleLines;
        public int DoneLinesShown;
        public int BackgroundOpacity;
        public bool HotkeysOnlyInGame;
        public bool HideWhenGameNotFocused;
        public string GameWindowTitle;

        /// <summary>The keys for each action, in the order shown in the hotkey editor.</summary>
        public readonly Dictionary<OverlayAction, List<Hotkey>> HotkeysByAction = new Dictionary<OverlayAction, List<Hotkey>>();

        /// <summary>The same keys as a flat list, which is what the keyboard listener scans.</summary>
        public readonly List<Binding> Bindings = new List<Binding>();

        const string DefaultText =
@"; PoE Leveling Overlay - settings
; Font, text size, width, rows shown and hotkeys are easiest to change from the cog on the overlay.
; For everything else: close the overlay (tray icon > Exit), edit, then start it again.

[Appearance]
; Width of the panel in pixels (scaled with your Windows display scaling).
Width=520
; Name of an installed font.
Font=Segoe UI
; Text size in points.
FontSize=11
; How many guide steps are shown at once.
VisibleLines=7
; How many already crossed-off steps stay visible above the current one.
DoneLinesShown=2
; Darkness of the panel behind the text, 0 (no panel) to 100 (solid).
BackgroundOpacity=80

[Behaviour]
; 1 = keys without Ctrl/Alt (the + and - keys) only work while Path of Exile
;     is the active window, so typing in other programs never moves the guide.
; 0 = they work everywhere.
HotkeysOnlyInGame=1
; 1 = the overlay disappears whenever Path of Exile is not the active window.
HideWhenGameNotFocused=0
; Part of the game's window title, used to recognise the game.
GameWindowTitle=Path of Exile

[Hotkeys]
; Several keys can be given, separated by commas. Combine with Ctrl+ Alt+ Shift+.
; Use None for no key.
; Key names: letters, D0-D9 (number row), F1-F24, Up, Down, Left, Right, PageUp, PageDown,
;   Home, End, Insert, Delete, Space, Tab, NumPad0-NumPad9,
;   Add (numpad +), Subtract (numpad -), Oemplus (the =/+ key), OemMinus (the -/_ key).
; Keys without Ctrl/Alt are still passed on to the game. Ctrl/Alt combinations are not.

; Cross off the highlighted step and move to the next one.
Next=Add, Oemplus
; Go back one step.
Back=Subtract, OemMinus
; Unlock the overlay so it can be dragged with the mouse; press again to lock it.
Move=Ctrl+Alt+M
OpacityUp=Ctrl+Alt+Up
OpacityDown=Ctrl+Alt+Down
NextAct=Ctrl+Alt+Right
PrevAct=Ctrl+Alt+Left
; Hide or show the overlay.
Hide=Ctrl+Alt+H
";

        public static Config Load(string path)
        {
            if (!File.Exists(path))
            {
                try { File.WriteAllText(path, DefaultText, Encoding.UTF8); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            Dictionary<string, string> map = Ini.Read(path);
            Config c = new Config();
            c.Width = Ini.GetInt(map, "Width", 520, MinWidth, MaxWidth);
            c.FontName = Ini.GetString(map, "Font", DefaultFont);
            c.FontSize = Ini.GetFloat(map, "FontSize", 11f, MinFontSize, MaxFontSize);
            c.VisibleLines = Ini.GetInt(map, "VisibleLines", 7, MinRows, MaxRows);
            c.DoneLinesShown = Ini.GetInt(map, "DoneLinesShown", 2, 0, c.VisibleLines - 1);
            c.BackgroundOpacity = Ini.GetInt(map, "BackgroundOpacity", 80, 0, 100);
            c.HotkeysOnlyInGame = Ini.GetBool(map, "HotkeysOnlyInGame", true);
            c.HideWhenGameNotFocused = Ini.GetBool(map, "HideWhenGameNotFocused", false);
            c.GameWindowTitle = Ini.GetString(map, "GameWindowTitle", "Path of Exile");

            foreach (ActionInfo info in Actions)
            {
                string raw = Ini.GetString(map, info.IniName, info.DefaultKeys);
                List<Hotkey> keys = Hotkey.ParseList(raw);

                // "None" means the player deliberately removed the key. Anything else that
                // cannot be read is a typo, which should not leave the action with no key.
                bool deliberatelyEmpty = string.Equals(raw.Trim(), "None", StringComparison.OrdinalIgnoreCase);
                if (keys.Count == 0 && !deliberatelyEmpty) keys = Hotkey.ParseList(info.DefaultKeys);

                c.HotkeysByAction[info.Action] = keys;
            }
            c.RebuildBindings();
            return c;
        }

        void RebuildBindings()
        {
            Bindings.Clear();
            foreach (ActionInfo info in Actions)
            {
                foreach (Hotkey hk in HotkeysByAction[info.Action])
                {
                    Binding b = new Binding();
                    b.Action = info.Action;
                    b.Hotkey = hk;
                    Bindings.Add(b);
                }
            }
        }

        /// <summary>The keys bound to an action, as shown to the player.</summary>
        public string Describe(OverlayAction action)
        {
            List<string> names = new List<string>();
            foreach (Hotkey hk in HotkeysByAction[action]) names.Add(hk.ToString());
            return names.Count == 0 ? "(no key set)" : string.Join("  or  ", names.ToArray());
        }

        /// <summary>
        /// Puts a key into one of an action's boxes in the hotkey editor, or clears the box when hotkey is null.
        /// A combination can only do one thing, so it is taken away from wherever else it was used.
        /// </summary>
        public void SetSlot(OverlayAction action, int slot, Hotkey hotkey)
        {
            List<Hotkey> list = HotkeysByAction[action];

            if (hotkey == null)
            {
                if (slot < list.Count) list.RemoveAt(slot);
            }
            else
            {
                Hotkey replaced = slot < list.Count ? list[slot] : null;
                foreach (List<Hotkey> other in HotkeysByAction.Values)
                {
                    other.RemoveAll(delegate(Hotkey h) { return h != replaced && h.SameAs(hotkey); });
                }

                int index = replaced != null ? list.IndexOf(replaced) : -1;
                if (index >= 0) list[index] = hotkey;
                else list.Add(hotkey);
            }

            RebuildBindings();
        }

        public void ResetHotkeys()
        {
            foreach (ActionInfo info in Actions)
            {
                HotkeysByAction[info.Action] = Hotkey.ParseList(info.DefaultKeys);
            }
            RebuildBindings();
        }

        /// <summary>
        /// Writes the settings that can be changed from the cog back to config.ini.
        /// Only those lines are replaced; comments and every other setting stay as they are.
        /// </summary>
        public void Save(string path)
        {
            try
            {
                List<string> lines = new List<string>(File.Exists(path)
                    ? File.ReadAllLines(path, Encoding.UTF8)
                    : DefaultText.Replace("\r", "").Split('\n'));

                SetLine(lines, "Width", Width.ToString(CultureInfo.InvariantCulture));
                SetLine(lines, "Font", FontName);
                SetLine(lines, "FontSize", FontSize.ToString("0.##", CultureInfo.InvariantCulture));
                SetLine(lines, "VisibleLines", VisibleLines.ToString(CultureInfo.InvariantCulture));

                foreach (ActionInfo info in Actions)
                {
                    List<string> names = new List<string>();
                    foreach (Hotkey hk in HotkeysByAction[info.Action]) names.Add(hk.ToConfigString());
                    SetLine(lines, info.IniName, names.Count == 0 ? "None" : string.Join(", ", names.ToArray()));
                }

                File.WriteAllLines(path, lines.ToArray(), Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // Replaces the "key=..." line if there is one, otherwise adds it at the end.
        static void SetLine(List<string> lines, string key, string value)
        {
            int at = lines.FindIndex(delegate(string existing)
            {
                string t = existing.Trim();
                int eq = t.IndexOf('=');
                return eq > 0 && t[0] != ';' && t[0] != '#'
                    && string.Equals(t.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase);
            });

            if (at >= 0) lines[at] = key + "=" + value;
            else lines.Add(key + "=" + value);
        }
    }

    /// <summary>Where the player is in the guide and where the overlay sits. Saved automatically to state.ini.</summary>
    class State
    {
        public int Act;          // zero-based index into the guide's acts
        public int[] Progress;   // per act: how many steps are crossed off
        public int X = 20;
        public int Y = 140;
        public int Opacity = 85; // 15..100
        public bool TutorialDone;

        public static State Load(string path, List<Act> acts)
        {
            State s = new State();
            s.Progress = new int[acts.Count];

            Dictionary<string, string> map = Ini.Read(path);
            s.Act = Ini.GetInt(map, "Act", 1, 1, acts.Count) - 1;
            s.X = Ini.GetInt(map, "X", s.X, -100000, 100000);
            s.Y = Ini.GetInt(map, "Y", s.Y, -100000, 100000);
            s.Opacity = Ini.GetInt(map, "Opacity", s.Opacity, 15, 100);
            s.TutorialDone = Ini.GetBool(map, "TutorialDone", false);

            string[] parts = Ini.GetString(map, "Progress", "").Split(',');
            for (int i = 0; i < acts.Count && i < parts.Length; i++)
            {
                int v;
                if (int.TryParse(parts[i].Trim(), out v))
                    s.Progress[i] = Math.Max(0, Math.Min(acts[i].Steps.Count, v));
            }
            return s;
        }

        public void Save(string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("; Written automatically by PoE Leveling Overlay.");
            sb.AppendLine("Act=" + (Act + 1).ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("Progress=" + string.Join(",", Array.ConvertAll(Progress,
                delegate(int p) { return p.ToString(CultureInfo.InvariantCulture); })));
            sb.AppendLine("X=" + X.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("Y=" + Y.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("Opacity=" + Opacity.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("TutorialDone=" + (TutorialDone ? "1" : "0"));

            try { File.WriteAllText(path, sb.ToString(), Encoding.UTF8); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
