using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using GooseShared;
using SamEngine;

namespace VitesseEtCage
{
    public class ModEntryPoint : IMod
    {
        private const int VK_K = 75;

        private string modDir;

        private string speedFile;

        private DateTime lastWriteTime = DateTime.MinValue;

        private float nextFileCheckTime = 0f;

        private float multiplier = 1f;

        private bool baseCaptured;

        private float baseWalk;

        private float baseRun;

        private float baseCharge;

        private float baseAccelNormal;

        private float baseAccelCharged;

        private bool caged;

        private bool kWasDown;

        private Vector2 cagePos;

        // Les deux stylos sont crees une seule fois au lieu d'etre alloues a chaque frame.
        private Pen cageOuterPen;

        private Pen cageInnerPen;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        void IMod.Init()
        {
            InjectionPoints.PreTickEvent += PreTick;
            InjectionPoints.PostTickEvent += PostTick;
            InjectionPoints.PostRenderEvent += PostRender;
        }

        private void EnsureDir()
        {
            if (modDir != null)
            {
                return;
            }
            try
            {
                modDir = API.Helper.getModDirectory.Invoke((IMod)(object)this);
            }
            catch
            {
                modDir = ".";
            }
            speedFile = Path.Combine(modDir, "vitesse.txt");
            try
            {
                if (!File.Exists(speedFile))
                {
                    File.WriteAllText(speedFile, "# Edite ce fichier pendant le jeu, la vitesse change tout de suite." + Environment.NewLine + "# 1 = normal, 2 = deux fois plus vite, 0.5 = deux fois moins vite." + Environment.NewLine + "Vitesse=1.0" + Environment.NewLine);
                }
                ReloadSpeedFile(force: true);
            }
            catch
            {
            }
        }

        private void CheckSpeedFile()
        {
            if (!(Time.time < nextFileCheckTime))
            {
                nextFileCheckTime = Time.time + 0.5f;
                ReloadSpeedFile(force: false);
            }
        }

        private void ReloadSpeedFile(bool force)
        {
            if (speedFile == null)
            {
                return;
            }
            try
            {
                if (!File.Exists(speedFile))
                {
                    return;
                }
                DateTime dateTime = File.GetLastWriteTime(speedFile);
                if (!force && dateTime == lastWriteTime)
                {
                    return;
                }
                lastWriteTime = dateTime;
                string[] array = File.ReadAllLines(speedFile);
                foreach (string text in array)
                {
                    string text2 = text.Trim();
                    if (text2.Length == 0 || text2.StartsWith("#") || text2.StartsWith(";"))
                    {
                        continue;
                    }
                    string text3 = text2;
                    int num = text2.IndexOf('=');
                    if (num >= 0)
                    {
                        string text4 = text2.Substring(0, num).Trim();
                        if (!text4.Equals("vitesse", StringComparison.OrdinalIgnoreCase) && !text4.Equals("speed", StringComparison.OrdinalIgnoreCase) && !text4.Equals("multiplier", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        text3 = text2.Substring(num + 1);
                    }
                    if (TryParseFloat(text3.Trim(), out var result))
                    {
                        multiplier = SamMath.Clamp(result, 0.05f, 20f);
                    }
                }
            }
            catch
            {
            }
        }

        private static bool TryParseFloat(string s, out float result)
        {
            if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
            {
                return true;
            }
            if (float.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out result))
            {
                return true;
            }
            return float.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out result);
        }

        private void ApplySpeed(GooseEntity g)
        {
            if (!baseCaptured)
            {
                baseWalk = g.parameters.WalkSpeed;
                baseRun = g.parameters.RunSpeed;
                baseCharge = g.parameters.ChargeSpeed;
                baseAccelNormal = g.parameters.AccelerationNormal;
                baseAccelCharged = g.parameters.AccelerationCharged;
                baseCaptured = true;
            }
            g.parameters.WalkSpeed = baseWalk * multiplier;
            g.parameters.RunSpeed = baseRun * multiplier;
            g.parameters.ChargeSpeed = baseCharge * multiplier;
            g.parameters.AccelerationNormal = baseAccelNormal * multiplier;
            g.parameters.AccelerationCharged = baseAccelCharged * multiplier;
        }

        private void LockCage(GooseEntity g)
        {
            g.position = cagePos;
            g.targetPos = cagePos;
            g.velocity = Vector2.zero;
            g.currentSpeed = 0f;
            g.currentAcceleration = 0f;
            g.extendingNeck = false;
        }

        private void HandleKey(GooseEntity g)
        {
            bool flag = (GetAsyncKeyState(75) & 0x8000) != 0;
            if (flag && !kWasDown)
            {
                caged = !caged;
                if (caged)
                {
                    cagePos = g.position;
                    g.velocity = Vector2.zero;
                }
                else
                {
                    g.velocity = Vector2.zero;
                    try
                    {
                        API.Goose.setTaskRoaming.Invoke(g);
                    }
                    catch
                    {
                    }
                    try
                    {
                        API.Goose.setSpeed.Invoke(g, GooseEntity.SpeedTiers.Walk);
                    }
                    catch
                    {
                    }
                }
                try
                {
                    API.Goose.playHonckSound.Invoke();
                }
                catch
                {
                }
            }
            kWasDown = flag;
        }

        private void PreTick(GooseEntity g)
        {
            EnsureDir();
            CheckSpeedFile();
            HandleKey(g);
            if (caged)
            {
                LockCage(g);
            }
        }

        private void PostTick(GooseEntity g)
        {
            ApplySpeed(g);
            if (caged)
            {
                LockCage(g);
            }
        }

        private void PostRender(GooseEntity g, Graphics gfx)
        {
            if (!caged)
            {
                return;
            }
            try
            {
                float x = g.rig.bodyCenter.x;
                float y = g.rig.bodyCenter.y;
                float num = x - 62f;
                float num2 = x + 62f;
                float num3 = y - 70f;
                float num4 = y + 34f;

                if (cageOuterPen == null)
                {
                    cageOuterPen = new Pen(Color.FromArgb(190, 60, 60, 70), 4f);
                }
                if (cageInnerPen == null)
                {
                    cageInnerPen = new Pen(Color.FromArgb(150, 80, 80, 92), 2f);
                }

                for (float num5 = num + 14f; num5 < num2; num5 += 14f)
                {
                    gfx.DrawLine(cageInnerPen, num5, num3, num5, num4);
                }
                gfx.DrawLine(cageInnerPen, num, num3 + (num4 - num3) * 0.5f, num2, num3 + (num4 - num3) * 0.5f);
                gfx.DrawRectangle(cageOuterPen, num, num3, num2 - num, num4 - num3);
            }
            catch
            {
            }
        }
    }
}
