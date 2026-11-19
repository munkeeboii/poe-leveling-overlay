using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace PoeLevelingOverlay
{
    static class Program
    {
        const string AppName = "PoE Leveling Overlay";

        // A test build can run next to the real one; normal builds allow only one overlay at a time.
#if TESTBUILD
        const string InstanceName = "PoeLevelingOverlay.SingleInstance.Test";
#else
        const string InstanceName = "PoeLevelingOverlay.SingleInstance";
#endif

        [STAThread]
        static void Main(string[] args)
        {
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string dir = AppDomain.CurrentDomain.BaseDirectory;
            string configPath = Path.Combine(dir, "config.ini");
            string statePath = Path.Combine(dir, "state.ini");

            List<Act> acts = Guide.Load(Path.Combine(dir, "guide.txt"));
            Config cfg = Config.Load(configPath);
            State state = State.Load(statePath, acts);

            // Developer aid: "--render-png out.png" saves a picture of the panel and exits.
            if (args.Length == 2 && args[0] == "--render-png")
            {
                using (OverlayForm preview = new OverlayForm(acts, cfg, state, statePath, configPath))
                using (Bitmap bmp = preview.RenderBitmap())
                {
                    bmp.Save(args[1], ImageFormat.Png);
                }
                return;
            }

            bool isOnlyInstance;
            using (Mutex mutex = new Mutex(true, InstanceName, out isOnlyInstance))
            {
                if (!isOnlyInstance)
                {
                    MessageBox.Show("The overlay is already running. Look for its icon in the system tray.", AppName,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                using (OverlayForm form = new OverlayForm(acts, cfg, state, statePath, configPath))
                using (Tray tray = new Tray(form, acts, configPath))
                {
                    Application.Run(form);
                }
            }
        }

        /// <summary>The system tray icon and its right-click menu.</summary>
        sealed class Tray : IDisposable
        {
            readonly OverlayForm form;
            readonly List<Act> acts;
            readonly string configPath;
            readonly NotifyIcon icon = new NotifyIcon();
            readonly ContextMenuStrip menu = new ContextMenuStrip();

            public Tray(OverlayForm form, List<Act> acts, string configPath)
            {
                this.form = form;
                this.acts = acts;
                this.configPath = configPath;

                menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e)
                {
                    BuildMenu();
                    e.Cancel = false;
                };

                icon.Icon = MakeIcon();
                icon.Text = AppName;
                icon.ContextMenuStrip = menu;
                icon.DoubleClick += delegate { form.ShowSettings(); };
                icon.Visible = true;

                form.Shown += delegate
                {
                    if (!form.HookInstalled)
                    {
                        icon.ShowBalloonTip(8000, AppName, "Hotkeys could not be registered. Use this tray icon's menu instead.", ToolTipIcon.Warning);
                    }
                };
            }

            public void Dispose()
            {
                icon.Visible = false;
                icon.Dispose();
                menu.Dispose();
            }

            // Rebuilt every time it opens so the ticks always match the current state.
            void BuildMenu()
            {
                menu.Items.Clear();

                ToolStripMenuItem actMenu = new ToolStripMenuItem("Act");
                for (int i = 0; i < acts.Count; i++)
                {
                    int index = i;
                    string label = acts[i].Name + "    (" + form.StepsDone(i) + "/" + acts[i].Steps.Count + ")";
                    ToolStripMenuItem item = new ToolStripMenuItem(label);
                    item.Checked = i == form.CurrentAct;
                    item.Click += delegate { form.SetAct(index); };
                    actMenu.DropDownItems.Add(item);
                }
                menu.Items.Add(actMenu);

                ToolStripMenuItem opacityMenu = new ToolStripMenuItem("Opacity");
                foreach (int percent in new int[] { 100, 85, 70, 55, 40, 25 })
                {
                    int value = percent;
                    ToolStripMenuItem item = new ToolStripMenuItem(percent + "%");
                    item.Checked = form.OpacityPercent == percent;
                    item.Click += delegate { form.SetOpacity(value); };
                    opacityMenu.DropDownItems.Add(item);
                }
                menu.Items.Add(opacityMenu);

                menu.Items.Add(new ToolStripSeparator());

                ToolStripMenuItem move = new ToolStripMenuItem("Move overlay (drag with mouse)");
                move.Checked = form.MoveMode;
                move.Click += delegate { form.ToggleMoveMode(); };
                menu.Items.Add(move);

                ToolStripMenuItem hide = new ToolStripMenuItem("Hide overlay");
                hide.Checked = form.Hidden;
                hide.Click += delegate { form.ToggleHidden(); };
                menu.Items.Add(hide);

                AddItem("Reset position", delegate { form.ResetPosition(); });

                menu.Items.Add(new ToolStripSeparator());

                AddItem("Restart current act", delegate { form.ResetCurrentAct(); });
                AddItem("Reset all progress (new character)", delegate
                {
                    DialogResult answer = MessageBox.Show("Clear the crossed-off steps in every act and go back to Act 1?", AppName,
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
                    if (answer == DialogResult.OK) form.ResetAll();
                });

                menu.Items.Add(new ToolStripSeparator());

                AddItem("Settings (look and hotkeys)...", delegate { form.ShowSettings(); });
                AddItem("Show the quick tour", delegate { form.StartTutorial(); });
                AddItem("Advanced settings (config.ini)", delegate
                {
                    try { Process.Start("notepad.exe", "\"" + configPath + "\""); }
                    catch (Exception) { }
                });

                menu.Items.Add(new ToolStripSeparator());
                AddItem("Exit", delegate { form.Close(); });
            }

            void AddItem(string text, EventHandler onClick)
            {
                ToolStripMenuItem item = new ToolStripMenuItem(text);
                item.Click += onClick;
                menu.Items.Add(item);
            }

            static Icon MakeIcon()
            {
                using (Bitmap bmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.Clear(Color.Transparent);
                        using (SolidBrush back = new SolidBrush(Color.FromArgb(24, 24, 30))) g.FillEllipse(back, 1, 1, 30, 30);
                        using (Pen ring = new Pen(Color.FromArgb(240, 208, 144), 2f)) g.DrawEllipse(ring, 2, 2, 28, 28);
                        using (Pen tick = new Pen(Color.FromArgb(240, 208, 144), 3.5f))
                        {
                            tick.StartCap = LineCap.Round;
                            tick.EndCap = LineCap.Round;
                            tick.LineJoin = LineJoin.Round;
                            g.DrawLines(tick, new PointF[] { new PointF(9.5f, 16.5f), new PointF(14.5f, 21.5f), new PointF(23f, 11f) });
                        }
                    }
                    return Icon.FromHandle(bmp.GetHicon());
                }
            }
        }
    }
}
