using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GooseShared;
using SamEngine;

namespace CageCtrl
{
    /// <summary>
    /// Mod "cage" : Ctrl + Maj + clic droit enferme ou libere l'oie.
    /// Pendant la cage, l'oie est bloquee sur place, ne peut plus lancer
    /// de tache agressive (NabMouse / OnePunch) ni sortir de l'ecran.
    /// Un clic gauche maintenu sur la cage permet de la deplacer avec la souris.
    /// </summary>
    public class ModEntryPoint : IMod
    {
        private const int VK_CONTROL = 0x11;
        private const int VK_SHIFT = 0x10;
        private const int VK_RBUTTON = 0x02;

        // Dimensions de la cage autour de la position de l'oie.
        private const float CageHalfWidth = 64f;
        private const float CageTopOffset = 74f;
        private const float CageBottomOffset = 40f;

        // Zone de prise autour de la cage pour commencer le deplacement.
        private const float CageGrabMargin = 10f;

        private bool caged;
        private bool rightWasDown;
        private Vector2 cagePos;
        private int wanderTaskIndex = -1;

        // Deplacement de la cage au clic gauche maintenu.
        private bool dragging;
        private Vector2 dragOffset;

        private Pen cageOuterPen;
        private Pen cageInnerPen;
        private Pen cageDragPen;

        // Acces indirect a GooseConfig.settings.Task_CanAttackMouse (sans reference dure a l'exe).
        private static object gooseSettings;
        private static FieldInfo attackToggleField;
        private static bool attackWasEnabled = true;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        void IMod.Init()
        {
            wanderTaskIndex = API.TaskDatabase.getTaskIndexByID.Invoke("Wander");
            CaptureAttackSetting();

            InjectionPoints.PreTickEvent += PreTick;
            InjectionPoints.PostTickEvent += PostTick;
            InjectionPoints.PostRenderEvent += PostRender;
        }

        private static bool IsKeyDown(int virtualKey)
        {
            return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
        }

        private void HandleHotkey(GooseEntity g)
        {
            bool rightDown = IsKeyDown(VK_RBUTTON);
            bool comboDown = rightDown && IsKeyDown(VK_CONTROL) && IsKeyDown(VK_SHIFT);

            // Front montant du clic droit : un seul basculement par clic.
            if (comboDown && !rightWasDown)
            {
                ToggleCage(g);
            }
            rightWasDown = rightDown;
        }

        private void ToggleCage(GooseEntity g)
        {
            caged = !caged;
            dragging = false;

            try
            {
                // Si l'oie etait en train de tirer la souris, on relache le curseur.
                Cursor.Clip = Rectangle.Empty;
            }
            catch
            {
            }

            if (caged)
            {
                cagePos = g.position;
                SetAttackEnabled(false);
                ForceWander(g);
                LockCage(g);
            }
            else
            {
                g.velocity = Vector2.zero;
                SetAttackEnabled(attackWasEnabled);
                try
                {
                    API.Goose.setSpeed.Invoke(g, GooseEntity.SpeedTiers.Walk);
                }
                catch
                {
                }
                try
                {
                    API.Goose.setTaskRoaming.Invoke(g);
                }
                catch
                {
                }
            }
        }

        private void PreTick(GooseEntity g)
        {
            HandleHotkey(g);

            if (caged)
            {
                // Reaffirme la desactivation des attaques avant le tick du jeu,
                // pour qu'un clic gauche de deplacement ne declenche jamais de morsure.
                EnsureAttackDisabled();
                UpdateDrag();
                ForceWander(g);
                LockCage(g);
            }
        }

        private void UpdateDrag()
        {
            // Prise : clic gauche enfonce dans la zone de la cage.
            if (Input.leftMouseButton.Clicked && IsInsideCage(Input.mouseX, Input.mouseY))
            {
                dragging = true;
                dragOffset = new Vector2(cagePos.x - Input.mouseX, cagePos.y - Input.mouseY);
            }

            if (!dragging)
            {
                return;
            }

            if (Input.leftMouseButton.Held)
            {
                MoveCage(Input.mouseX + dragOffset.x, Input.mouseY + dragOffset.y);
            }
            else
            {
                dragging = false;
            }
        }

        private bool IsInsideCage(float mouseX, float mouseY)
        {
            return mouseX >= cagePos.x - CageHalfWidth - CageGrabMargin
                && mouseX <= cagePos.x + CageHalfWidth + CageGrabMargin
                && mouseY >= cagePos.y - CageTopOffset - CageGrabMargin
                && mouseY <= cagePos.y + CageBottomOffset + CageGrabMargin;
        }

