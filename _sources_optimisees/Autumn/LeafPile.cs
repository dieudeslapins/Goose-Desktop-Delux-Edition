using System;
using System.Drawing;
using GooseShared;
using SamEngine;

public class LeafPile
{
    public struct Leaf
    {
        public Vector2 curPosPlanar;

        public float curPosZ;

        public Vector2 velPlanar;

        public float velZ;

        public Vector2 GetScreenOffset(float zScale = 1f)
        {
            return curPosPlanar + new Vector2(0f, (0f - curPosZ) * zScale * 0.6f);
        }
    }

    public static Brush ShadowBrush;

    public const float LIFETIME_AFTER_KICKED = 10f;

    private const int LEAVES_PER_PILE_MAX = 128;

    private const float RENDER_Z_SCALE_VERTICAL = 0.6f;

    private const float GRAVITY = -900f;

    private const float LEAF_RENDERRAD_W = 5f;

    private const float KICK_MIN_VERT_VEL = 10f;

    private const float KICK_MAX_VERT_VEL = 500f;

    private const float MAX_VEL_XY = 200f;

    public Vector2 pos;

    public float rad;

    public float timeSinceKicked = -1f;

    public Leaf[] leaves = new Leaf[128];

    private float timeCreated;

    private Brush[] leafBrushes = new Brush[4]
    {
        new SolidBrush(Color.FromArgb(255, 208, 122, 45)),
        new SolidBrush(Color.FromArgb(255, 234, 198, 54)),
        new SolidBrush(Color.FromArgb(255, 172, 193, 79)),
        new SolidBrush(Color.FromArgb(255, 208, 87, 64))
    };

    private const float SPAWN_ANIM_LENGTH = 1f;

    public void Init(Vector2 position, float radius, float height)
    {
        pos = position;
        rad = radius;
        timeSinceKicked = -1f;
        timeCreated = Time.time;
        for (int i = 0; i < leaves.Length; i++)
        {
            Vector2 val = RandomInUnitCircle();
            float num = SamMath.RandomRange(0f, 1f);
            num *= num;
            leaves[i].curPosZ = num * height;
            leaves[i].curPosPlanar = val * radius * (1f - num) * new Vector2(1f, 0.6f);
            leaves[i].velPlanar = Vector2.zero;
            leaves[i].velZ = 0f;
        }
        // Le calcul de distance et les minima/maxima de l'original n'etaient jamais utilises.
    }

    private static Vector2 RandomInUnitCircle()
    {
        float num = SamMath.RandomRange(0f, 360f);
        float num2 = SamMath.RandomRange(0f, 1f);
        return new Vector2(num2 * (float)Math.Cos(num), num2 * (float)Math.Sin(num));
    }

    public void Kick(Vector2 kickVelocity, Vector2 goosePos, float gooseSpeedPercentage)
    {
        timeSinceKicked = Time.time;
        float num = SamMath.Lerp(0.6f, 1.1f, gooseSpeedPercentage);
        Vector2 normalizedKick = Vector2.Normalize(kickVelocity);
        for (int i = 0; i < leaves.Length; i++)
        {
            Vector2 val = Vector2.Normalize(leaves[i].curPosPlanar);
            float num2 = 1f - Math.Abs(Vector2.Dot(val, normalizedKick));
            Vector2 val2 = val * SamMath.RandomRange(0f, 200f);
            val2 += val * num2 * 200f * 0.2f;
            val2 = Vector2.Lerp(val2, kickVelocity, 0.3f);
            float num3 = SamMath.RandomRange(10f, 500f);
            num3 *= SamMath.Lerp(0.9f, 1.1f, num2);
            leaves[i].velPlanar = val2 * num;
            leaves[i].velZ = num3 * num;
        }
    }

    public void TickLeaves(GooseEntity g)
    {
        if (timeSinceKicked > 0f)
        {
            for (int i = 0; i < leaves.Length; i++)
            {
                ref Leaf leaf = ref leaves[i];
                leaf.curPosPlanar += leaf.velPlanar * (1f / 120f);
                leaf.curPosZ += leaf.velZ * (1f / 120f);
                leaf.velZ += -7.5000005f;
                if (leaf.curPosZ < 0f)
                {
                    leaf.curPosZ = 0f;
                    leaf.velZ *= -0.3f;
                    leaf.velPlanar *= 0.2f;
                }
            }
        }
        else if (Vector2.Distance(g.position, pos) < rad + 4f)
        {
            float walkSpeed = g.parameters.WalkSpeed;
            float chargeSpeed = g.parameters.ChargeSpeed;
            float gooseSpeedPercentage = (Vector2.Magnitude(g.velocity) - walkSpeed) / (chargeSpeed - walkSpeed);
            Kick(g.velocity, g.position, gooseSpeedPercentage);
        }
    }

    public void RenderLeaves(Graphics g, Vector2 goosePos, bool renderAboveGoose)
    {
        float num = 0f;
        float num2 = 8f;
        float num3 = 2f;
        float num4 = Easings.easeOutBounce(SamMath.Clamp(SamMath.Clamp((Time.time - timeCreated) / 1f, 0f, 1f), 0f, 1f));
        if (timeSinceKicked > 0f)
        {
            float num5 = Time.time - timeSinceKicked;
            _ = num5 / num2;
            num = SamMath.Clamp((num5 - num2) / num3, 0f, 1f);
        }

        RectangleF clip = g.VisibleClipBounds;
        clip.Inflate(32f, 32f);

        if (!renderAboveGoose)
        {
            float num6 = (1f - num) * num4 * rad;
            if (num6 > 0f)
            {
                float shadowX = pos.x - num6;
                float shadowY = pos.y - num6 * 0.6f;
                float shadowW = num6 * 2f;
                float shadowH = shadowW * 0.6f;
                if (shadowX + shadowW >= clip.Left && shadowX <= clip.Right && shadowY + shadowH >= clip.Top && shadowY <= clip.Bottom)
                {
                    g.FillEllipse(ShadowBrush, shadowX, shadowY, shadowW, shadowH);
                }
            }
        }

        for (int i = 0; i < leaves.Length; i++)
        {
            if (((leaves[i].curPosPlanar.y < goosePos.y) & (leaves[i].curPosZ > 25f)) != renderAboveGoose)
            {
                continue;
            }
            float num7 = 5f + 5f * leaves[i].curPosZ / 900f;
            num7 *= 1f - num;
            num7 *= num4;
            if (num7 <= 0f)
            {
                continue;
            }
            float num8 = num7 * 2f;
            float ellipseH = num8 * 0.6f;
            Vector2 val = leaves[i].GetScreenOffset(num4) + pos;
            float left = val.x - num7;
            float top = val.y - num7;
            // Culling : ne dessine pas les feuilles hors de l'ecran.
            if (left + num8 < clip.Left || left > clip.Right || top + ellipseH < clip.Top || top > clip.Bottom)
            {
                continue;
            }
            g.FillEllipse(leafBrushes[i % leafBrushes.Length], left, top, num8, ellipseH);
        }
    }
}
