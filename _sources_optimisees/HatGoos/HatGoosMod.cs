using System;
using System.Drawing;
using System.IO;
using GooseShared;
using Nett;
using SamEngine;

namespace HatGoos
{
    public class HatGoosMod : IMod
    {
        private Config config = null;

        private Bitmap hatImage = null;

        // Tableau reutilise a chaque frame : plus d'allocation ni de LINQ dans le rendu.
        private readonly Point[] hatPoints = new Point[3];

        public void Init()
        {
            InjectionPoints.PostModsLoaded += PostModsLoaded;
            InjectionPoints.PostRenderEvent += PostRenderEvent;
        }

        private void PostModsLoaded()
        {
            string text = Path.Combine(API.Helper.getModDirectory.Invoke((IMod)(object)this), "config.toml");
            if (File.Exists(text))
            {
                config = Toml.ReadFile<Config>(text);
            }
            else
            {
                config = new Config();
            }
            if (config.HatMode == Config.HatType.Custom && !File.Exists(config.CustomHatPath))
            {
                config.HatMode = Config.HatType.Default;
            }
            Toml.WriteFile(config, text);
            switch (config.HatMode)
            {
            case Config.HatType.None:
                hatImage = new Bitmap(1, 1);
                hatImage.SetPixel(0, 0, Color.Transparent);
                break;
            case Config.HatType.Default:
                hatImage = Resources.Default;
                break;
            case Config.HatType.Custom:
                try
                {
                    hatImage = new Bitmap(config.CustomHatPath);
                    break;
                }
                catch
                {
                    hatImage = null;
                    break;
                }
            }
        }

        private void PostRenderEvent(GooseEntity goose, Graphics g)
        {
            if (hatImage == null || config == null)
            {
                return;
            }

            float direction = goose.direction + 90f;
            float headX = goose.rig.neckHeadPoint.x;
            float headY = goose.rig.neckHeadPoint.y;
            float num = 7f * config.HatPosition;
            float num2 = 15f * config.HorizontalSize / 2f;
            float num3 = (float)hatImage.Height / (float)hatImage.Width * num2 * 2f;

            double radians = (double)direction * (Math.PI / 180.0);
            float sin = (float)Math.Sin(radians);
            float cos = (float)Math.Cos(radians);

            SetRotatedPoint(0, 0f - num2, num + num3, sin, cos, headX, headY);
            SetRotatedPoint(1, num2, num + num3, sin, cos, headX, headY);
            SetRotatedPoint(2, 0f - num2, num, sin, cos, headX, headY);

            g.DrawImage(hatImage, hatPoints);
        }

        private void SetRotatedPoint(int index, float x, float y, float sin, float cos, float headX, float headY)
        {
            hatPoints[index] = new Point(
                (int)(x * cos - y * sin + headX),
                (int)(y * cos + x * sin + headY));
        }

        private static float Sin(float deg)
        {
            return (float)Math.Sin((double)deg * (Math.PI / 180.0));
        }

        private static float Cos(float deg)
        {
            return (float)Math.Cos((double)deg * (Math.PI / 180.0));
        }
    }
}
