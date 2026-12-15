using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using DefaultMod;
using GooseShared;
using SamEngine;

namespace OnePunchGoose
{
    public class ModEntryPoint : IMod
    {
        private ParticleEngine TEST = new ParticleEngine(new Vector2(400f, 240f));

        // Les index de taches sont mis en cache une fois au lieu d'etre demandes a chaque tick.
        private int nabMouseTaskIndex = -1;

        private int customMouseNabTaskIndex = -1;

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(Keys vKey);

        void IMod.Init()
        {
            Config.LoadConfig();
            nabMouseTaskIndex = API.TaskDatabase.getTaskIndexByID.Invoke("NabMouse");
            customMouseNabTaskIndex = API.TaskDatabase.getTaskIndexByID.Invoke("CustomMouseNab");
            InjectionPoints.PostTickEvent += PostTick;
            InjectionPoints.PreRenderEvent += preRenderEvent;
        }

        public static double radians(double angle)
        {
            return Math.PI / 180.0 * angle;
        }

        public void preRenderEvent(GooseEntity goose, Graphics g)
        {
            if (goose.currentTask == customMouseNabTaskIndex)
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                FollowMouseLowAccelerationTask.ChangeColorTaskData changeColorTaskData = (FollowMouseLowAccelerationTask.ChangeColorTaskData)goose.currentTaskData;
                Vector2 val = new Vector2((float)Math.Cos(radians(changeColorTaskData.dir)), (float)Math.Sin(radians(changeColorTaskData.dir)));
                if (changeColorTaskData.ONEPUNCH)
                {
                    goose.direction = changeColorTaskData.dir;
                    if (Config.settings.EnableParticle)
                    {
                        TEST.Velocity = val * Config.settings.ParticleVelocity;
                        TEST.VelocityAngle = 1f / changeColorTaskData.dir;
                        TEST.Size = Config.settings.ParticlesSize;
                        TEST.EmitterLocation = goose.rig.head2EndPoint;
                        TEST.Update();
                        TEST.Draw(g);
                    }
                }
            }
            else if (Config.settings.EnableParticle)
            {
                TEST.EmitterLocation = goose.rig.head2EndPoint;
                TEST.Stop();
                TEST.Draw(g);
            }
        }

        public void LinearSmoothMove(Point newPosition, int steps)
        {
            Point position = Cursor.Position;
            PointF value = position;
            PointF pointF = new PointF(newPosition.X - position.X, newPosition.Y - position.Y);
            pointF.X /= steps;
            pointF.Y /= steps;
            for (int i = 0; i < steps; i++)
            {
                value = new PointF(value.X + pointF.X, value.Y + pointF.Y);
                Cursor.Position = Point.Round(value);
                Thread.Sleep(10);
            }
            Cursor.Position = newPosition;
        }

        public void PostTick(GooseEntity g)
        {
            if (g.currentTask == nabMouseTaskIndex)
            {
                API.Goose.setCurrentTaskByID.Invoke(g, "CustomMouseNab", false);
            }
            if (g.currentTask != customMouseNabTaskIndex)
            {
                return;
            }

            FollowMouseLowAccelerationTask.ChangeColorTaskData data = (FollowMouseLowAccelerationTask.ChangeColorTaskData)g.currentTaskData;
            // Un seul thread de coup de poing par ONEPUNCH, au lieu d'un nouveau thread a chaque tick.
            if (data.ONEPUNCH && !data.punchStarted)
            {
                data.punchStarted = true;
                new Thread((ThreadStart)delegate
                {
                    Vector2 val = new Vector2((float)Cursor.Position.X, (float)Cursor.Position.Y);
                    Vector2 val2 = new Vector2((float)Math.Cos(radians(data.dir)), (float)Math.Sin(radians(data.dir)));
                    LinearSmoothMove(new Point((int)(val2.x + val.x), (int)(val2.y + val.y)), 20);
                    Thread.Sleep(1802);
                    API.Goose.setTaskRoaming.Invoke(g);
                    LinearSmoothMove(new Point((int)(val2.x * 2000f + val.x), (int)(val2.y * 2000f + val.y)), 20);
                }).Start();
            }
        }
    }
}
