internal static class Easings
{
    public static float easeOutBounce(float x)
    {
        float num = 7.5625f;
        float num2 = 2.75f;
        if (x < 1f / num2)
        {
            return num * x * x;
        }
        if (x < 2f / num2)
        {
            return num * (x -= 1.5f / num2) * x + 0.75f;
        }
        if ((double)x < 2.5 / (double)num2)
        {
            return num * (x -= 2.25f / num2) * x + 0.9375f;
        }
        return num * (x -= 2.625f / num2) * x + 63f / 64f;
    }
}
