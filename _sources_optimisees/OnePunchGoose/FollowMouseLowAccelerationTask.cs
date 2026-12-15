using System.Media;
using System.Threading;
using System.Windows.Forms;
using GooseShared;
using OnePunchGoose;
using OnePunchGoose.Properties;
using SamEngine;

namespace DefaultMod
{
    internal class FollowMouseLowAccelerationTask : GooseTaskInfo
    {
        public class ChangeColorTaskData : GooseTaskData
        {
            public float timeStarted;

            public float originalAcceleration;

            public bool ONEPUNCH;

            public bool punchStarted;

            public SoundPlayer s1;

            public float dir;
        }

        public FollowMouseLowAccelerationTask()
        {
            base.canBePickedRandomly = false;
            base.shortName = "Custom Nab";
            base.description = "Custom Mouse Nab for the one punch mod.";
            base.taskID = "CustomMouseNab";
        }

        public override GooseTaskData GetNewTaskData(GooseEntity goose)
        {
            ChangeColorTaskData changeColorTaskData = new ChangeColorTaskData();
            changeColorTaskData.timeStarted = Time.time;
            changeColorTaskData.originalAcceleration = goose.currentAcceleration;
            changeColorTaskData.ONEPUNCH = false;
            changeColorTaskData.punchStarted = false;
            changeColorTaskData.s1 = new SoundPlayer(Resources.ONE_PUNCH);
            changeColorTaskData.s1.Load();
            changeColorTaskData.dir = goose.direction;
            return changeColorTaskData;
        }

        public override void RunTask(GooseEntity goose)
        {
            ChangeColorTaskData data = (ChangeColorTaskData)goose.currentTaskData;
            Vector2 val = new Vector2((float)Cursor.Position.X, (float)Cursor.Position.Y);
            goose.currentAcceleration = 30000f;
            goose.targetPos = val - (goose.rig.head2EndPoint - goose.position);
            if (Time.time - data.timeStarted > 7.354f)
            {
                goose.currentAcceleration = data.originalAcceleration;
                data.ONEPUNCH = false;
                data.punchStarted = false;
                API.Goose.setTaskRoaming.Invoke(goose);
            }
            if (!(Vector2.Distance(goose.rig.head2EndPoint, val) < 15f) || data.ONEPUNCH)
            {
                return;
            }
            new Thread((ThreadStart)delegate
            {
                if (Config.settings.EnablePunchFX)
                {
                    data.s1.PlaySync();
                }
            }).Start();
            data.ONEPUNCH = true;
            data.dir = goose.direction;
        }
    }
}
