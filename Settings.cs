using MelonLoader;

namespace SmartBotanist
{
    internal static class Settings
    {
        private static MelonPreferences_Category _cat = null!;
        private static MelonPreferences_Entry<bool> _enabled = null!;
        private static MelonPreferences_Entry<int> _maxPerTrip = null!;
        private static MelonPreferences_Entry<int> _minPerTrip = null!;
        private static MelonPreferences_Entry<float> _interval = null!;
        private static MelonPreferences_Entry<bool> _debug = null!;

        public static bool Enabled => _enabled.Value;
        public static int MaxPerTrip => _maxPerTrip.Value < 1 ? 1 : _maxPerTrip.Value;
        public static int MinPerTrip => _minPerTrip.Value < 1 ? 1 : _minPerTrip.Value;
        public static float Interval => _interval.Value < 0.5f ? 0.5f : _interval.Value;
        public static bool Debug => _debug.Value;

        public static void Init()
        {
            _cat = MelonPreferences.CreateCategory("SmartBotanist", "Smart Botanists");
            _enabled = _cat.CreateEntry("Enabled", true,
                description: "Master switch. Off means fully vanilla behaviour.");
            _maxPerTrip = _cat.CreateEntry("MaxPerTrip", 20,
                description: "Most items a botanist carries in one trip.");
            _minPerTrip = _cat.CreateEntry("MinPerTrip", 5,
                description: "Do not make a trip for fewer than this, unless the slot is empty.");
            _interval = _cat.CreateEntry("CheckIntervalSeconds", 2f,
                description: "Seconds between supply checks per botanist.");
            _debug = _cat.CreateEntry("Debug", false,
                description: "Write every decision to the log.");

            LogCurrent("loaded");
        }

        /// <summary>Our own category only; a full reload would undo other mods' settings.</summary>
        public static void Reload() => _cat.LoadFromFile(false);

        public static void LogCurrent(string reason)
            => Mod.Log.Msg($"settings ({reason}): enabled={Enabled} maxPerTrip={MaxPerTrip} "
                         + $"minPerTrip={MinPerTrip} interval={Interval}s debug={Debug}");
    }
}
