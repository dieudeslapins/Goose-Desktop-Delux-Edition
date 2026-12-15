using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace OnePunchGoose
{
    public static class Config
    {
        public class ConfigSettings
        {
            public bool EnablePunchFX = true;

            public bool EnableParticle = true;

            public float ParticleVelocity = 20f;

            public bool UseCustomParticles;

            public int ParticlesSize = 8;

            public static ConfigSettings ReadFileIntoConfig(string config)
            {
                ConfigSettings configSettings = new ConfigSettings();
                if (!File.Exists(config))
                {
                    MessageBox.Show("Config.ini is missing! Creating a new one with default values", "Creating Config!");
                    WriteConfigToFile(config, configSettings);
                    return configSettings;
                }
                try
                {
                    using (StreamReader streamReader = new StreamReader(config))
                    {
                        Dictionary<string, string> dictionary = new Dictionary<string, string>();
                        string text;
                        while ((text = streamReader.ReadLine()) != null)
                        {
                            string[] array = text.Split('=');
                            if (array.Length == 2)
                            {
                                dictionary.Add(array[0], array[1]);
                            }
                        }
                        foreach (KeyValuePair<string, string> item in dictionary)
                        {
                            FieldInfo field = typeof(ConfigSettings).GetField(item.Key);
                            try
                            {
                                field.SetValue(configSettings, Convert.ChangeType(item.Value, field.FieldType));
                                if (field.GetValue(configSettings).ToString() == "True" && field.Name == "UseCustomParticles")
                                {
                                    if (!File.Exists(CustomParticlePath))
                                    {
                                        field.SetValue(configSettings, Convert.ChangeType("False", field.FieldType));
                                        MessageBox.Show("Failed to load CustomParticleImage. Setting " + field.Name + "'s value to false.\nPlease check if\n" + ass + " has custom.png", "Mod Error", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
                                    }
                                    else
                                    {
                                        CustomParticle = Image.FromFile(CustomParticlePath);
                                    }
                                    if (File.Exists(CustomParticlePath) && CustomParticle.Width + CustomParticle.Height > 200)
                                    {
                                        field.SetValue(configSettings, Convert.ChangeType("False", field.FieldType));
                                        MessageBox.Show("Failed to load CustomParticleImage. Setting " + field.Name + "'s value to false.\nPlease check if\n" + CustomParticlePath + "'s Width & Height is NOT HIGHER than 100x100", "Mod Error", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
                                    }
                                }
                            }
                            catch
                            {
                                MessageBox.Show("Config error: field " + field.Name + "'s value is not valid. Setting it to the default value.");
                            }
                        }
                        return configSettings;
                    }
                }
                catch
                {
                    MessageBox.Show("Config is corrupted. Creating a new one!");
                    File.Delete(config);
                    WriteConfigToFile(config, configSettings);
                    return configSettings;
                }
            }

            public static void WriteConfigToFile(string path, ConfigSettings f)
            {
                using (StreamWriter streamWriter = File.CreateText(path))
                {
                    streamWriter.Write(GenerateTextFromSettings(f));
                }
            }

            public static string GenerateTextFromSettings(ConfigSettings f)
            {
                StringBuilder stringBuilder = new StringBuilder();
                FieldInfo[] fields = typeof(ConfigSettings).GetFields();
                foreach (FieldInfo fieldInfo in fields)
                {
                    stringBuilder.Append($"{fieldInfo.Name}={fieldInfo.GetValue(f).ToString()}\n");
                }
                return stringBuilder.ToString();
            }
        }

        private static string ass = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

        private static string filePath = Path.Combine(ass, "Config.ini");

        public static string CustomParticlePath = Path.Combine(ass, "custom.png");

        public static Image CustomParticle;

        public static ConfigSettings settings = null;

        public static void LoadConfig()
        {
            settings = ConfigSettings.ReadFileIntoConfig(filePath);
        }
    }
}
