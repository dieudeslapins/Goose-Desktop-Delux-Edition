using GooseShared;
using SamEngine;

namespace Autumn
{
    internal class ChaseLeafPile : GooseTaskInfo
    {
        public class ChaseLeafPileTaskData : GooseTaskData
        {
            public LeafPile lp;

            public bool hasInited;

            public float timeStarted;
        }

        public ChaseLeafPile()
        {
            base.canBePickedRandomly = true;
            base.shortName = "Chase a leaf pile";
            base.description = "Make the goose run into a leaf pile";
            base.taskID = "Autumn_ChaseLeafPile";
        }

        public override GooseTaskData GetNewTaskData(GooseEntity goose)
        {
            ChaseLeafPileTaskData chaseLeafPileTaskData = new ChaseLeafPileTaskData();
            if (ModEntryPoint.piles.Count > 0)
            {
                chaseLeafPileTaskData.lp = ModEntryPoint.piles[(int)SamMath.RandomRange(0f, (float)ModEntryPoint.piles.Count - 0.01f)];
            }
            chaseLeafPileTaskData.timeStarted = Time.time;
            return chaseLeafPileTaskData;
        }

        public override void RunTask(GooseEntity goose)
        {
            if (ModEntryPoint.piles.Count == 0 || Vector2.Distance(goose.position, goose.targetPos) < 20f)
            {
                API.Goose.setTaskRoaming.Invoke(goose);
                return;
            }
            ChaseLeafPileTaskData chaseLeafPileTaskData = (ChaseLeafPileTaskData)goose.currentTaskData;
            if (!chaseLeafPileTaskData.hasInited)
            {
                Vector2 val = Vector2.Normalize(chaseLeafPileTaskData.lp.pos - goose.position);
                float num = chaseLeafPileTaskData.lp.rad * 4f;
                goose.targetPos = chaseLeafPileTaskData.lp.pos + val * num;
                chaseLeafPileTaskData.hasInited = true;
            }
            API.Goose.setSpeed.Invoke(goose, GooseEntity.SpeedTiers.Charge);
        }
    }
}
