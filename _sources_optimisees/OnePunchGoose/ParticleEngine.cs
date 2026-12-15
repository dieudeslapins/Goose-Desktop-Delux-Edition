using System;
using System.Collections.Generic;
using System.Drawing;
using SamEngine;

namespace OnePunchGoose
{
    public class ParticleEngine
    {
        // Une seule brosse blanche partagee pour toutes les particules :
        // l'original en allouait une par particule sans jamais la liberer.
        private static readonly SolidBrush SharedParticleBrush = new SolidBrush(Color.FromArgb(255, 255, 255, 255));

        // Plafond de securite pour eviter une croissance illimitee des particules.
        private const int MaxParticles = 2048;

        private Random random;

        private List<Particles> particles;

        public Vector2 EmitterLocation { get; set; }

        public Vector2 Velocity { get; set; }

        public int Total { get; set; } = 10;

        public float Size { get; set; } = 4f;

        public float VelocityAngle { get; set; } = 0.5f;

        public ParticleEngine(Vector2 location)
        {
            EmitterLocation = location;
            particles = new List<Particles>();
            random = new Random();
        }

        private Particles GenerateNewParticle()
        {
            Vector2 emitterLocation = EmitterLocation;
            Vector2 velocity = new Vector2((float)((double)Velocity.x * random.NextDouble() * 2.0 - (double)VelocityAngle), (float)((double)Velocity.y * random.NextDouble() * 2.0 - (double)VelocityAngle));
            return new Particles(
                angle: 0f,
                angularVelocity: 0.1f * (float)(random.NextDouble() * 2.0 - 1.0),
                color: SharedParticleBrush,
                size: Config.settings.UseCustomParticles ? ((float)((Config.CustomParticle.Size.Width + Config.CustomParticle.Size.Height / 2) / 4)) : ((float)random.NextDouble() * Size),
                ttl: 30 + random.Next(40),
                position: emitterLocation,
                velocity: velocity);
        }

        public void Update()
        {
            int num = ((!Config.settings.UseCustomParticles) ? Total : (500 / (Config.CustomParticle.Width + Config.CustomParticle.Height / 2)));
            int room = MaxParticles - particles.Count;
            if (num > room)
            {
                num = room;
            }
            for (int i = 0; i < num; i++)
            {
                particles.Add(GenerateNewParticle());
            }

            bool useCustom = Config.settings.UseCustomParticles;
            int write = 0;
            for (int read = 0; read < particles.Count; read++)
            {
                Particles particle = particles[read];
                particle.Update();
                bool remove = useCustom
                    ? (particle.TTL <= 0 || particle.Size <= 0f)
                    : (particle.Size <= 0f);
                if (!remove)
                {
                    particles[write++] = particle;
                }
            }
            if (write < particles.Count)
            {
                particles.RemoveRange(write, particles.Count - write);
            }
        }

        public void Stop()
        {
            bool useCustom = Config.settings.UseCustomParticles;
            int write = 0;
            for (int read = 0; read < particles.Count; read++)
            {
                Particles particle = particles[read];
                particle.Velocity = new Vector2((float)((double)Velocity.x * random.NextDouble() * 2.0 - (double)VelocityAngle), (float)((double)Velocity.y * random.NextDouble() * 2.0 - (double)VelocityAngle));
                if ((double)particle.Size <= (double)Size - (double)particle.Size * random.NextDouble())
                {
                    if (!particle.Sized && !useCustom)
                    {
                        particle.Size += 1f;
                    }
                }
                else
                {
                    particle.Sized = true;
                }
                particle.Update();
                bool remove = useCustom
                    ? (particle.Size <= 0f)
                    : (particle.Size <= 0f);
                if (!remove)
                {
                    particles[write++] = particle;
                }
            }
            if (write < particles.Count)
            {
                particles.RemoveRange(write, particles.Count - write);
            }
        }

        public void Draw(Graphics g)
        {
            RectangleF clip = g.VisibleClipBounds;
            for (int i = 0; i < particles.Count; i++)
            {
                particles[i].Draw(g, clip);
            }
        }
    }
}
