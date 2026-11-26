using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PoeLevelingOverlay
{
    enum OverlayAction { Next, Back, Move, OpacityUp, OpacityDown, NextAct, PrevAct, Hide }

    /// <summary>A part of the panel the tour can draw a ring around.</summary>
    enum Part { None, Whole, Header, Current, Done, Cog }

    delegate void ActionHandler(OverlayAction action);
    delegate void KeyCaptureHandler(Keys key, bool ctrl, bool alt, bool shift);

    /// <summary>
    /// The on-screen panel. It is a click-through, always-on-top window that never
    /// takes keyboard focus, so the game keeps receiving all input.
    /// </summary>
    class OverlayForm : LayeredForm
    {
        const int MinOpacity = 15;
        const int OpacityStep = 10;
        const int DefaultX = 20;
        const int DefaultY = 140;

        static readonly Color ColGold = Color.FromArgb(240, 208, 144);
        static readonly Color ColDim = Color.FromArgb(165, 165, 170);
        static readonly Color ColDone = Color.FromArgb(125, 125, 130);
        static readonly Color ColMove = Color.FromArgb(111, 195, 255);
        static readonly Color ColRing = Color.FromArgb(255, 86, 86);

        readonly List<Act> acts;
        readonly Config cfg;
        readonly State state;
        readonly string statePath;
        readonly string configPath;

        readonly float scale;
        readonly StringFormat fmt;
        Font fontRegular;
        Font fontItalic;
        Font fontHeader;

        readonly HashSet<int> heldKeys = new HashSet<int>();
        readonly Timer timer = new Timer();
        readonly Timer pulseTimer = new Timer();

        CogForm cog;
        SettingsDialog settingsDialog;
        TutorialForm tutorial;

        bool moveMode;
        bool userHidden;
        bool autoHidden;
        bool dragging;
        Point dragOffset;

        // While the tour runs the panel shows demo progress; the real progress waits here.
        bool tutorialActive;
        int savedAct;
        int[] savedProgress;

        Part highlight = Part.None;
        double pulsePhase;

        class Token
        {
            public string Text;
            public bool Space;      // followed by a space, so a line may break after it
            public Seg Kind;
            public bool Optional;
            public float Width;
            public float X;
            public int Row;
        }

        public OverlayForm(List<Act> acts, Config cfg, State state, string statePath, string configPath) : base(true)
        {
            this.acts = acts;
            this.cfg = cfg;
            this.state = state;
            this.statePath = statePath;
            this.configPath = configPath;

            Text = "PoE Leveling Overlay";

            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                scale = g.DpiX / 96f;
            }

            BuildFonts();

            fmt = new StringFormat(StringFormat.GenericTypographic);
            fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;

            Location = OnScreenOrDefault(new Point(state.X, state.Y));
            Size = new Size(PanelWidth, 100);

            timer.Interval = 1000;
            timer.Tick += delegate { OnTimer(); };

            pulseTimer.Interval = 70;
            pulseTimer.Tick += delegate
            {
                pulsePhase += 0.38;
                Render();
            };
        }

        // ------------------------------------------------------------------ state for the tray menu and helper windows

        public int CurrentAct { get { return tutorialActive ? savedAct : state.Act; } }
        public bool MoveMode { get { return moveMode; } }
        public bool Hidden { get { return userHidden; } }
        public int OpacityPercent { get { return state.Opacity; } }
        public float UiScale { get { return scale; } }
        public bool HookInstalled { get; private set; }

        /// <summary>Raised after any hotkey action has been carried out.</summary>
        public event ActionHandler ActionPerformed;

        /// <summary>While set, the next key press goes here instead of triggering a hotkey. Used by the hotkey editor.</summary>
        public KeyCaptureHandler KeyCapture;

        public int StepsDone(int act)
        {
            int[] progress = tutorialActive ? savedProgress : state.Progress;
            return Math.Min(progress[act], acts[act].Steps.Count);
        }

        // ------------------------------------------------------------------ window setup

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            HookInstalled = KeyboardHook.Install(OnKey);
            timer.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Render();

            cog = new CogForm();
            cog.Clicked += delegate { ShowSettings(); };
            cog.Show(this);
            SyncCog();

            if (!state.TutorialDone) BeginInvoke((MethodInvoker)StartTutorial);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            pulseTimer.Stop();
            KeyboardHook.Uninstall();
            if (tutorialActive) RestoreRealProgress();
            state.Save(statePath);
            base.OnFormClosed(e);
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            SyncCog();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            SyncCog();
        }

        int PanelWidth { get { return (int)Math.Round(cfg.Width * scale); } }

        /// <summary>Picks up a changed font, text size, width or row count from the settings window.</summary>
        public void ApplyAppearance()
        {
            BuildFonts();
            Render();
        }

        void BuildFonts()
        {
            float px = cfg.FontSize * 96f / 72f * scale;
            Font regular = MakeFont(cfg.FontName, px, FontStyle.Regular);
            Font italic = MakeFont(cfg.FontName, px, FontStyle.Italic);
            Font header = MakeFont(cfg.FontName, px * 0.82f, FontStyle.Bold);

            if (fontRegular != null) fontRegular.Dispose();
            if (fontItalic != null) fontItalic.Dispose();
            if (fontHeader != null) fontHeader.Dispose();

            fontRegular = regular;
            fontItalic = italic;
            fontHeader = header;
        }

        // Not every font has an italic or bold version, and the configured font may not be
        // installed at all; fall back rather than fail.
        static Font MakeFont(string name, float px, FontStyle wanted)
        {
            try
            {
                using (FontFamily family = new FontFamily(name))
                {
                    FontStyle style = wanted;
                    if (!family.IsStyleAvailable(style))
                    {
                        foreach (FontStyle candidate in new FontStyle[] { FontStyle.Regular, FontStyle.Bold, FontStyle.Italic, FontStyle.Bold | FontStyle.Italic })
                        {
                            if (family.IsStyleAvailable(candidate)) { style = candidate; break; }
                        }
                    }
                    return new Font(family, px, style, GraphicsUnit.Pixel);
                }
            }
            catch (ArgumentException)
            {
                return new Font(Config.DefaultFont, px, wanted, GraphicsUnit.Pixel);
            }
        }

        int Px(float logical) { return (int)Math.Round(logical * scale); }

        /// <summary>Where the cog sits, relative to the panel's top-left corner.</summary>
        Rectangle CogRect()
        {
            int size = Px(18);
            return new Rectangle(PanelWidth - Px(10) - size + Px(2), Px(10) - Px(3), size, size);
        }

        void SyncCog()
        {
            if (cog == null || cog.IsDisposed) return;

            if (Visible)
            {
                Rectangle r = CogRect();
                r.Offset(Left, Top);
                cog.Place(r, state.Opacity);
            }
            if (cog.Visible != Visible) cog.Visible = Visible;
        }

        static Point OnScreenOrDefault(Point p)
        {
            Rectangle probe = new Rectangle(p.X, p.Y, 60, 30);
            foreach (Screen s in Screen.AllScreens)
            {
                if (s.Bounds.IntersectsWith(probe)) return p;
            }
            Rectangle primary = Screen.PrimaryScreen.Bounds;
            return new Point(primary.X + DefaultX, primary.Y + DefaultY);
        }

        // ------------------------------------------------------------------ hotkeys

        bool OnKey(Keys key, bool down, bool ctrl, bool alt, bool shift)
        {
            int vk = (int)key;
            if (!down)
            {
                heldKeys.Remove(vk);
                return false;
            }

            // The hotkey editor is waiting for the player to press the key they want.
            KeyCaptureHandler capture = KeyCapture;
            if (capture != null)
            {
                if (Hotkey.IsModifier(key)) return false;
                BeginInvoke((MethodInvoker)delegate { capture(key, ctrl, alt, shift); });
                return true;
            }

            foreach (Binding b in cfg.Bindings)
            {
                if (!b.Hotkey.Matches(key, ctrl, alt, shift)) continue;

                bool combo = b.Hotkey.HasCtrlOrAlt;
                bool inGame = combo || Native.IsGameFocused(cfg.GameWindowTitle);

                // The tour is usually taken on the desktop, so it lifts the in-game-only rule.
                if (!combo && !inGame && cfg.HotkeysOnlyInGame && !tutorialActive) return false;

                // Holding a key down repeats it; only opacity should respond to that.
                bool repeat = !heldKeys.Add(vk);
                OverlayAction action = b.Action;
                if (!repeat || action == OverlayAction.OpacityUp || action == OverlayAction.OpacityDown)
                {
                    BeginInvoke((MethodInvoker)delegate { Perform(action); });
                }

                // Ctrl/Alt combinations belong to the overlay; plain keys still reach the game.
                // During the tour, plain keys are kept out of whatever desktop program has focus.
                return combo || (tutorialActive && !inGame);
            }
            return false;
        }

        public void Perform(OverlayAction action)
        {
            switch (action)
            {
                case OverlayAction.Next: NextStep(); break;
                case OverlayAction.Back: PreviousStep(); break;
                case OverlayAction.Move: ToggleMoveMode(); break;
                case OverlayAction.OpacityUp: SetOpacity(state.Opacity + OpacityStep); break;
                case OverlayAction.OpacityDown: SetOpacity(state.Opacity - OpacityStep); break;
                case OverlayAction.NextAct: SetAct(state.Act + 1); break;
                case OverlayAction.PrevAct: SetAct(state.Act - 1); break;
                case OverlayAction.Hide: ToggleHidden(); break;
            }

            if (ActionPerformed != null) ActionPerformed(action);
        }

        public void ShowSettings()
        {
            if (settingsDialog != null)
            {
                settingsDialog.Activate();
                return;
            }

            settingsDialog = new SettingsDialog(this, cfg, configPath);
            settingsDialog.FormClosed += delegate { settingsDialog = null; };
            settingsDialog.Location = Placement.Beside(Bounds, settingsDialog.Size, Px(12));
            settingsDialog.Show(this);
            settingsDialog.Activate();
        }

        /// <summary>Redraws the panel after something it displays (such as a key name) has changed.</summary>
        public void RefreshPanel()
        {
            Render();
        }

        // ------------------------------------------------------------------ guide navigation

        void NextStep()
        {
            int count = acts[state.Act].Steps.Count;
            if (state.Progress[state.Act] < count) state.Progress[state.Act]++;

            // Finishing an act's last step carries straight on into the next act.
            if (state.Progress[state.Act] >= count && state.Act < acts.Count - 1) state.Act++;
            Changed();
        }

        void PreviousStep()
        {
            if (state.Progress[state.Act] > 0)
            {
                state.Progress[state.Act]--;
            }
            else if (state.Act > 0)
            {
                // At the top of an act, step back onto the last line of the act before it.
                state.Act--;
                int count = acts[state.Act].Steps.Count;
                if (state.Progress[state.Act] >= count) state.Progress[state.Act] = count - 1;
            }
            Changed();
        }

        public void SetAct(int act)
        {
            act = Math.Max(0, Math.Min(acts.Count - 1, act));
            if (act == state.Act) return;
            state.Act = act;
            Changed();
        }

        public void ResetCurrentAct()
        {
            state.Progress[state.Act] = 0;
            Changed();
        }

        public void ResetAll()
        {
            for (int i = 0; i < state.Progress.Length; i++) state.Progress[i] = 0;
            state.Act = 0;
            Changed();
        }

        public void SetOpacity(int percent)
        {
            percent = Math.Max(MinOpacity, Math.Min(100, percent));
            if (percent == state.Opacity) return;
            state.Opacity = percent;
            Changed();
        }

        void Changed()
        {
            SaveState();
            Render();
        }

        void SaveState()
        {
            // The tour's demo progress must never overwrite the player's real progress on disk.
            if (!tutorialActive) state.Save(statePath);
        }

        // ------------------------------------------------------------------ the guided tour

        public void StartTutorial()
        {
            if (tutorial != null || IsDisposed) return;

            ShowDemoProgress();
            userHidden = false;
            ApplyVisibility();
            Render();

            tutorial = new TutorialForm(this, cfg);
            tutorial.FormClosed += delegate
            {
                tutorial = null;
                EndTutorial();
            };
            tutorial.Show(this);
        }

        // Sets the real progress aside and shows a fixed demo: Act 1 with two steps
        // already crossed off, so every part of the panel has something to show.
        void ShowDemoProgress()
        {
            savedAct = state.Act;
            savedProgress = (int[])state.Progress.Clone();
            tutorialActive = true;

            state.Act = 0;
            for (int i = 0; i < state.Progress.Length; i++) state.Progress[i] = 0;
            state.Progress[0] = Math.Max(0, Math.Min(2, acts[0].Steps.Count - 1));
        }

        void EndTutorial()
        {
            if (!tutorialActive) return;

            RestoreRealProgress();
            SetHighlight(Part.None);
            if (moveMode) ToggleMoveMode();

            state.TutorialDone = true;
            state.X = Left;
            state.Y = Top;
            SaveState();
            ApplyVisibility();
            Render();
        }

        void RestoreRealProgress()
        {
            state.Act = savedAct;
            Array.Copy(savedProgress, state.Progress, savedProgress.Length);
            tutorialActive = false;
        }

        /// <summary>Draws a pulsing ring around one part of the panel, or removes it.</summary>
        public void SetHighlight(Part part)
        {
            highlight = part;
            if (part == Part.None) pulseTimer.Stop();
            else pulseTimer.Start();
            Render();
        }

        // ------------------------------------------------------------------ moving and hiding

        public void ToggleMoveMode()
        {
            moveMode = !moveMode;
            dragging = false;
            Capture = false;

            ClickThrough = !moveMode;
            Cursor = moveMode ? Cursors.SizeAll : Cursors.Default;
            if (moveMode) userHidden = false;
            else SavePosition();

            ApplyVisibility();
            Render();
        }

        public void ToggleHidden()
        {
            userHidden = !userHidden;
            ApplyVisibility();
        }

        public void ResetPosition()
        {
            Rectangle primary = Screen.PrimaryScreen.Bounds;
            Location = new Point(primary.X + DefaultX, primary.Y + DefaultY);
            SavePosition();
            Render();
        }

        void SavePosition()
        {
            state.X = Left;
            state.Y = Top;
            SaveState();
        }

        void ApplyVisibility()
        {
            bool want = !userHidden && (moveMode || tutorialActive || !autoHidden);
            if (Visible == want) return;
            Visible = want;
            if (want) Render();
        }

        void OnTimer()
        {
            if (cfg.HideWhenGameNotFocused)
            {
                autoHidden = !Native.IsGameFocused(cfg.GameWindowTitle);
                ApplyVisibility();
            }

            // The game can push itself above other windows; put the overlay back on top.
            if (Visible && IsHandleCreated)
            {
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!moveMode || e.Button != MouseButtons.Left) return;
            dragging = true;
            dragOffset = e.Location;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragging) return;
            Point cursor = Cursor.Position;
            Location = new Point(cursor.X - dragOffset.X, cursor.Y - dragOffset.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!dragging) return;
            dragging = false;
            Capture = false;
            SavePosition();
        }

        // ------------------------------------------------------------------ drawing

        void Render()
        {
            if (!IsHandleCreated || IsDisposed) return;
            using (Bitmap bmp = RenderBitmap())
            {
                SetBitmap(bmp, state.Opacity);
            }
            SyncCog();
        }

        /// <summary>Draws the panel into a bitmap with per-pixel transparency.</summary>
        public Bitmap RenderBitmap()
        {
            int w = PanelWidth;
            int h;

            // First pass only measures, to learn how tall the wrapped text is.
            using (Bitmap scratch = new Bitmap(1, 1, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(scratch))
            {
                Prepare(g);
                h = PaintPanel(g, w, 0, false);
            }

            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                Prepare(g);
                g.Clear(Color.Transparent);
                PaintPanel(g, w, h, true);
            }
            return bmp;
        }

        static void Prepare(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // ClearType cannot be used on a transparent surface; greyscale anti-aliasing can.
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }

        /// <summary>Lays out the header and the visible steps. Returns the height needed; draws only when asked.</summary>
        int PaintPanel(Graphics g, int w, int h, bool draw)
        {
            Act act = acts[state.Act];
            int count = act.Steps.Count;
            int done = Math.Min(state.Progress[state.Act], count);

            float pad = (float)Math.Round(10f * scale);
            float stepGap = (float)Math.Round(5f * scale);
            float lineH = (float)Math.Ceiling(fontRegular.GetHeight(g));
            float headerH = (float)Math.Ceiling(fontHeader.GetHeight(g));
            float spaceW = Measure(g, " ", fontRegular);

            // Where each part ended up, so the tour can ring it.
            RectangleF headerArea = RectangleF.Empty;
            RectangleF currentArea = RectangleF.Empty;
            RectangleF doneArea = RectangleF.Empty;

            if (draw) DrawBackground(g, w, h);

            float y = pad;

            string title = act.Name.ToUpperInvariant();
            string sub = done >= count ? "complete" : "step " + (done + 1) + " of " + count;
            float titleW = Measure(g, title, fontHeader);
            if (draw)
            {
                DrawText(g, title, fontHeader, ColGold, pad, y);
                DrawText(g, sub, fontHeader, ColDim, pad + titleW + 8f * scale, y);
            }
            headerArea = new RectangleF(pad * 0.4f, y - 4f * scale,
                titleW + 8f * scale + Measure(g, sub, fontHeader) + pad * 1.2f, headerH + 7f * scale);
            y += headerH + (float)Math.Round(5f * scale);

            if (moveMode)
            {
                if (draw)
                {
                    string hint = "MOVE MODE  -  drag with the mouse, then press " + cfg.Describe(OverlayAction.Move) + " to lock";
                    DrawText(g, hint, fontHeader, ColMove, pad, y);
                }
                y += headerH + (float)Math.Round(5f * scale);
            }

            float numW = Measure(g, "00.", fontRegular);
            float textLeft = pad + numW + (float)Math.Round(6f * scale);
            float textRight = w - pad;

            // Keep a few crossed-off steps in view above the current one, and never
            // scroll past the end of the act.
            int visible = Math.Min(cfg.VisibleLines, count);
            int keepDone = Math.Min(cfg.DoneLinesShown, Math.Max(0, visible - 1));
            int start = Math.Max(0, Math.Min(done - keepDone, count - visible));

            for (int i = start; i < start + visible; i++)
            {
                bool isDone = i < done;
                bool isCurrent = i == done;

                List<Token> tokens = Tokenize(act.Steps[i]);
                int rows = LayoutStep(g, tokens, textLeft, textRight, spaceW);
                float stepH = rows * lineH;

                RectangleF bar = new RectangleF(pad * 0.4f, y - stepGap / 2f, w - pad * 0.8f, stepH + stepGap);
                if (isCurrent) currentArea = bar;
                if (isDone) doneArea = doneArea.IsEmpty ? bar : RectangleF.Union(doneArea, bar);

                if (draw)
                {
                    if (isCurrent)
                    {
                        using (SolidBrush b = new SolidBrush(Color.FromArgb(58, ColGold))) g.FillRectangle(b, bar);
                        using (SolidBrush b = new SolidBrush(ColGold)) g.FillRectangle(b, bar.X, bar.Y, Math.Max(2f, 3f * scale), bar.Height);
                    }

                    string num = (i + 1) + ".";
                    Color numColor = isDone ? ColDone : (isCurrent ? ColGold : ColDim);
                    DrawText(g, num, fontRegular, numColor, pad + numW - Measure(g, num, fontRegular), y);

                    foreach (Token t in tokens)
                    {
                        DrawText(g, t.Text, t.Optional ? fontItalic : fontRegular, ColorFor(t, isDone, isCurrent), t.X, y + t.Row * lineH);
                    }

                    if (isDone) StrikeThrough(g, tokens, rows, y, lineH);
                }

                y += stepH + stepGap;
            }

            if (visible > 0) y -= stepGap;
            int height = (int)Math.Ceiling(y + pad);

            if (draw && highlight != Part.None)
            {
                RectangleF whole = new RectangleF(0, 0, w, h);
                RectangleF target;
                switch (highlight)
                {
                    case Part.Header: target = headerArea; break;
                    case Part.Current: target = currentArea; break;
                    case Part.Done: target = doneArea; break;
                    case Part.Cog:
                        target = CogRect();
                        target.Inflate(4f * scale, 4f * scale);
                        break;
                    default: target = whole; break;
                }
                if (target.IsEmpty) target = whole;
                DrawRing(g, target, whole);
            }

            return height;
        }

        void DrawRing(Graphics g, RectangleF target, RectangleF panel)
        {
            // Keep the whole stroke, glow included, inside the picture.
            float inset = 4f * scale;
            panel.Inflate(-inset, -inset);
            target.Intersect(panel);
            if (target.Width <= 0 || target.Height <= 0) return;

            float pulse = 0.5f + 0.5f * (float)Math.Sin(pulsePhase);
            float radius = Math.Min(6f * scale, Math.Min(target.Width, target.Height) / 2f);

            using (GraphicsPath path = RoundedRect(target, radius))
            {
                using (Pen glow = new Pen(Color.FromArgb((int)(45 + 60 * pulse), ColRing), 6f * scale)) g.DrawPath(glow, path);
                using (Pen pen = new Pen(Color.FromArgb((int)(165 + 90 * pulse), ColRing), Math.Max(2f, 2.5f * scale))) g.DrawPath(pen, path);
            }
        }

        void DrawBackground(Graphics g, int w, int h)
        {
            int alpha = cfg.BackgroundOpacity * 255 / 100;
            // Fully transparent pixels let mouse clicks through, which would make the panel impossible to grab.
            if (moveMode) alpha = Math.Max(alpha, 140);

            using (GraphicsPath path = RoundedRect(new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 8f * scale))
            {
                if (alpha > 0)
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(alpha, 14, 14, 18))) g.FillPath(b, path);
                }

                if (moveMode)
                {
                    using (Pen p = new Pen(ColMove, Math.Max(2f, 2f * scale))) g.DrawPath(p, path);
                }
                else if (alpha > 0)
                {
                    using (Pen p = new Pen(Color.FromArgb(Math.Min(255, alpha / 3 + 10), 255, 255, 255), 1f)) g.DrawPath(p, path);
                }
            }
        }

        static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = radius * 2f;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        static List<Token> Tokenize(Step step)
        {
            List<Token> list = new List<Token>();
            foreach (Run run in step.Runs)
            {
                string text = run.Text;
                int i = 0;
                while (i < text.Length)
                {
                    if (char.IsWhiteSpace(text[i]))
                    {
                        if (list.Count > 0) list[list.Count - 1].Space = true;
                        i++;
                        continue;
                    }

                    int j = i;
                    while (j < text.Length && !char.IsWhiteSpace(text[j])) j++;

                    Token t = new Token();
                    t.Text = text.Substring(i, j - i);
                    t.Kind = run.Kind;
                    t.Optional = run.Optional;
                    list.Add(t);
                    i = j;
                }
            }
            return list;
        }

        /// <summary>Word-wraps one step between left and right. Returns the number of rows used.</summary>
        int LayoutStep(Graphics g, List<Token> tokens, float left, float right, float spaceW)
        {
            float x = left;
            int row = 0;
            int i = 0;

            while (i < tokens.Count)
            {
                // Tokens with no space between them ("3x" + "Glyphs", "Waypoint" + ",") stay on one row.
                int j = i;
                float clusterW = 0f;
                while (true)
                {
                    Token t = tokens[j];
                    t.Width = Measure(g, t.Text, t.Optional ? fontItalic : fontRegular);
                    clusterW += t.Width;
                    if (t.Space || j == tokens.Count - 1) break;
                    j++;
                }

                if (x > left && x + clusterW > right)
                {
                    row++;
                    x = left;
                }

                for (int k = i; k <= j; k++)
                {
                    Token t = tokens[k];
                    t.X = x;
                    t.Row = row;
                    x += t.Width;
                    if (t.Space) x += spaceW;
                }

                i = j + 1;
            }

            return row + 1;
        }

        void StrikeThrough(Graphics g, List<Token> tokens, int rows, float y, float lineH)
        {
            float[] minX = new float[rows];
            float[] maxX = new float[rows];
            for (int r = 0; r < rows; r++) { minX[r] = float.MaxValue; maxX[r] = float.MinValue; }

            foreach (Token t in tokens)
            {
                minX[t.Row] = Math.Min(minX[t.Row], t.X);
                maxX[t.Row] = Math.Max(maxX[t.Row], t.X + t.Width);
            }

            using (Pen pen = new Pen(Color.FromArgb(220, ColDone), Math.Max(1f, (float)Math.Round(scale))))
            {
                for (int r = 0; r < rows; r++)
                {
                    if (maxX[r] <= minX[r]) continue;
                    float ly = (float)Math.Floor(y + r * lineH + lineH * 0.56f) + 0.5f;
                    g.DrawLine(pen, minX[r], ly, maxX[r], ly);
                }
            }
        }

        static Color ColorFor(Token t, bool isDone, bool isCurrent)
        {
            if (isDone) return ColDone;

            switch (t.Kind)
            {
                case Seg.Zone: return ColGold;
                case Seg.Boss: return Color.FromArgb(255, 122, 92);
                case Seg.Npc: return Color.FromArgb(255, 150, 208);
                case Seg.Quest: return Color.FromArgb(124, 219, 124);
                case Seg.Waypoint: return Color.FromArgb(111, 195, 255);
                case Seg.Portal: return Color.FromArgb(150, 162, 255);
                case Seg.Trial: return Color.FromArgb(214, 160, 255);
            }

            if (t.Optional) return isCurrent ? Color.FromArgb(205, 205, 210) : ColDim;
            return isCurrent ? Color.White : Color.FromArgb(208, 208, 212);
        }

        float Measure(Graphics g, string text, Font font)
        {
            return g.MeasureString(text, font, new PointF(0f, 0f), fmt).Width;
        }

        void DrawText(Graphics g, string text, Font font, Color color, float x, float y)
        {
            // A dark copy underneath keeps the text readable over bright scenery.
            float off = Math.Max(1f, (float)Math.Round(scale));
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(210, 0, 0, 0))) g.DrawString(text, font, shadow, x + off, y + off, fmt);
            using (SolidBrush brush = new SolidBrush(color)) g.DrawString(text, font, brush, x, y, fmt);
        }
    }
}
