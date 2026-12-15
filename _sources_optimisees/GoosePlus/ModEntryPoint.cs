using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using GooseShared;
using SamEngine;

namespace GoosePlus
{
    /// <summary>
    /// Mod principal "GoosePlus" : point central des ajouts de confort.
    /// Premier ajout : limite la frequence des honks lances par les autres mods
    /// et fait cacarder l'oie tres vite quand elle poursuit la souris.
    /// </summary>
    public class ModEntryPoint : IMod
    {
        private const string ConfigFileName = "GoosePlus.ini";
        private const float ConfigCheckInterval = 2f;

        private const string DefaultConfig =
            "# GoosePlus - mod principal (reglages)\n" +
            "#\n" +
            "# Duree minimale, en secondes, entre deux honks lances par les AUTRES mods\n" +
            "# (AcidGoose, Honcker, VitesseEtCage...). 0 = aucun limite.\n" +
            "HonkCooldownSeconds=3.0\n" +
            "#\n" +
            "# Cacardement rapide quand l'oie poursuit la souris (NabMouse / CustomMouseNab).\n" +
            "RapidChaseHonks=True\n" +
            "# Intervalle entre deux honks rapides pendant la poursuite, en secondes.\n" +
            "ChaseHonkIntervalSeconds=0.18\n" +
            "# Distance minimale oie <-> souris, en pixels, pour cacarder.\n" +
            "ChaseMinDistance=60\n";

        private float honkCooldown = 3f;
        private bool rapidChaseHonks = true;
        private float chaseHonkInterval = 0.18f;
        private float chaseMinDistance = 60f;

        private float nextExternalHonkTime;
        private float nextChaseHonkTime;
        private float nextConfigCheckTime;
        private string configPath;
        private DateTime lastConfigWriteTime = DateTime.MinValue;

        private bool[] chaseTasks;
        private API.GooseFunctionPointers.PlayHonckSoundFunction originalHonk;

        void IMod.Init()
        {
            LoadConfig(force: true);
            BuildChaseTaskMap();

            // On s'insere apres les autres mods : tous leurs appels a playHonckSound
            // passeront par notre limiteur.
            InjectionPoints.PostModsLoaded += InstallHonkLimiter;
            InjectionPoints.PostTickEvent += PostTick;
        }

        private void InstallHonkLimiter()
        {
            try
            {
                if (API.Goose == null || API.Goose.playHonckSound == null)
                {
                    return;
                }
                originalHonk = API.Goose.playHonckSound;
                API.Goose.playHonckSound = ThrottledHonk;
            }
            catch
            {
                originalHonk = null;
            }
        }

        private void ThrottledHonk()
        {
            if (Time.time < nextExternalHonkTime)
            {
                return;
            }
            nextExternalHonkTime = Time.time + honkCooldown;
            InvokeOriginalHonk();
        }

        private void InvokeOriginalHonk()
        {
            if (originalHonk == null)
            {
                return;
            }
            try
            {
                originalHonk.Invoke();
            }
            catch
            {
            }
        }

        private void BuildChaseTaskMap()
        {
            try
            {
                string[] ids = API.TaskDatabase.getAllLoadedTaskIDs.Invoke();
                if (ids == null)
                {
                    chaseTasks = new bool[0];
                    return;
                }
                chaseTasks = new bool[ids.Length];
                for (int i = 0; i < ids.Length; i++)
                {
                    chaseTasks[i] = IsChaseTaskID(ids[i]);
                }
            }
            catch
            {
                chaseTasks = new bool[0];
            }
        }

        private static bool IsChaseTaskID(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }
            string lower = id.ToLowerInvariant();
            // "NabMouse" et "CustomMouseNab" (OnePunch) couverts par "nab".
            return lower.Contains("nab")
                || lower.Contains("chase")
                || lower.Contains("hunt")
                || lower.Contains("follow")
                || lower.Contains("pursue");
        }

        private void PostTick(GooseEntity g)
        {
            CheckConfigFile();

            if (!rapidChaseHonks || chaseTasks == null || g == null)
            {
                return;
            }
            if (g.currentTask < 0 || g.currentTask >= chaseTasks.Length || !chaseTasks[g.currentTask])
            {
                return;
            }

            float dx = Input.mouseX - g.position.x;
            float dy = Input.mouseY - g.position.y;
            if (dx * dx + dy * dy < chaseMinDistance * chaseMinDistance)
            {
                // L'oie a rattrape la souris : on arrete le cacardement.
                return;
            }

            if (Time.time < nextChaseHonkTime)
            {
                return;
            }
            nextChaseHonkTime = Time.time + chaseHonkInterval;
            // Un honk de poursuite compte comme le honk autorise : pas de doublon
            // juste apres avec les autres mods.
            nextExternalHonkTime = Time.time + honkCooldown;
            InvokeOriginalHonk();
        }

        private void CheckConfigFile()
        {
            if (Time.time < nextConfigCheckTime)
            {
                return;
            }
            nextConfigCheckTime = Time.time + ConfigCheckInterval;
            LoadConfig(force: false);
        }

        private void LoadConfig(bool force)
        {
            try
            {
                if (configPath == null)
                {
                    string dir = API.Helper.getModDirectory.Invoke((IMod)(object)this);
                    configPath = Path.Combine(dir, ConfigFileName);
                }

                if (!File.Exists(configPath))
                {
                    File.WriteAllText(configPath, DefaultConfig);
                    lastConfigWriteTime = DateTime.MinValue;
                }

                DateTime writeTime = File.GetLastWriteTime(configPath);
                if (!force && writeTime == lastConfigWriteTime)
                {
                    return;
                }
                lastConfigWriteTime = writeTime;

                string[] lines = File.ReadAllLines(configPath);
                foreach (string rawLine in lines)
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                    {
                        continue;
                    }
                    int equalIndex = line.IndexOf('=');
                    if (equalIndex <= 0)
                    {
                        continue;
                    }
                    string key = line.Substring(0, equalIndex).Trim();
                    string value = line.Substring(equalIndex + 1).Trim();

                    if (key.Equals("HonkCooldownSeconds", StringComparison.OrdinalIgnoreCase))
                    {
                        float parsed;
                        if (TryParseFloat(value, out parsed))
                        {
                            honkCooldown = SamMath.Clamp(parsed, 0f, 120f);
                        }
                    }
                    else if (key.Equals("RapidChaseHonks", StringComparison.OrdinalIgnoreCase))
                    {
                        bool parsedBool;
                        if (bool.TryParse(value, out parsedBool))
                        {
                            rapidChaseHonks = parsedBool;
                        }
                    }
                    else if (key.Equals("ChaseHonkIntervalSeconds", StringComparison.OrdinalIgnoreCase))
                    {
                        float parsed;
                        if (TryParseFloat(value, out parsed))
                        {
                            chaseHonkInterval = SamMath.Clamp(parsed, 0.05f, 5f);
                        }
                    }
                    else if (key.Equals("ChaseMinDistance", StringComparison.OrdinalIgnoreCase))
                    {
                        float parsed;
                        if (TryParseFloat(value, out parsed))
                        {
                            chaseMinDistance = SamMath.Clamp(parsed, 0f, 4000f);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static bool TryParseFloat(string value, out float result)
        {
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
            {
                return true;
            }
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out result))
            {
                return true;
            }
            return float.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out result);
        }
    }
}
