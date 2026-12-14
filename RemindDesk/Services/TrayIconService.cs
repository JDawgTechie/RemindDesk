using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace RemindDesk.Services
{
    public sealed class TrayIconService : IDisposable
    {
        private readonly Action openMain;
        private readonly Action openNew;
        private readonly Action openActive;
        private readonly Action exit;
        private readonly ManualResetEventSlim ready = new ManualResetEventSlim();
        private readonly Thread trayThread;
        private Control dispatcher;
        private NotifyIcon notifyIcon;
        private ContextMenuStrip menu;
        private Icon baseIcon;
        private Icon activeIcon;
        private System.Windows.Forms.Timer clickTimer;
        private System.Windows.Forms.Timer registrationTimer;
        private Exception initializationError;
        private bool disposed;

        public TrayIconService(Action openMain, Action openNew, Action openActive, Action exit)
        {
            this.openMain = openMain;
            this.openNew = openNew;
            this.openActive = openActive;
            this.exit = exit;
            trayThread = new Thread(RunTray) { IsBackground = true, Name = "RemindDesk Tray" };
            trayThread.SetApartmentState(ApartmentState.STA);
            trayThread.Start();
            if (!ready.Wait(TimeSpan.FromSeconds(5))) throw new InvalidOperationException("The notification icon could not be started.");
            if (initializationError != null) throw new InvalidOperationException("The notification icon could not be started.", initializationError);
        }

        public void UpdateCount(int count)
        {
            Post(delegate { ApplyCount(count); });
        }

        private void RunTray()
        {
            try
            {
                dispatcher = new Control();
                dispatcher.CreateControl();
                baseIcon = LoadTrayIcon();
                menu = new ContextMenuStrip();
                menu.Items.Add("Open RemindDesk", null, delegate { openMain(); });
                menu.Items.Add("New Reminder", null, delegate { openNew(); });
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Exit", null, delegate { exit(); });
                clickTimer = new System.Windows.Forms.Timer { Interval = SystemInformation.DoubleClickTime + 40 };
                clickTimer.Tick += SingleClickTimer_Tick;
                registrationTimer = new System.Windows.Forms.Timer { Interval = 1500 };
                registrationTimer.Tick += RegistrationTimer_Tick;
                notifyIcon = new NotifyIcon
                {
                    Icon = baseIcon,
                    Text = "RemindDesk - No active reminders",
                    ContextMenuStrip = menu
                };
                notifyIcon.MouseClick += NotifyIcon_MouseClick;
                notifyIcon.MouseDoubleClick += NotifyIcon_MouseDoubleClick;
                notifyIcon.Visible = true;
                registrationTimer.Start();
                ready.Set();
                System.Windows.Forms.Application.Run();
            }
            catch (Exception ex)
            {
                initializationError = ex;
                ready.Set();
            }
        }

        private void Post(Action action)
        {
            if (disposed || dispatcher == null || dispatcher.IsDisposed) return;
            try
            {
                dispatcher.BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void ApplyCount(int count)
        {
            if (activeIcon != null)
            {
                notifyIcon.Icon = baseIcon;
                activeIcon.Dispose();
                activeIcon = null;
            }
            if (count > 0)
            {
                activeIcon = CreateBadgeIcon(baseIcon, count);
                notifyIcon.Icon = activeIcon;
            }
            notifyIcon.Text = count == 0 ? "RemindDesk - No active reminders" : count == 1 ? "RemindDesk - 1 active reminder" : "RemindDesk - " + count + " active reminders";
        }

        private void NotifyIcon_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            clickTimer.Stop();
            clickTimer.Start();
        }

        private void NotifyIcon_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            clickTimer.Stop();
            openMain();
        }

        private void SingleClickTimer_Tick(object sender, EventArgs e)
        {
            clickTimer.Stop();
            openActive();
        }

        private void RegistrationTimer_Tick(object sender, EventArgs e)
        {
            registrationTimer.Stop();
            notifyIcon.Visible = false;
            notifyIcon.Visible = true;
        }

        private static Icon CreateBadgeIcon(Icon source, int count)
        {
            using (Bitmap bitmap = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                graphics.DrawIcon(source, new Rectangle(0, 0, 32, 32));
                using (Brush badge = new SolidBrush(Color.FromArgb(245, 232, 102, 112))) graphics.FillEllipse(badge, 14, 14, 18, 18);
                using (Pen outline = new Pen(Color.FromArgb(235, 255, 255, 255), 1.2f)) graphics.DrawEllipse(outline, 14.6f, 14.6f, 16.8f, 16.8f);
                string text = count > 99 ? "99+" : count.ToString();
                float size = text.Length == 1 ? 11.5f : text.Length == 2 ? 8.5f : 6.5f;
                using (FontFamily family = new FontFamily("Segoe UI"))
                using (GraphicsPath glyphs = new GraphicsPath())
                using (StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone())
                using (Brush foreground = new SolidBrush(Color.White))
                {
                    glyphs.AddString(text, family, (int)FontStyle.Bold, size, PointF.Empty, format);
                    RectangleF bounds = glyphs.GetBounds();
                    using (Matrix transform = new Matrix())
                    {
                        transform.Translate(23f - (bounds.Left + bounds.Width / 2f), 23f - (bounds.Top + bounds.Height / 2f));
                        glyphs.Transform(transform);
                    }
                    graphics.FillPath(foreground, glyphs);
                }
                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (Icon temporary = Icon.FromHandle(handle)) return (Icon)temporary.Clone();
                }
                finally
                {
                    DestroyIcon(handle);
                }
            }
        }

        private static Icon LoadTrayIcon()
        {
            string location = System.Windows.Forms.Application.ExecutablePath;
            return Icon.ExtractAssociatedIcon(location) ?? (Icon)SystemIcons.Application.Clone();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (dispatcher != null && !dispatcher.IsDisposed)
            {
                using (ManualResetEventSlim finished = new ManualResetEventSlim())
                {
                    try
                    {
                        dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (clickTimer != null) clickTimer.Stop();
                            if (registrationTimer != null) registrationTimer.Stop();
                            if (notifyIcon != null)
                            {
                                notifyIcon.Visible = false;
                                notifyIcon.Dispose();
                            }
                            if (menu != null) menu.Dispose();
                            if (activeIcon != null) activeIcon.Dispose();
                            if (baseIcon != null) baseIcon.Dispose();
                            if (clickTimer != null) clickTimer.Dispose();
                            if (registrationTimer != null) registrationTimer.Dispose();
                            finished.Set();
                            System.Windows.Forms.Application.ExitThread();
                        }));
                        finished.Wait(TimeSpan.FromSeconds(3));
                    }
                    catch (InvalidOperationException)
                    {
                    }
                }
            }
            if (trayThread.IsAlive) trayThread.Join(TimeSpan.FromSeconds(3));
            ready.Dispose();
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);
    }
}
