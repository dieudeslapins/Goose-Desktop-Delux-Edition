using System.Drawing;
using SamEngine;

namespace OnePunchGoose
{
    public class Particles
    {
        private static readonly Environment CachedEnvironment = Environment.getInstance();

        public Vector2 Position { get; set; }

        public Vector2 Velocity { get; set; }

        public float Angle { get; set; }

        public float AngularVelocity { get; set; }

        public Brush Color { get; set; }

        public float Size { get; set; }

        public int TTL { get; set; }

        public bool Sized { get; set; }

        public Particles(Vector2 position, Vector2 velocity, float angle, float angularVelocity, SolidBrush color, float size, int ttl)
        {
            Position = position;
            Velocity = velocity;
            Angle = angle;
            AngularVelocity = angularVelocity;
            Color = color;
            Size = size;
            TTL = ttl;
        }

        public void Update()
        {
            TTL--;
            Velocity = Velocity - CachedEnvironment.Gravity + CachedEnvironment.Wind;
            Position += Velocity;
            if (!Config.settings.UseCustomParticles)
            {
                Size -= 0.1f;
            }
            else
            {
                Size -= 1.2f;
            }
            Angle += AngularVelocity;
        }

        public void Draw(Graphics g)
        {
            Draw(g, g.VisibleClipBounds);
        }

        internal void Draw(Graphics g, RectangleF clip)
        {
            if (Size <= 0f)
            {
                return;
            }
            Rectangle rect = new Rectangle((int)Position.x, (int)Position.y, (int)Size, (int)Size);
            // Culling : ignore les particules hors ecran.
            if (rect.Right < clip.Left || rect.Left > clip.Right || rect.Bottom < clip.Top || rect.Top > clip.Bottom)
            {
                return;
            }
            if (!Config.settings.UseCustomParticles)
            {
                g.FillRectangle(Color, rect);
                return;
            }
            Image customParticle = Config.CustomParticle;
            g.DrawImage(customParticle, rect);
        }
    }
}
