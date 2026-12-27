using UnityEngine;

namespace Gukmul
{
    public enum Upgrade { Engine, Tire, Lid, Boost }

    /// <summary>브라우저를 닫아도 남는 것: 며칠째인지, 모은 돈, 정비 단계, 최고 기록.</summary>
    public static class Save
    {
        /// <summary>테스트가 실제 기록을 건드리지 않게 이름 앞에 붙인다</summary>
        public static string prefix = "";
        public const int MaxLevel = 4;
        static readonly int[] costs = { 12000, 25000, 45000, 70000 };

        public static int Day { get => Get("day", 1); set => Set("day", value); }
        public static int Money { get => Get("money", 0); set => Set("money", value); }
        public static int BestEarned { get => Get("bestEarned", 0); set => Set("bestEarned", value); }
        public static int BestCombo { get => Get("bestCombo", 0); set => Set("bestCombo", value); }

        public static int Level(Upgrade u) => Get("up" + u, 0);
        /// <summary>다음 단계 값. 끝까지 올렸으면 0</summary>
        public static int Cost(Upgrade u) => Level(u) < MaxLevel ? costs[Level(u)] : 0;

        public static bool Buy(Upgrade u)
        {
            int cost = Cost(u);
            if (cost == 0 || Money < cost) return false;
            Money -= cost;
            Set("up" + u, Level(u) + 1);
            PlayerPrefs.Save();
            return true;
        }

        public static void Clear()
        {
            foreach (string k in new[] { "day", "money", "bestEarned", "bestCombo" }) PlayerPrefs.DeleteKey(prefix + k);
            foreach (Upgrade u in System.Enum.GetValues(typeof(Upgrade))) PlayerPrefs.DeleteKey(prefix + "up" + u);
        }

        static int Get(string key, int other) => PlayerPrefs.GetInt(prefix + key, other);
        static void Set(string key, int value) => PlayerPrefs.SetInt(prefix + key, value);
    }
}
