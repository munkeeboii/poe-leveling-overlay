using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PoeLevelingOverlay
{
    /// <summary>Called for every key press and release. Return true to keep the key from reaching other programs.</summary>
    delegate bool KeyHandler(Keys key, bool down, bool ctrl, bool alt, bool shift);

    /// <summary>
    /// Listens for keys system-wide without taking keyboard focus away from the game.
    /// It only observes key presses; it never sends input to the game.
    /// </summary>
    static class KeyboardHook
    {
        // Held in a static field so the garbage collector cannot free it while Windows still calls it.
        static readonly Native.HookProc proc = Callback;
        static IntPtr hook = IntPtr.Zero;
        static KeyHandler handler;

        public static bool Install(KeyHandler keyHandler)
        {
            handler = keyHandler;
            hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, proc, Native.GetModuleHandle(null), 0);
            return hook != IntPtr.Zero;
        }

        public static void Uninstall()
        {
            if (hook != IntPtr.Zero)
            {
                Native.UnhookWindowsHookEx(hook);
                hook = IntPtr.Zero;
            }
        }

        static IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && handler != null)
            {
                int msg = wParam.ToInt32();
                bool down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
                bool up = msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP;
                if (down || up)
                {
                    Keys key = (Keys)Marshal.ReadInt32(lParam);
                    bool swallow = false;
                    try
                    {
                        swallow = handler(key, down, IsDown(Native.VK_CONTROL), IsDown(Native.VK_MENU), IsDown(Native.VK_SHIFT));
                    }
                    catch (Exception)
                    {
                        // A failure here must never block the player's keyboard.
                    }
                    if (swallow) return (IntPtr)1;
                }
            }
            return Native.CallNextHookEx(hook, nCode, wParam, lParam);
        }

        static bool IsDown(int vk)
        {
            return (Native.GetAsyncKeyState(vk) & 0x8000) != 0;
        }
    }

    /// <summary>One key combination, e.g. "Ctrl+Alt+M" or "Add".</summary>
    class Hotkey
    {
        public bool Ctrl;
        public bool Alt;
        public bool Shift;
        public Keys Key;

        public bool HasCtrlOrAlt { get { return Ctrl || Alt; } }

        // Ctrl and Alt must match exactly so that Ctrl+click style play never
        // triggers a plain key. Shift is only checked when asked for, so the
        // "=" key works whether or not Shift is held to make it a "+".
        public bool Matches(Keys key, bool ctrl, bool alt, bool shift)
        {
            return key == Key && ctrl == Ctrl && alt == Alt && (!Shift || shift);
        }

        public bool SameAs(Hotkey other)
        {
            return other != null && Key == other.Key && Ctrl == other.Ctrl && Alt == other.Alt && Shift == other.Shift;
        }

        /// <summary>The combination as shown to the player, e.g. "Ctrl+Alt+M" or "Numpad +".</summary>
        public override string ToString()
        {
            return Modifiers() + DisplayName(Key);
        }

        /// <summary>The combination as stored in config.ini, e.g. "Ctrl+Alt+M" or "Add".</summary>
        public string ToConfigString()
        {
            return Modifiers() + Key.ToString();
        }

        string Modifiers()
        {
            return (Ctrl ? "Ctrl+" : "") + (Alt ? "Alt+" : "") + (Shift ? "Shift+" : "");
        }

        static string DisplayName(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9) return ((int)(key - Keys.D0)).ToString();
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9) return "Numpad " + (int)(key - Keys.NumPad0);

            switch (key)
            {
                case Keys.Add: return "Numpad +";
                case Keys.Subtract: return "Numpad -";
                case Keys.Multiply: return "Numpad *";
                case Keys.Divide: return "Numpad /";
                case Keys.Decimal: return "Numpad .";
                case Keys.Oemplus: return "+ / = key";
                case Keys.OemMinus: return "- key";
                case Keys.Prior: return "PageUp";
                case Keys.Next: return "PageDown";
                case Keys.Return: return "Enter";
                case Keys.Capital: return "CapsLock";
                case Keys.Back: return "Backspace";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.OemQuestion: return "/";
                case Keys.OemSemicolon: return ";";
                case Keys.OemQuotes: return "'";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
                case Keys.OemPipe: return "\\";
                case Keys.Oemtilde: return "`";
                default: return key.ToString();
            }
        }

        public static bool IsModifier(Keys key)
        {
            switch (key)
            {
                case Keys.ShiftKey:
                case Keys.LShiftKey:
                case Keys.RShiftKey:
                case Keys.ControlKey:
                case Keys.LControlKey:
                case Keys.RControlKey:
                case Keys.Menu:
                case Keys.LMenu:
                case Keys.RMenu:
                case Keys.LWin:
                case Keys.RWin:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Keys whose printed symbol changes with Shift ("=" becomes "+", "1" becomes "!").
        /// For these, Shift is not recorded, so pressing either symbol binds the same key.
        /// </summary>
        public static bool IsSymbolKey(Keys key)
        {
            return (key >= Keys.D0 && key <= Keys.D9) || (key >= Keys.OemSemicolon && key <= Keys.Oem102);
        }

        /// <summary>Parses a comma separated list such as "Add, Oemplus". Unreadable entries are skipped.</summary>
        public static List<Hotkey> ParseList(string text)
        {
            List<Hotkey> list = new List<Hotkey>();
            if (text == null) return list;

            foreach (string part in text.Split(','))
            {
                Hotkey hk = ParseOne(part.Trim());
                if (hk != null) list.Add(hk);
            }
            return list;
        }

        static Hotkey ParseOne(string text)
        {
            if (text.Length == 0) return null;

            Hotkey hk = new Hotkey();
            bool haveKey = false;

            foreach (string rawPiece in text.Split('+'))
            {
                string piece = rawPiece.Trim();
                if (piece.Length == 0) continue;

                switch (piece.ToLowerInvariant())
                {
                    case "ctrl":
                    case "control": hk.Ctrl = true; continue;
                    case "alt": hk.Alt = true; continue;
                    case "shift": hk.Shift = true; continue;
                }

                Keys key;
                if (!TryParseKey(piece, out key)) return null;
                hk.Key = key;
                haveKey = true;
            }

            return haveKey ? hk : null;
        }

        static bool TryParseKey(string name, out Keys key)
        {
            switch (name.ToLowerInvariant())
            {
                case "plus":
                case "equals":
                case "=": key = Keys.Oemplus; return true;
                case "minus":
                case "-": key = Keys.OemMinus; return true;
                case "numplus":
                case "numpadplus": key = Keys.Add; return true;
                case "numminus":
                case "numpadminus": key = Keys.Subtract; return true;
            }

            // A bare digit means the number row key, not the mouse-button value Enum.Parse would give.
            if (name.Length == 1 && name[0] >= '0' && name[0] <= '9')
            {
                key = Keys.D0 + (name[0] - '0');
                return true;
            }

            int ignored;
            if (int.TryParse(name, out ignored))
            {
                key = Keys.None;
                return false;
            }

            return Enum.TryParse<Keys>(name, true, out key) && key != Keys.None;
        }
    }
}
