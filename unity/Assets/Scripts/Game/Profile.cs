using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Backlot
{
    // Progression shared by every map (the web version's loadProfile / saveProfile): the account and the garage
    // upgrades bought with it. Kept in a JSON file in the user's application support folder.
    [System.Serializable]
    public class ProfileData { public float wallet; public List<string> owned = new List<string>(); public List<string> tipsSeen = new List<string>(); }

    public static class Profile
    {
        static string PathF => Path.Combine(Boot.Arg("-save-dir", Application.persistentDataPath), "profile.json");
        public static ProfileData Load()
        {
            try { if (File.Exists(PathF)) return JsonUtility.FromJson<ProfileData>(File.ReadAllText(PathF)) ?? new ProfileData(); } catch { }
            return new ProfileData();
        }
        public static void Write(ProfileData p)
        {
            try
            {
                string path=PathF;
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                File.WriteAllText(path, JsonUtility.ToJson(p, true));
            }
            catch (System.Exception e) { Debug.LogWarning("profile: " + e.Message); }
        }
        public static float Wallet => Load().wallet;
        // always from a fresh load, never a stale copy
        public static void AddMoney(float kr) { var p = Load(); p.wallet += kr; Write(p); }
        public static bool Owns(string id) => Load().owned.Contains(id);
    }
}
