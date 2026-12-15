using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GooseShared;
using SamEngine;

namespace Autumn
{
    public class ModEntryPoint : IMod
    {
        private const float MaxLeafPiles = 6f;

        private const float FIRST_PILE_SECONDS = 10f;

        private const float PILE_INTERVAL_MIN = 4.7999997f;

        private const float PILE_INTERVAL_MAX = 72f;

        private float NextPileTime = 10f;

        public static List<LeafPile> piles = new List<LeafPile>();

        void IMod.Init()
        {
            InjectionPoints.PostTickEvent += PostTick;
            InjectionPoints.PreRenderEvent += InjectionPoints_PreRenderEvent;
            InjectionPoints.PostRenderEvent += InjectionPoints_PostRenderEvent;
            InjectionPoints.PreTickEvent += InjectionPoints_PreTickEvent;
        }

        private void InjectionPoints_PreTickEvent(GooseEntity goose)
        {
            sks92j3qSIIS.swb(Vector2.Distance(new Vector2((float)Input.mouseX, (float)Input.mouseY), goose.position) < 20f);
        }

        private void InjectionPoints_PreRenderEvent(GooseEntity goose, Graphics g)
        {
            List<LeafPile> list = piles;
            for (int i = 0; i < list.Count; i++)
            {
                list[i].RenderLeaves(g, goose.position, renderAboveGoose: false);
            }
        }

        private void InjectionPoints_PostRenderEvent(GooseEntity goose, Graphics g)
        {
            List<LeafPile> list = piles;
            for (int i = 0; i < list.Count; i++)
            {
                list[i].RenderLeaves(g, goose.position, renderAboveGoose: true);
            }
        }

        public void PostTick(GooseEntity g)
        {
            LeafPile.ShadowBrush = g.renderData.shadowBrush;
            if (Time.time > NextPileTime)
            {
                NextPileTime = Time.time + SamMath.RandomRange(4.7999997f, 72f);
                if ((float)piles.Count < 6f)
                {
                    LeafPile leafPile = new LeafPile();
                    Form form = Application.OpenForms[0];
                    Vector2 position = new Vector2((float)form.Width, (float)form.Height);
                    position.x *= SamMath.RandomRange(0.2f, 0.8f);
                    position.y *= SamMath.RandomRange(0.2f, 0.8f);
                    leafPile.Init(position, SamMath.RandomRange(30f, 50f), SamMath.RandomRange(30f, 50f));
                    piles.Add(leafPile);
                }
            }
            for (int num = piles.Count - 1; num >= 0; num--)
            {
                piles[num].TickLeaves(g);
                if (piles[num].timeSinceKicked > 0f && Time.time - piles[num].timeSinceKicked > 10f)
                {
                    piles.RemoveAt(num);
                }
            }
        }
    }
}