        // Deplace la cage en la gardant entierement visible dans l'ecran virtuel.
        private void MoveCage(float x, float y)
        {
            Rectangle bounds = SystemInformation.VirtualScreen;
            float minX = bounds.Left + CageHalfWidth + 4f;
            float maxX = bounds.Right - CageHalfWidth - 4f;
            float minY = bounds.Top + CageTopOffset + 4f;
            float maxY = bounds.Bottom - CageBottomOffset - 4f;

            if (maxX < minX)
            {
                cagePos.x = bounds.Left + bounds.Width * 0.5f;
            }
            else
            {
                cagePos.x = SamMath.Clamp(x, minX, maxX);
            }

            if (maxY < minY)
            {
                cagePos.y = bounds.Top + bounds.Height * 0.5f;
            }
            else
            {
                cagePos.y = SamMath.Clamp(y, minY, maxY);
            }
        }

        private void PostTick(GooseEntity g)
        {
            if (caged)
            {
                ForceWander(g);
                LockCage(g);
            }
        }

        private void ForceWander(GooseEntity g)
        {
            if (wanderTaskIndex >= 0 && g.currentTask == wanderTaskIndex)
            {
                return;
            }
            try
            {
                API.Goose.setTaskRoaming.Invoke(g);
            }
            catch
            {
            }
        }

        private void LockCage(GooseEntity g)
        {
            g.position = cagePos;
            g.targetPos = cagePos;
            g.velocity = Vector2.zero;
            g.currentSpeed = 0f;
            g.currentAcceleration = 0f;
            g.extendingNeck = false;
            g.canDecelerateImmediately = true;
        }

        private void PostRender(GooseEntity g, Graphics gfx)
        {
            if (!caged)
            {
                return;
            }

            try
            {
                if (cageOuterPen == null)
                {
                    cageOuterPen = new Pen(Color.FromArgb(220, 45, 45, 55), 5f);
                }
                if (cageInnerPen == null)
                {
                    cageInnerPen = new Pen(Color.FromArgb(210, 205, 205, 215), 2f);
                }
                if (cageDragPen == null)
                {
                    cageDragPen = new Pen(Color.FromArgb(235, 255, 190, 70), 5f);
                }

                float left = cagePos.x - CageHalfWidth;
                float right = cagePos.x + CageHalfWidth;
                float top = cagePos.y - CageTopOffset;
                float bottom = cagePos.y + CageBottomOffset;
                float middle = (top + bottom) * 0.5f;

                // Barreaux verticaux.
                for (float x = left + 13f; x < right; x += 13f)
                {
                    gfx.DrawLine(cageInnerPen, x, top, x, bottom);
                }

                // Barreau horizontal central.
                gfx.DrawLine(cageInnerPen, left, middle, right, middle);

                // Cadre de la cage (couleur differente pendant le deplacement).
                Pen framePen = dragging ? cageDragPen : cageOuterPen;
                gfx.DrawRectangle(framePen, left, top, right - left, bottom - top);
            }
            catch
            {
            }
        }

        private static void CaptureAttackSetting()
        {
            try
            {
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type configType = assembly.GetType("GooseDesktop.GooseConfig", false);
                    if (configType == null)
                    {
                        continue;
                    }

                    FieldInfo settingsField = configType.GetField("settings", BindingFlags.Public | BindingFlags.Static);
                    if (settingsField == null)
                    {
                        continue;
                    }

                    gooseSettings = settingsField.GetValue(null);
                    if (gooseSettings == null)
                    {
                        continue;
                    }

                    attackToggleField = gooseSettings.GetType().GetField("Task_CanAttackMouse", BindingFlags.Public | BindingFlags.Instance);
                    if (attackToggleField != null)
                    {
                        attackWasEnabled = (bool)attackToggleField.GetValue(gooseSettings);
                    }
                    return;
                }
            }
            catch
            {
                attackToggleField = null;
            }
        }

        // Verifie a chaque tick que les attaques restent coupees pendant la cage.
        private static void EnsureAttackDisabled()
        {
            if (attackToggleField == null || gooseSettings == null)
            {
                return;
            }
            try
            {
                if ((bool)attackToggleField.GetValue(gooseSettings))
                {
                    attackToggleField.SetValue(gooseSettings, false);
                }
            }
            catch
            {
            }
        }

        private static void SetAttackEnabled(bool enabled)
        {
            if (attackToggleField == null || gooseSettings == null)
            {
                return;
            }
            try
            {
                attackToggleField.SetValue(gooseSettings, enabled);
            }
            catch
            {
            }
        }
    }
}
