using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using GooseShared;
using SamEngine;

namespace GoosePlus
{
    /// <summary>
    /// Mod principal "GoosePlus" : point central des ajouts de confort.
    /// - limite la frequence des honks lances par les autres mods ;
    /// - cacardement rapide quand l'oie poursuit la souris ;
    /// - reglage du son systeme et de la luminosite de l'ecran, avec animation.
    /// </summary>
    public class ModEntryPoint : IMod
    {
        private const string ConfigFileName = "GoosePlus.ini";
        private const float ConfigCheckInterval = 2f;

        private const int VK_CONTROL = 0x11;
        private const int VK_SHIFT = 0x10;
        private const int VK_UP = 0x26;
        private const int VK_DOWN = 0x28;
        private const int VK_LEFT = 0x25;
        private const int VK_RIGHT = 0x27;

        private const float FeedbackDuration = 1.7f;

        private const string DefaultConfig =
            "# GoosePlus - mod principal (reglages)\n" +
            "#\n" +
            "# Duree minimale, en secondes, entre deux honks lances par les AUTRES mods\n" +
            "# (AcidGoose, Honcker, VitesseEtCage...). 0 = aucun limite.\n" +
            "HonkCooldownSeconds=3.0\n" +
            "#\n" +
            "# Cacardement rapide quand l'oie poursuit la souris (NabMouse / CustomMouseNab).\n" +
            "RapidChaseHonks=True\n" +
            "# Intervalle entre deux honks rapides pendant la poursuite, en secondes.\n" +
            "ChaseHonkIntervalSeconds=0.18\n" +
            "# Distance minimale oie <-> souris, en pixels, pour cacarder.\n" +
            "ChaseMinDistance=60\n" +
            "#\n" +
            "# Son systeme : Ctrl + Maj + Haut / Bas.\n" +
            "VolumeHotkeys=True\n" +
            "VolumeStepPercent=5\n" +
            "# Luminosite de l'ecran : Ctrl + Maj + Gauche / Droite.\n" +
            "BrightnessHotkeys=True\n" +
            "BrightnessStepPercent=5\n" +
            "# Si True, les raccourcis ne marchent que quand la souris est proche de l'oie.\n" +
            "HotkeysNearGooseOnly=False\n" +
            "HotkeyRadius=180\n";

        private enum FeedbackKind
        {
            None,
            Volume,
            Brightness
        }

        // --- Reglages ---
        private float honkCooldown = 3f;
        private bool rapidChaseHonks = true;
        private float chaseHonkInterval = 0.18f;
        private float chaseMinDistance = 60f;
        private bool volumeHotkeys = true;
        private float volumeStep = 0.05f;
        private bool brightnessHotkeys = true;
        private int brightnessStep = 5;
        private bool hotkeysNearGooseOnly;
        private float hotkeyRadius = 180f;

        // --- Limiteur de honks ---
        private float nextExternalHonkTime;
        private float nextChaseHonkTime;
        private float nextConfigCheckTime;
        private string configPath;
        private DateTime lastConfigWriteTime = DateTime.MinValue;

        private bool[] chaseTasks;
        private API.GooseFunctionPointers.PlayHonckSoundFunction originalHonk;

        // --- Son systeme ---
        private IAudioEndpointVolume audioVolume;
        private float volumeLevel = 0.5f;

        // --- Luminosite ---
        private Thread brightnessThread;
        private AutoResetEvent brightnessWake;
        private volatile int brightnessTarget = -1;
        private volatile int brightnessCurrent = -1;
        private volatile bool brightnessAvailable;

        // --- Animation de retour ---
        private FeedbackKind feedbackKind;
        private float feedbackStartTime;
        private float feedbackUntil;
        private float feedbackLevel = 0.5f;
        private float feedbackDisplayed = 0.5f;

