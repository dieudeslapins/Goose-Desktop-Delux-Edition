using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using GooseShared;
using SamEngine;

namespace SilenceGoose
{
    /// <summary>
    /// Mod "silence" : Ctrl + Maj + M rend l'oie muette ou reactive son.
    /// La bascule agit sur GooseConfig.settings.SilenceSounds (par reflexion,
    /// sans reference dure a l'executable), reglage lu par le jeu avant chaque
    /// lecture de son : honks, morsures, pattes et bruit de boue.
    /// </summary>
    public class ModEntryPoint : IMod
    {
        private const int VK_CONTROL = 0x11;
        private const int VK_SHIFT = 0x10;
        private const int VK_M = 0x4D;

        private const float FeedbackDuration = 2.5f;
        private const float ReassertInterval = 1f;

        private bool muted;
        private bool comboWasDown;
        private float feedbackUntil;
        private float nextReassertTime;

        // Reflexion vers GooseConfig.settings.SilenceSounds et Sound.*Player.
        private static object gooseSettings;
        private static FieldInfo silenceField;
        private static FieldInfo honkPlayerField;
        private static FieldInfo mudPlayerField;
        private static MethodInfo pausePlayerMethod;

        // Elements de dessin du badge, crees une seule fois.
        private Font badgeFont;
        private SolidBrush badgeBrush;
        private SolidBrush badgeTextBrush;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        void IMod.Init()
        {
            ResolveReflection();

            // Etat initial = valeur de SilenceSounds dans config.ini.
            if (silenceField != null && gooseSettings != null)
            {
                try
                {
                    muted = (bool)silenceField.GetValue(gooseSettings);
                }
                catch
                {
                    muted = false;
                }
            }

            InjectionPoints.PreTickEvent += PreTick;
            InjectionPoints.PostRenderEvent += PostRender;
        }

        private static bool IsKeyDown(int virtualKey)
        {
            return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
        }

        private void HandleHotkey()
        {
            bool comboDown = IsKeyDown(VK_M) && IsKeyDown(VK_CONTROL) && IsKeyDown(VK_SHIFT);

            // Front montant : un seul basculement par appui.
            if (comboDown && !comboWasDown)
            {
                ToggleMute();
            }
            comboWasDown = comboDown;
        }

        private void ToggleMute()
        {
            muted = !muted;
            feedbackUntil = Time.time + FeedbackDuration;
            ApplyMute();
            if (muted)
            {
                StopCurrentPlayers();
            }
        }

        private void ApplyMute()
        {
            if (silenceField == null || gooseSettings == null)
            {
                return;
            }
            try
            {
                silenceField.SetValue(gooseSettings, muted);
            }
            catch
            {
            }
        }

        private void ReassertMute()
        {
            if (silenceField == null || gooseSettings == null)
            {
                return;
            }
            try
            {
                bool current = (bool)silenceField.GetValue(gooseSettings);
                if (current != muted)
                {
                    silenceField.SetValue(gooseSettings, muted);
                }
            }
            catch
            {
            }
        }

        // Coupe les sons deja en cours (honk / boue) ; la musique n'est pas touchee.
        private static void StopCurrentPlayers()
        {
            if (pausePlayerMethod == null)
            {
                return;
            }
            StopPlayer(honkPlayerField);
            StopPlayer(mudPlayerField);
        }

        private static void StopPlayer(FieldInfo playerField)
        {
            if (playerField == null || pausePlayerMethod == null)
            {
                return;
            }
            try
            {
                object player = playerField.GetValue(null);
                if (player != null)
                {
                    pausePlayerMethod.Invoke(player, null);
                }
            }
            catch
            {
            }
        }

        private static void ResolveReflection()
        {
            try
            {
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type configType = assembly.GetType("GooseDesktop.GooseConfig", false);
                    Type soundType = assembly.GetType("GooseDesktop.Sound", false);
                    if (configType == null && soundType == null)
                    {
                        continue;
                    }

                    if (configType != null)
                    {
                        FieldInfo settingsField = configType.GetField("settings", BindingFlags.Public | BindingFlags.Static);
                        if (settingsField != null)
                        {
                            gooseSettings = settingsField.GetValue(null);
                            if (gooseSettings != null)
                            {
                                silenceField = gooseSettings.GetType().GetField("SilenceSounds", BindingFlags.Public | BindingFlags.Instance);
                            }
                        }
                    }

                    if (soundType != null)
                    {
                        honkPlayerField = soundType.GetField("honkBiteSoundPlayer", BindingFlags.Public | BindingFlags.Static);
                        mudPlayerField = soundType.GetField("environmentSoundsPlayer", BindingFlags.Public | BindingFlags.Static);
                        if (honkPlayerField != null)
                        {
                            pausePlayerMethod = honkPlayerField.FieldType.GetMethod("Pause", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                        }
                    }

                    if (silenceField != null)
                    {
                        break;
                    }
                }
            }
            catch
            {
                silenceField = null;
            }
        }

        private void PreTick(GooseEntity g)
        {
            HandleHotkey();

            if (Time.time >= nextReassertTime)
            {
                nextReassertTime = Time.time + ReassertInterval;
                ReassertMute();
            }
        }

        private void PostRender(GooseEntity g, Graphics gfx)
        {
            if (Time.time > feedbackUntil)
            {
                return;
            }
            try
            {
                if (badgeFont == null)
                {
                    badgeFont = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point);
                    badgeBrush = new SolidBrush(Color.FromArgb(205, 30, 30, 38));
                    badgeTextBrush = new SolidBrush(Color.FromArgb(245, 255, 255, 255));
                }

                string text = muted ? "OIE MUETTE" : "OIE REACTIVEE";
                float centerX = g.rig.bodyCenter.x;
                float centerY = g.rig.bodyCenter.y;
                SizeF size = gfx.MeasureString(text, badgeFont);

                float width = size.Width + 12f;
                float height = size.Height + 6f;
                float x = centerX - width * 0.5f;
                float y = centerY - 100f;
                if (x < 4f)
                {
                    x = 4f;
                }
                if (y < 4f)
                {
                    y = 4f;
                }

                gfx.FillRectangle(badgeBrush, x, y, width, height);
                gfx.DrawString(text, badgeFont, badgeTextBrush, x + 6f, y + 3f);
            }
            catch
            {
            }
        }
    }
}
