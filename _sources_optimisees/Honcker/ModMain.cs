using System.Runtime.InteropServices;
using System.Windows.Forms;
using GooseShared;
using SamEngine;

namespace Honcker
{
    /// <summary>
    /// Version optimisee du mod Honcker.
    /// L'original utilisait une variable locale pour empecher les honks repetes :
    /// elle etait remise a false a chaque tick, donc le mod honquait 120 fois/s.
    /// Ici on limite a 5 honks/s tant que F est maintenu.
    /// </summary>
    public class ModMain : IMod
    {
        private const float HonkIntervalSeconds = 0.2f;

        private float nextHonkTime;

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(Keys vKey);

        public void Init()
        {
            InjectionPoints.PreTickEvent += PreTick;
        }

        public void PreTick(GooseEntity goose)
        {
            if (GetAsyncKeyState(Keys.F) != 0)
            {
                if (Time.time >= nextHonkTime)
                {
                    nextHonkTime = Time.time + HonkIntervalSeconds;
                    API.Goose.playHonckSound.Invoke();
                }
            }
            else
            {
                // Autorise un honk immediat au prochain appui.
                nextHonkTime = 0f;
            }
        }
    }
}
