using System;
using System.IO;
using Microsoft.Win32;

namespace WangYuan
{
    internal sealed class Preferences
    {
        internal const int RandomCharacter = -1;
        internal int Minutes = 5;
        internal int Character;
        internal bool Sound;
        internal bool Startup;
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "WangYuan";
        private static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WangYuan");
        private static readonly string FilePath = Path.Combine(Folder, "preferences.txt");

        internal static Preferences Load()
        {
            var options = new Preferences();
            try
            {
                string[] values = File.ReadAllLines(FilePath);
                int minutes;
                int character;
                bool sound;
                if (values.Length >= 3)
                {
                    if (int.TryParse(values[0], out minutes) && (minutes == 3 || minutes == 5 || minutes == 10)) options.Minutes = minutes;
                    if (int.TryParse(values[1], out character) && character >= RandomCharacter && character < Art.Names.Length)
                        options.Character = character;
                    if (bool.TryParse(values[2], out sound)) options.Sound = sound;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    options.Startup = key != null && key.GetValue(RunName) is string;
            }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            return options;
        }

        internal void Save(bool changeStartup)
        {
            Directory.CreateDirectory(Folder);
            string temp = FilePath + ".tmp";
            File.WriteAllLines(temp, new[] { Minutes.ToString(), Character.ToString(), Sound.ToString() });
            try
            {
                if (!changeStartup)
                {
                    StoreFile(temp);
                    return;
                }
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    object previous = key.GetValue(RunName);
                    if (Startup) key.SetValue(RunName, "\"" + System.Windows.Forms.Application.ExecutablePath + "\" --hidden");
                    else key.DeleteValue(RunName, false);
                    try { StoreFile(temp); }
                    catch
                    {
                        if (previous == null) key.DeleteValue(RunName, false);
                        else key.SetValue(RunName, previous);
                        throw;
                    }
                }
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static void StoreFile(string temp)
        {
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
            else File.Move(temp, FilePath);
        }
    }
}
