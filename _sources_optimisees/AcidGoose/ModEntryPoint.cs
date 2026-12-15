using GooseShared;
using SamEngine;

namespace DefaultMod
{
    /// <summary>
    /// Version optimisee du mod AcidGoose.
    /// L'original lancait 3 boucles infinies dans le ThreadPool a chaque tick
    /// (dont une boucle active sans sommeil), ce qui saturait le CPU.
    /// Ici la rotation est calculee directement et le honk est planifie.
    /// </summary>
    public class ModEntryPoint : IMod
    {
        private const float SpinSpeedDegreesPerSecond = 720f;
        private const float HonkIntervalSeconds = 0.7f;

        private float nextHonkTime;

        void IMod.Init()
        {
            InjectionPoints.PostTickEvent += PostTick;
        }

        public void PostTick(GooseEntity g)
        {
            // Rotation continue, sans thread ni boucle infinie.
            g.direction = (Time.time * SpinSpeedDegreesPerSecond) % 360f;

            // Un honk toutes les 0.7 s, comme le mod d'origine.
            if (Time.time >= nextHonkTime)
            {
                nextHonkTime = Time.time + HonkIntervalSeconds;
                API.Goose.playHonckSound.Invoke();
            }
        }
    }
}