        private Font feedbackFont;
        private SolidBrush feedbackBackBrush;
        private SolidBrush feedbackTrackBrush;
        private SolidBrush feedbackVolumeBrush;
        private SolidBrush feedbackBrightnessBrush;
        private SolidBrush feedbackTextBrush;
        private SolidBrush feedbackIconBrush;
        private Pen feedbackBorderPen;
        private Pen feedbackIconPen;
        private Point[] speakerPoints;
        private string[] percentLabels;

        // --- Raccourcis ---
        private bool volumeKeyHeld;
        private float nextVolumeRepeatTime;
        private bool brightnessKeyHeld;
        private float nextBrightnessRepeatTime;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        void IMod.Init()
        {
            LoadConfig(force: true);
            BuildChaseTaskMap();
            InitVolume();
            StartBrightnessWorker();

            InjectionPoints.PostModsLoaded += InstallHonkLimiter;
            InjectionPoints.PreTickEvent += PreTick;
            InjectionPoints.PostTickEvent += PostTick;
            InjectionPoints.PostRenderEvent += PostRender;
        }

        // ------------------------------------------------------------------
        // Limiteur de honks et poursuite de la souris
        // ------------------------------------------------------------------

        private void InstallHonkLimiter()
        {
            try
            {
                if (API.Goose == null || API.Goose.playHonckSound == null)
                {
                    return;
                }
                originalHonk = API.Goose.playHonckSound;
                API.Goose.playHonckSound = ThrottledHonk;
            }
            catch
            {
                originalHonk = null;
            }
        }

        private void ThrottledHonk()
        {
            if (Time.time < nextExternalHonkTime)
            {
                return;
            }
            nextExternalHonkTime = Time.time + honkCooldown;
            InvokeOriginalHonk();
        }

        private void InvokeOriginalHonk()
        {
            if (originalHonk == null)
            {
                return;
            }
            try
            {
                originalHonk.Invoke();
            }
            catch
            {
            }
        }

        private void BuildChaseTaskMap()
        {
            try
            {
                string[] ids = API.TaskDatabase.getAllLoadedTaskIDs.Invoke();
                if (ids == null)
                {
                    chaseTasks = new bool[0];
                    return;
                }
                chaseTasks = new bool[ids.Length];
                for (int i = 0; i < ids.Length; i++)
                {
                    chaseTasks[i] = IsChaseTaskID(ids[i]);
                }
            }
            catch
            {
                chaseTasks = new bool[0];
            }
        }

        private static bool IsChaseTaskID(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }
            string lower = id.ToLowerInvariant();
            return lower.Contains("nab")
                || lower.Contains("chase")
                || lower.Contains("hunt")
                || lower.Contains("follow")
                || lower.Contains("pursue");
        }

        private void PreTick(GooseEntity g)
        {
            HandleHotkeys(g);
        }

        private void PostTick(GooseEntity g)
        {
            CheckConfigFile();

            if (!rapidChaseHonks || chaseTasks == null || g == null)
            {
                return;
            }
            if (g.currentTask < 0 || g.currentTask >= chaseTasks.Length || !chaseTasks[g.currentTask])
            {
                return;
            }

            float dx = Input.mouseX - g.position.x;
            float dy = Input.mouseY - g.position.y;
            if (dx * dx + dy * dy < chaseMinDistance * chaseMinDistance)
            {
                return;
            }

            if (Time.time < nextChaseHonkTime)
            {
                return;
            }
            nextChaseHonkTime = Time.time + chaseHonkInterval;
            nextExternalHonkTime = Time.time + honkCooldown;
            InvokeOriginalHonk();
        }

        // ------------------------------------------------------------------
        // Raccourcis clavier
        // ------------------------------------------------------------------

        private static bool IsKeyDown(int virtualKey)
        {
            return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
        }

