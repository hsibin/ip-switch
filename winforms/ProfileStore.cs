using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace IPSwitcher
{
    public static class ProfileStore
    {
        private static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IPSwitcher");
        private static readonly string FilePath = Path.Combine(Dir, "profiles.json");

        public static string Location
        {
            get { return FilePath; }
        }

        public static List<Profile> Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new List<Profile>();
                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                List<Profile> list = new JavaScriptSerializer().Deserialize<List<Profile>>(json);
                return list ?? new List<Profile>();
            }
            catch
            {
                return new List<Profile>();
            }
        }

        public static void Save(List<Profile> profiles)
        {
            if (!Directory.Exists(Dir)) Directory.CreateDirectory(Dir);
            string json = new JavaScriptSerializer().Serialize(profiles);
            File.WriteAllText(FilePath, json, new UTF8Encoding(false));
        }
    }
}
