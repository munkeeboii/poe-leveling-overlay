using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PoeLevelingOverlay
{
    /// <summary>
    /// The settings window opened from the cog: how the panel looks, and the hotkeys.
    /// Every change takes effect straight away and is written to config.ini.
    /// </summary>
    class SettingsDialog : Form
    {
        const int SlotsPerAction = 2;

        static readonly Color ColBack = Color.FromArgb(24, 24, 30);
        static readonly Color ColBox = Color.FromArgb(44, 44, 52);
        static readonly Color ColBorder = Color.FromArgb(84, 84, 96);
        static readonly Color ColText = Color.FromArgb(225, 225, 230);
        static readonly Color ColDim = Color.FromArgb(150, 150, 158);
        static readonly Color ColGold = Color.FromArgb(240, 208, 144);

        class Slot
        {
            public OverlayAction Action;
            public int Index;
        }

        readonly OverlayForm overlay;
        readonly Config cfg;
        readonly string configPath;
        readonly float scale;
        readonly List<Button> boxes = new List<Button>();

        readonly ComboBox cmbFont = new ComboBox();
        readonly NumericUpDown numTextSize = new NumericUpDown();
        readonly NumericUpDown numWidth = new NumericUpDown();
        readonly NumericUpDown numRows = new NumericUpDown();

        Button capturing;

        public SettingsDialog(OverlayForm overlay, Config cfg, string configPath)
        {
            this.overlay = overlay;
            this.cfg = cfg;
            this.configPath = configPath;
            scale = overlay.UiScale;

            Text = "PoE Leveling Overlay - Settings";
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = ColBack;
            ForeColor = ColText;
            Font = new Font("Segoe UI", 9f);

            int y = S(12);

            // ---- look
            AddHeading("LOOK", y);
            y += S(24);

            AddLabel("Font", S(14), y + S(4), S(72));
            cmbFont.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbFont.FlatStyle = FlatStyle.Flat;
            cmbFont.BackColor = ColBox;
            cmbFont.ForeColor = ColText;
            cmbFont.MaxDropDownItems = 14;
            // Drawn by hand: the standard dropdown ignores the dark colours.
            cmbFont.DrawMode = DrawMode.OwnerDrawFixed;
            cmbFont.ItemHeight = S(19);
            cmbFont.DrawItem += DrawFontItem;
            cmbFont.SetBounds(S(92), y, S(196), S(26));
            FillFontList();
            Controls.Add(cmbFont);

            AddLabel("Text size", S(312), y + S(4), S(76));
            SetUpNumber(numTextSize, Config.MinFontSize, Config.MaxFontSize, 1, (int)Math.Round(cfg.FontSize));
            numTextSize.SetBounds(S(392), y, S(64), S(26));
            y += S(33);

            AddLabel("Panel width", S(14), y + S(4), S(76));
            SetUpNumber(numWidth, Config.MinWidth, Config.MaxWidth, 20, cfg.Width);
            numWidth.SetBounds(S(92), y, S(80), S(26));

            AddLabel("Rows shown", S(312), y + S(4), S(76));
            SetUpNumber(numRows, Config.MinRows, Config.MaxRows, 1, cfg.VisibleLines);
            numRows.SetBounds(S(392), y, S(64), S(26));
            y += S(44);

            // Hooked up only now, so filling in the starting values above does not count as a change.
            cmbFont.SelectedIndexChanged += delegate { ApplyLook(); };
            numTextSize.ValueChanged += delegate { ApplyLook(); };
            numWidth.ValueChanged += delegate { ApplyLook(); };
            numRows.ValueChanged += delegate { ApplyLook(); };

            // ---- hotkeys
            AddHeading("HOTKEYS", y);
            y += S(22);

            Label hint = AddLabel("Click a box, then press the new key or key combination.\nEsc cancels.  Delete empties the box.", S(14), y, S(484));
            hint.Height = S(36);
            hint.ForeColor = ColDim;
            y += S(42);

            foreach (ActionInfo info in Config.Actions)
            {
                AddLabel(info.Label, S(14), y + S(5), S(176));

                for (int i = 0; i < SlotsPerAction; i++)
                {
                    Slot slot = new Slot();
                    slot.Action = info.Action;
                    slot.Index = i;

                    Button box = MakeButton();
                    box.Tag = slot;
                    box.SetBounds(S(194 + i * 154), y, S(148), S(26));
                    box.Click += delegate(object sender, EventArgs e) { BeginCapture((Button)sender); };
                    boxes.Add(box);
                    Controls.Add(box);
                }

                y += S(31);
            }

            y += S(10);

            Button reset = MakeButton();
            reset.Text = "Reset hotkeys";
            reset.SetBounds(S(14), y, S(120), S(28));
            reset.Click += delegate
            {
                CancelCapture();
                cfg.ResetHotkeys();
                ApplyHotkeys();
            };
            Controls.Add(reset);

            Button done = MakeButton();
            done.Text = "Done";
            done.SetBounds(S(396), y, S(100), S(28));
            done.Click += delegate { Close(); };
            Controls.Add(done);

            ClientSize = new Size(S(510), y + S(28) + S(14));
            RefreshBoxes();
        }

        int S(int logical) { return (int)Math.Round(logical * scale); }

        // ------------------------------------------------------------------ building blocks

        void AddHeading(string text, int y)
        {
            Label l = AddLabel(text, S(14), y, S(300));
            l.ForeColor = ColGold;
            l.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
        }

        Label AddLabel(string text, int x, int y, int width)
        {
            Label l = new Label();
            l.Text = text;
            l.SetBounds(x, y, width, S(20));
            Controls.Add(l);
            return l;
        }

        void SetUpNumber(NumericUpDown box, int min, int max, int step, int value)
        {
            box.Minimum = min;
            box.Maximum = max;
            box.Increment = step;
            box.Value = Math.Max(min, Math.Min(max, value));
            box.BackColor = ColBox;
            box.ForeColor = ColText;
            box.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(box);
        }

        Button MakeButton()
        {
            Button b = new Button();
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = ColBox;
            b.ForeColor = ColText;
            b.FlatAppearance.BorderColor = ColBorder;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(58, 58, 68);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(66, 66, 78);
            b.UseVisualStyleBackColor = false;
            return b;
        }

        void FillFontList()
        {
            using (InstalledFontCollection installed = new InstalledFontCollection())
            {
                foreach (FontFamily family in installed.Families)
                {
                    if (family.IsStyleAvailable(FontStyle.Regular)) cmbFont.Items.Add(family.Name);
                }
            }

            int current = cmbFont.FindStringExact(cfg.FontName);
            if (current < 0) current = cmbFont.FindStringExact(Config.DefaultFont);
            if (current >= 0) cmbFont.SelectedIndex = current;
        }

        void DrawFontItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;

            // "Selected" is also set for the closed box itself; only tint rows in the open list.
            bool inList = (e.State & DrawItemState.ComboBoxEdit) == 0;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush back = new SolidBrush(inList && selected ? Color.FromArgb(74, 74, 90) : ColBox))
            {
                e.Graphics.FillRectangle(back, e.Bounds);
            }

            Rectangle text = new Rectangle(e.Bounds.X + S(3), e.Bounds.Y, e.Bounds.Width - S(3), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, (string)cmbFont.Items[e.Index], cmbFont.Font, text, ColText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        // ------------------------------------------------------------------ look

        void ApplyLook()
        {
            if (cmbFont.SelectedItem != null) cfg.FontName = (string)cmbFont.SelectedItem;
            cfg.FontSize = (float)numTextSize.Value;
            cfg.Width = (int)numWidth.Value;
            cfg.VisibleLines = (int)numRows.Value;

            cfg.Save(configPath);
            overlay.ApplyAppearance();
        }

        // ------------------------------------------------------------------ hotkeys

        void RefreshBoxes()
        {
            foreach (Button box in boxes)
            {
                Slot slot = (Slot)box.Tag;
                List<Hotkey> keys = cfg.HotkeysByAction[slot.Action];
                bool filled = slot.Index < keys.Count;

                box.Text = filled ? keys[slot.Index].ToString() : "—";
                box.ForeColor = filled ? ColText : ColDim;
                box.FlatAppearance.BorderColor = ColBorder;
            }
        }

        void BeginCapture(Button box)
        {
            CancelCapture();
            capturing = box;
            box.Text = "press a key...";
            box.ForeColor = ColGold;
            box.FlatAppearance.BorderColor = ColGold;
            overlay.KeyCapture = OnKeyCaptured;
        }

        void CancelCapture()
        {
            capturing = null;
            overlay.KeyCapture = null;
            RefreshBoxes();
        }

        void OnKeyCaptured(Keys key, bool ctrl, bool alt, bool shift)
        {
            if (capturing == null || IsDisposed) return;
            Slot slot = (Slot)capturing.Tag;
            bool plain = !ctrl && !alt && !shift;

            if (plain && key == Keys.Escape)
            {
                CancelCapture();
                return;
            }

            if (plain && (key == Keys.Delete || key == Keys.Back))
            {
                cfg.SetSlot(slot.Action, slot.Index, null);
            }
            else
            {
                Hotkey hk = new Hotkey();
                hk.Key = key;
                hk.Ctrl = ctrl;
                hk.Alt = alt;
                hk.Shift = shift && !Hotkey.IsSymbolKey(key);
                cfg.SetSlot(slot.Action, slot.Index, hk);
            }

            capturing = null;
            overlay.KeyCapture = null;
            ApplyHotkeys();
        }

        void ApplyHotkeys()
        {
            cfg.Save(configPath);
            RefreshBoxes();
            overlay.RefreshPanel();
        }

        // If the player clicks away mid-capture, stop listening so their typing elsewhere is not swallowed.
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (capturing != null) CancelCapture();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            capturing = null;
            overlay.KeyCapture = null;
            base.OnFormClosed(e);
        }
    }
}