        private void HandleHotkeys(GooseEntity g)
        {
            if (!volumeHotkeys && !brightnessHotkeys)
            {
                return;
            }

            if (hotkeysNearGooseOnly && g != null)
            {
                float dx = Input.mouseX - g.position.x;
                float dy = Input.mouseY - g.position.y;
                if (dx * dx + dy * dy > hotkeyRadius * hotkeyRadius)
                {
                    volumeKeyHeld = false;
                    brightnessKeyHeld = false;
                    return;
                }
            }

            bool combo = IsKeyDown(VK_CONTROL) && IsKeyDown(VK_SHIFT);
            bool up = combo && IsKeyDown(VK_UP);
            bool down = combo && IsKeyDown(VK_DOWN);
            bool left = combo && IsKeyDown(VK_LEFT);
            bool right = combo && IsKeyDown(VK_RIGHT);

            if (volumeHotkeys)
            {
                HandleVolumeKeys(up, down);
            }
            if (brightnessHotkeys)
            {
                HandleBrightnessKeys(left, right);
            }
        }

        private void HandleVolumeKeys(bool up, bool down)
        {
            bool any = up ^ down;
            if (!any)
            {
                volumeKeyHeld = false;
                return;
            }

            if (!volumeKeyHeld)
            {
                volumeKeyHeld = true;
                nextVolumeRepeatTime = Time.time + 0.35f;
                ChangeVolume(up ? volumeStep : -volumeStep);
                return;
            }

            if (Time.time >= nextVolumeRepeatTime)
            {
                nextVolumeRepeatTime = Time.time + 0.09f;
                ChangeVolume(up ? volumeStep : -volumeStep);
            }
        }

        private void HandleBrightnessKeys(bool left, bool right)
        {
            bool any = left ^ right;
            if (!any)
            {
                brightnessKeyHeld = false;
                return;
            }

            if (!brightnessKeyHeld)
            {
                brightnessKeyHeld = true;
                nextBrightnessRepeatTime = Time.time + 0.4f;
                ChangeBrightness(right ? brightnessStep : -brightnessStep);
                return;
            }

            if (Time.time >= nextBrightnessRepeatTime)
            {
                nextBrightnessRepeatTime = Time.time + 0.14f;
                ChangeBrightness(right ? brightnessStep : -brightnessStep);
            }
        }

        // ------------------------------------------------------------------
        // Son systeme (CoreAudio, avec repli sur les touches multimedia)
        // ------------------------------------------------------------------

        private void InitVolume()
        {
            try
            {
                IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                IMMDevice device;
                if (enumerator.GetDefaultAudioEndpoint(0, 0, out device) < 0 || device == null)
                {
                    return;
                }

                Guid iid = typeof(IAudioEndpointVolume).GUID;
                object endpoint;
                if (device.Activate(ref iid, 23, IntPtr.Zero, out endpoint) < 0 || endpoint == null)
                {
                    return;
                }

                audioVolume = (IAudioEndpointVolume)endpoint;
                float level;
                if (audioVolume.GetMasterVolumeLevelScalar(out level) >= 0)
                {
                    volumeLevel = SamMath.Clamp(level, 0f, 1f);
                }
            }
            catch
            {
                audioVolume = null;
            }
        }

        private void ChangeVolume(float delta)
        {
            float target = SamMath.Clamp(volumeLevel + delta, 0f, 1f);
            bool applied = false;

            if (audioVolume != null)
            {
                try
                {
                    if (audioVolume.SetMasterVolumeLevelScalar(target, IntPtr.Zero) >= 0)
                    {
                        applied = true;
                    }
                }
                catch
                {
                    audioVolume = null;
                }
            }

            if (!applied)
            {
                // Repli : touches multimedia Windows (pas de lecture precise du niveau).
                SendMediaKey(delta >= 0f);
            }

            volumeLevel = target;
            ShowFeedback(FeedbackKind.Volume, volumeLevel);
        }

        private static void SendMediaKey(bool up)
        {
            const uint KeyUp = 0x0002;
            byte key = (byte)(up ? 0xAF : 0xAE); // VK_VOLUME_UP / VK_VOLUME_DOWN
            try
            {
                keybd_event(key, 0, 0, UIntPtr.Zero);
                keybd_event(key, 0, KeyUp, UIntPtr.Zero);
            }
            catch
            {
            }
        }

