using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PoeLevelingOverlay
{
    /// <summary>
    /// The guided tour shown on first start. It is a small card next to the overlay;
    /// each page explains one thing while the overlay rings the part being described.
    /// Pages that teach a hotkey notice when the player actually presses it.
    /// </summary>
    class TutorialForm : Form
    {
        static readonly Color ColBack = Color.FromArgb(24, 24, 30);
        static readonly Color ColBox = Color.FromArgb(44, 44, 52);
        static readonly Color ColBorder = Color.FromArgb(84, 84, 96);
        static readonly Color ColText = Color.FromArgb(225, 225, 230);
        static readonly Color ColDim = Color.FromArgb(150, 150, 158);
        static readonly Color ColGold = Color.FromArgb(240, 208, 144);
        static readonly Color ColGood = Color.FromArgb(124, 219, 124);

        class Page
        {
            public string Title;
            public string Body;
            public Part Part;
            public OverlayAction[] Try;   // pressing any of these counts as having tried it
            public bool TryMove;          // the move page wants unlock followed by lock

            public Page(string title, Part part, string body)
            {
                Title = title;
                Part = part;
                Body = body;
            }
        }

        readonly OverlayForm overlay;
        readonly Config cfg;
        readonly float scale;

        readonly Label lblCount = new Label();
        readonly Label lblTitle = new Label();
        readonly Label lblBody = new Label();
        readonly Label lblStatus = new Label();
        readonly Button btnSkip;
        readonly Button btnBack;
        readonly Button btnNext;

        List<Page> pages;
        int index;
        bool unlockedOnThisPage;

        public TutorialForm(OverlayForm overlay, Config cfg)
        {
            this.overlay = overlay;
            this.cfg = cfg;
            scale = overlay.UiScale;

            Text = "PoE Leveling Overlay Tour";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = ColBack;
            ForeColor = ColText;
            Font = new Font("Segoe UI", 9.5f);

            lblCount.ForeColor = ColDim;
            lblCount.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
            lblTitle.ForeColor = ColGold;
            lblTitle.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            lblStatus.ForeColor = ColGood;
            lblStatus.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);

            btnSkip = MakeButton("Skip tour");
            btnBack = MakeButton("Back");
            btnNext = MakeButton("Next");
            btnNext.FlatAppearance.BorderColor = ColGold;
            btnNext.ForeColor = ColGold;

            btnSkip.Click += delegate { Close(); };
            btnBack.Click += delegate { if (index > 0) ShowPage(index - 1); };
            btnNext.Click += delegate
            {
                if (index >= pages.Count - 1) Close();
                else ShowPage(index + 1);
            };

            Controls.AddRange(new Control[] { lblCount, lblTitle, lblBody, lblStatus, btnSkip, btnBack, btnNext });

            overlay.ActionPerformed += OnOverlayAction;
            overlay.LocationChanged += OnOverlayMoved;
            overlay.SizeChanged += OnOverlayMoved;

            ShowPage(0);
        }

        // Like the overlay, the card must not pull keyboard focus away from whatever the player is in.
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen border = new Pen(ColGold))
            {
                e.Graphics.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            overlay.ActionPerformed -= OnOverlayAction;
            overlay.LocationChanged -= OnOverlayMoved;
            overlay.SizeChanged -= OnOverlayMoved;
            base.OnFormClosed(e);
        }

        int S(int logical) { return (int)Math.Round(logical * scale); }

        Button MakeButton(string text)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = ColBox;
            b.ForeColor = ColText;
            b.FlatAppearance.BorderColor = ColBorder;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(58, 58, 68);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(66, 66, 78);
            b.UseVisualStyleBackColor = false;
            b.TabStop = false;
            return b;
        }

        // Built fresh for every page so the key names are right even if the player just changed them.
        List<Page> BuildPages()
        {
            string next = cfg.Describe(OverlayAction.Next);
            string back = cfg.Describe(OverlayAction.Back);
            string move = cfg.Describe(OverlayAction.Move);
            List<Page> list = new List<Page>();

            list.Add(new Page("Welcome", Part.Whole,
                "This panel floats on top of Path of Exile and tells you what to do next while you level.\n\n" +
                "Mouse clicks go straight through it to the game, so it never gets in your way.\n\n" +
                "This tour takes about a minute. The steps shown during it are only a demo - your real progress is not touched."));

            list.Add(new Page("Where you are", Part.Header,
                "The top line shows the act you are in and which step you are on.\n\n" +
                "When you finish the last step of an act, the panel moves on to the next act by itself.\n\n" +
                "To change act by hand:\n" +
                cfg.Describe(OverlayAction.NextAct) + "  (next)\n" +
                cfg.Describe(OverlayAction.PrevAct) + "  (previous)"));

            Page current = new Page("The step to do now", Part.Current,
                "The highlighted line is what to do right now. Places, bosses, people to talk to, quest items and waypoints each have their own colour.\n\n" +
                "When you have done it, cross it off with:\n" + next + "\n\n" +
                "Try it now.");
            current.Try = new OverlayAction[] { OverlayAction.Next };
            list.Add(current);

            Page done = new Page("Going back", Part.Done,
                "Steps you have crossed off stay in view, greyed out, above the current one.\n\n" +
                "Crossed one off by mistake? Step back with:\n" + back + "\n\n" +
                "Try it now.");
            done.Try = new OverlayAction[] { OverlayAction.Back };
            list.Add(done);

            Page opacity = new Page("How see-through it is", Part.Whole,
                "Fade the panel so more of the game shows through, or make it stronger:\n\n" +
                cfg.Describe(OverlayAction.OpacityDown) + "  (fainter)\n" +
                cfg.Describe(OverlayAction.OpacityUp) + "  (stronger)\n\n" +
                "Try it now.");
            opacity.Try = new OverlayAction[] { OverlayAction.OpacityUp, OverlayAction.OpacityDown };
            list.Add(opacity);

            Page moving = new Page("Put it where you like", Part.Whole,
                "1.  Press  " + move + "  to unlock the panel.\n" +
                "2.  Drag it with the mouse.\n" +
                "3.  Press  " + move + "  again to lock it.\n\n" +
                "While locked, clicks pass through to the game again.\n\n" +
                "Try it now.");
            moving.TryMove = true;
            list.Add(moving);

            list.Add(new Page("Make it yours", Part.Cog,
                "Click this cog at any time to open the settings.\n\n" +
                "Look:  font, text size, panel width and how many rows are shown.\n\n" +
                "Hotkeys:  click a box, press the key you want, done.\n\n" +
                "Every change shows on the panel immediately."));

            list.Add(new Page("That's everything", Part.None,
                "Hide or show the panel:  " + cfg.Describe(OverlayAction.Hide) + "\n\n" +
                "The icon next to the Windows clock has the rest: jump to an act, reset for a new character, replay this tour, or exit.\n\n" +
                "Two things to know in game:\n" +
                "-  Run Path of Exile in Windowed Fullscreen, not Fullscreen.\n" +
                "-  The step keys only respond while the game is the active window."));

            return list;
        }

        void ShowPage(int newIndex)
        {
            pages = BuildPages();
            index = Math.Max(0, Math.Min(pages.Count - 1, newIndex));
            Page page = pages[index];
            bool last = index == pages.Count - 1;

            unlockedOnThisPage = overlay.MoveMode;

            lblCount.Text = "QUICK TOUR   " + (index + 1) + " / " + pages.Count;
            lblTitle.Text = page.Title;
            lblBody.Text = page.Body;
            lblStatus.Text = "";
            btnBack.Enabled = index > 0;
            btnSkip.Visible = !last;
            btnNext.Text = last ? "Finish" : "Next";

            int width = S(330);
            int pad = S(14);
            int inner = width - pad * 2;

            lblCount.SetBounds(pad, S(11), inner, S(16));
            lblTitle.SetBounds(pad - S(2), S(29), inner, S(26));

            Size body = TextRenderer.MeasureText(page.Body, lblBody.Font, new Size(inner, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            lblBody.SetBounds(pad, S(62), inner, body.Height + S(4));

            int y = lblBody.Bottom + S(6);
            lblStatus.SetBounds(pad, y, inner, S(22));
            y += S(28);

            btnSkip.SetBounds(pad, y, S(84), S(28));
            btnNext.SetBounds(width - pad - S(84), y, S(84), S(28));
            btnBack.SetBounds(btnNext.Left - S(6) - S(70), y, S(70), S(28));

            ClientSize = new Size(width, y + S(28) + pad);
            Invalidate();

            overlay.SetHighlight(page.Part);
            Reposition();
        }

        void OnOverlayMoved(object sender, EventArgs e)
        {
            Reposition();
        }

        void Reposition()
        {
            Location = Placement.Beside(overlay.Bounds, Size, S(14));
        }

        void OnOverlayAction(OverlayAction action)
        {
            if (pages == null || IsDisposed) return;
            Page page = pages[index];

            if (page.TryMove)
            {
                if (action != OverlayAction.Move) return;
                if (overlay.MoveMode)
                {
                    unlockedOnThisPage = true;
                    lblStatus.ForeColor = ColGold;
                    lblStatus.Text = "Unlocked - drag it, then lock it again.";
                }
                else if (unlockedOnThisPage)
                {
                    Praise("✓  Locked in place.");
                }
                return;
            }

            if (page.Try != null && Array.IndexOf(page.Try, action) >= 0) Praise("✓  That's it!");
        }

        void Praise(string text)
        {
            lblStatus.ForeColor = ColGood;
            lblStatus.Text = text;
        }
    }
}