        // ------------------------------------------------------------------
        // Luminosite (WMI, repli DDC/CI)
        // ------------------------------------------------------------------

        private void StartBrightnessWorker()
        {
            brightnessWake = new AutoResetEvent(false);
            brightnessThread = new Thread(BrightnessLoop);
            brightnessThread.IsBackground = true;
            brightnessThread.Name = "GoosePlusBrightness";
            brightnessThread.Start();
        }

        private void BrightnessLoop()
        {
            ManagementObject wmiSet = null;
            IntPtr ddcHandle = IntPtr.Zero;
            uint ddcMin = 0;
            uint ddcMax = 100;

            try
            {
                ManagementScope scope = new ManagementScope("root\\wmi");
                scope.Connect();

                try
                {
                    using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT CurrentBrightness FROM WmiMonitorBrightness")))
                    {
                        foreach (ManagementObject monitor in searcher.Get())
                        {
                            object value = monitor["CurrentBrightness"];
                            if (value != null)
                            {
                                brightnessCurrent = Convert.ToInt32(value);
                                brightnessAvailable = true;
                            }
                            monitor.Dispose();
                            break;
                        }
                    }
                }
                catch
                {
                }

                if (brightnessAvailable)
                {
                    try
                    {
                        ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM WmiMonitorBrightnessMethods"));
                        foreach (ManagementObject monitor in searcher.Get())
                        {
                            wmiSet = monitor;
                            break;
                        }
                    }
                    catch
                    {
                        wmiSet = null;
                    }
                }

                if (wmiSet == null)
                {
                    TryInitDdc(ref ddcHandle, ref ddcMin, ref ddcMax);
                }
            }
            catch
            {
            }

            while (true)
            {
                brightnessWake.WaitOne();
                Thread.Sleep(30);

                int target = brightnessTarget;
                if (target < 0)
                {
                    continue;
                }

                if (wmiSet != null)
                {
                    try
                    {
                        wmiSet.InvokeMethod("WmiSetBrightness", new object[] { 0u, (byte)target });
                        brightnessCurrent = target;
                    }
                    catch
                    {
                    }
                }
                else if (ddcHandle != IntPtr.Zero)
                {
                    try
                    {
                        uint value = ddcMin + (uint)((ddcMax - ddcMin) * target / 100);
                        SetMonitorBrightness(ddcHandle, value);
                        brightnessCurrent = target;
                    }
                    catch
                    {
                    }
                }
            }
        }

        private void TryInitDdc(ref IntPtr handle, ref uint min, ref uint max)
        {
            try
            {
                IntPtr monitor = MonitorFromPoint(new POINT(), 1);
                if (monitor == IntPtr.Zero)
                {
                    return;
                }

                uint count;
                if (!GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out count) || count == 0)
                {
                    return;
                }

                PHYSICAL_MONITOR[] monitors = new PHYSICAL_MONITOR[count];
                if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, monitors))
                {
                    return;
                }

                for (int i = 0; i < monitors.Length; i++)
                {
                    uint currentMin;
                    uint current;
                    uint currentMax;
                    if (GetMonitorBrightness(monitors[i].hPhysicalMonitor, out currentMin, out current, out currentMax) && currentMax > currentMin)
                    {
                        handle = monitors[i].hPhysicalMonitor;
                        min = currentMin;
                        max = currentMax;
                        brightnessCurrent = (int)((current - currentMin) * 100 / (currentMax - currentMin));
                        brightnessAvailable = true;
                        return;
                    }
                }
            }
            catch
            {
            }
        }

        private void ChangeBrightness(int delta)
        {
            int baseLevel = brightnessCurrent >= 0 ? brightnessCurrent : 50;
            int target = baseLevel + delta;
            if (target < 0)
            {
                target = 0;
            }
            else if (target > 100)
            {
                target = 100;
            }

            brightnessTarget = target;
            brightnessCurrent = target;
            ShowFeedback(FeedbackKind.Brightness, target / 100f);
            try
            {
                brightnessWake.Set();
            }
            catch
            {
            }
        }

        // ------------------------------------------------------------------
        // Animation de retour
        // ------------------------------------------------------------------

        private void ShowFeedback(FeedbackKind kind, float level)
        {
            feedbackKind = kind;
            feedbackLevel = SamMath.Clamp(level, 0f, 1f);
            feedbackStartTime = Time.time;
            feedbackUntil = Time.time + FeedbackDuration;
        }

        private void EnsureFeedbackResources()
        {
            if (feedbackFont != null)
            {
                return;
            }
            feedbackFont = new Font("Segoe UI", 8f, FontStyle.Bold, GraphicsUnit.Point);
            feedbackBackBrush = new SolidBrush(Color.FromArgb(215, 25, 25, 32));
            feedbackTrackBrush = new SolidBrush(Color.FromArgb(255, 70, 70, 82));
            feedbackVolumeBrush = new SolidBrush(Color.FromArgb(255, 90, 200, 255));
            feedbackBrightnessBrush = new SolidBrush(Color.FromArgb(255, 255, 190, 70));
            feedbackTextBrush = new SolidBrush(Color.FromArgb(255, 240, 240, 245));
            feedbackIconBrush = new SolidBrush(Color.FromArgb(255, 240, 240, 245));
            feedbackBorderPen = new Pen(Color.FromArgb(230, 120, 120, 135), 1f);
            feedbackIconPen = new Pen(Color.FromArgb(255, 240, 240, 245), 1.5f);
            speakerPoints = new Point[4];
            percentLabels = new string[101];
            for (int i = 0; i <= 100; i++)
            {
                percentLabels[i] = i + "%";
            }
        }

        private void PostRender(GooseEntity g, Graphics gfx)
        {
            if (feedbackKind == FeedbackKind.None || Time.time > feedbackUntil || g == null || gfx == null)
            {
                return;
            }

            try
            {
                EnsureFeedbackResources();

                feedbackDisplayed = SamMath.Lerp(feedbackDisplayed, feedbackLevel, 0.22f);

                const float width = 170f;
                const float height = 46f;
                float age = Time.time - feedbackStartTime;
                float pop = (float)Math.Sin(Math.Min(age / 0.22f, 1f) * Math.PI) * 5f;
                float x = g.rig.bodyCenter.x - width * 0.5f;
                float y = g.rig.bodyCenter.y - 120f - pop;

                Rectangle bounds = SystemInformation.VirtualScreen;
                if (x < bounds.Left + 4f)
                {
                    x = bounds.Left + 4f;
                }
                if (y < bounds.Top + 4f)
                {
                    y = bounds.Top + 4f;
                }
                if (x + width > bounds.Right - 4f)
                {
                    x = bounds.Right - 4f - width;
                }
                if (y + height > bounds.Bottom - 4f)
                {
                    y = bounds.Bottom - 4f - height;
                }

                gfx.FillRectangle(feedbackBackBrush, x, y, width, height);
                gfx.DrawRectangle(feedbackBorderPen, x, y, width, height);

                float centerY = y + height * 0.5f;
                if (feedbackKind == FeedbackKind.Volume)
                {
                    DrawSpeakerIcon(gfx, x + 12f, centerY);
                }
                else
                {
                    DrawSunIcon(gfx, x + 19f, centerY);
                }

                float barX = x + 44f;
                float barWidth = width - 44f - 12f;
                float barY = y + height - 16f;
                gfx.FillRectangle(feedbackTrackBrush, barX, barY, barWidth, 8f);
                gfx.FillRectangle(
                    feedbackKind == FeedbackKind.Volume ? feedbackVolumeBrush : feedbackBrightnessBrush,
                    barX,
                    barY,
                    barWidth * feedbackDisplayed,
                    8f);

                string label = feedbackKind == FeedbackKind.Volume ? "SON" : "LUMIERE";
                gfx.DrawString(label, feedbackFont, feedbackTextBrush, barX, y + 7f);

                int percent = (int)Math.Round(feedbackLevel * 100f);
                if (percent < 0)
                {
                    percent = 0;
                }
                else if (percent > 100)
                {
                    percent = 100;
                }
                float percentWidth = gfx.MeasureString(percentLabels[percent], feedbackFont).Width;
                gfx.DrawString(percentLabels[percent], feedbackFont, feedbackTextBrush, x + width - 10f - percentWidth, y + 7f);
            }
            catch
            {
            }
        }

        private void DrawSpeakerIcon(Graphics gfx, float x, float centerY)
        {
            speakerPoints[0] = new Point((int)x, (int)(centerY - 5f));
            speakerPoints[1] = new Point((int)x, (int)(centerY + 5f));
            speakerPoints[2] = new Point((int)(x + 10f), (int)(centerY + 11f));
            speakerPoints[3] = new Point((int)(x + 10f), (int)(centerY - 11f));
            gfx.FillPolygon(feedbackIconBrush, speakerPoints);
            gfx.DrawArc(feedbackIconPen, x + 10f, centerY - 8f, 9f, 16f, -55f, 110f);
            gfx.DrawArc(feedbackIconPen, x + 13f, centerY - 11f, 14f, 22f, -55f, 110f);
        }

        private void DrawSunIcon(Graphics gfx, float cx, float cy)
        {
            gfx.FillEllipse(feedbackIconBrush, cx - 5f, cy - 5f, 10f, 10f);
            for (int i = 0; i < 8; i++)
            {
                double angle = i * Math.PI / 4.0;
                float dx = (float)Math.Cos(angle);
                float dy = (float)Math.Sin(angle);
                gfx.DrawLine(feedbackIconPen, cx + dx * 7f, cy + dy * 7f, cx + dx * 10.5f, cy + dy * 10.5f);
            }
        }

        // ------------------------------------------------------------------
        // Configuration
        // ------------------------------------------------------------------

        private void CheckConfigFile()
        {
            if (Time.time < nextConfigCheckTime)
            {
                return;
            }
            nextConfigCheckTime = Time.time + ConfigCheckInterval;
            LoadConfig(force: false);
        }

        private void LoadConfig(bool force)
        {
            try
            {
                if (configPath == null)
                {
                    string dir = API.Helper.getModDirectory.Invoke((IMod)(object)this);
                    configPath = Path.Combine(dir, ConfigFileName);
                }

                if (!File.Exists(configPath))
                {
                    File.WriteAllText(configPath, DefaultConfig);
                    lastConfigWriteTime = DateTime.MinValue;
                }

                DateTime writeTime = File.GetLastWriteTime(configPath);
                if (!force && writeTime == lastConfigWriteTime)
                {
                    return;
                }
                lastConfigWriteTime = writeTime;

                string[] lines = File.ReadAllLines(configPath);
                foreach (string rawLine in lines)
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                    {
                        continue;
                    }
                    int equalIndex = line.IndexOf('=');
                    if (equalIndex <= 0)
                    {
                        continue;
                    }
                    string key = line.Substring(0, equalIndex).Trim();
                    string value = line.Substring(equalIndex + 1).Trim();

                    if (key.Equals("HonkCooldownSeconds", StringComparison.OrdinalIgnoreCase))
                    {
                        float parsed;
                        if (TryParseFloat(value, out parsed))
                        {
                            honkCooldown = SamMath.Clamp(parsed, 0f, 120f);
                        }
                    }
                    else if (key.Equals("RapidChaseHonks", StringComparison.OrdinalIgnoreCase))
                    {
                        bool parsedBool;
                        if (bool.TryParse(value, out parsedBool))
                        {
                            rapidChaseHonks = parsedBool;
                        }
                    }
                    else if (key.Equals("ChaseHonkIntervalSeconds", StringComparison.OrdinalIgnoreCase))
                    {
                        float parsed;
                        if (TryParseFloat(value, out parsed))
                        {
                            chaseHonkInterval = SamMath.Clamp(parsed, 0.05f, 5f);
                        }
                    }
                    else if (key.Equals("ChaseMinDistance", StringComparison.OrdinalIgnoreCase))
                    {
                        float parsed;
                        if (TryParseFloat(value, out parsed))
                        {
                            chaseMinDistance = SamMath.Clamp(parsed, 0f, 4000f);
                        }
                    }
                    else if (key.Equals("VolumeHotkeys", StringComparison.OrdinalIgnoreCase))
                    {
                        bool parsedBool;
                        if (bool.TryParse(value, out parsedBool))
                        {
                            volumeHotkeys = parsedBool;
                        }
                    }
                    else if (key.Equals("VolumeStepPercent", StringComparison.OrdinalIgnoreCase))
                    {
                        float parsed;
                        if (TryParseFloat(value, out parsed))
                        {
                            volumeStep = SamMath.Clamp(parsed, 1f, 25f) / 100f;
                        }
                    }
                    else if (key.Equals("BrightnessHotkeys", StringComparison.OrdinalIgnoreCase))
                    {
                        bool parsedBool;
                        if (bool.TryParse(value, out parsedBool))
                        {
                            brightnessHotkeys = parsedBool;
                        }
                    }
                    else if (key.Equals("BrightnessStepPercent", StringComparison.OrdinalIgnoreCase))
                    {
                        float parsed;
                        if (TryParseFloat(value, out parsed))
                        {
                            brightnessStep = (int)SamMath.Clamp(parsed, 1f, 25f);
                        }
                    }
                    else if (key.Equals("HotkeysNearGooseOnly", StringComparison.OrdinalIgnoreCase))
                    {
                        bool parsedBool;
                        if (bool.TryParse(value, out parsedBool))
                        {
                            hotkeysNearGooseOnly = parsedBool;
                        }
                    }
                    else if (key.Equals("HotkeyRadius", StringComparison.OrdinalIgnoreCase))
                    {
                        float parsed;
                        if (TryParseFloat(value, out parsed))
                        {
                            hotkeyRadius = SamMath.Clamp(parsed, 40f, 2000f);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static bool TryParseFloat(string value, out float result)
        {
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
            {
                return true;
            }
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out result))
            {
                return true;
            }
            return float.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out result);
        }

        // ------------------------------------------------------------------
        // Interop CoreAudio
        // ------------------------------------------------------------------

        [ComImport]
        [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorComObject
        {
        }

        [ComImport]
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig]
            int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);

            [PreserveSig]
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
        }

        [ComImport]
        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig]
            int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object endpoint);
        }

        [ComImport]
        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            [PreserveSig]
            int RegisterControlChangeNotify(IntPtr notify);

            [PreserveSig]
            int UnregisterControlChangeNotify(IntPtr notify);

            [PreserveSig]
            int GetChannelCount(out uint channelCount);

            [PreserveSig]
            int SetMasterVolumeLevel(float levelDb, IntPtr eventContext);

            [PreserveSig]
            int SetMasterVolumeLevelScalar(float level, IntPtr eventContext);

            [PreserveSig]
            int GetMasterVolumeLevel(out float levelDb);

            [PreserveSig]
            int GetMasterVolumeLevelScalar(out float level);
        }

        // ------------------------------------------------------------------
        // Interop DDC/CI
        // ------------------------------------------------------------------

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szPhysicalMonitorDescription;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT point, uint flags);

        [DllImport("dxva2.dll")]
        private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);

        [DllImport("dxva2.dll")]
        private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, [Out] PHYSICAL_MONITOR[] monitors);

        [DllImport("dxva2.dll")]
        private static extern bool GetMonitorBrightness(IntPtr monitor, out uint min, out uint current, out uint max);

        [DllImport("dxva2.dll")]
        private static extern bool SetMonitorBrightness(IntPtr monitor, uint value);
    }
}
