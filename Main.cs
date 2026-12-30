using System;
using MelonLoader;

[assembly: MelonInfo(typeof(SmartBotanist.Mod), "Smart Botanists", "1.0.0", "CoolCraftBuilds",
    "https://www.nexusmods.com/schedule1/mods/3601")]
// The UpdatesChecker mod reads this key and not the link above. The version must match the
// Nexus page character for character: the check is a text comparison.
[assembly: System.Reflection.AssemblyMetadata("NexusModID", "3601")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace SmartBotanist
{
    /// <summary>
    /// Botanists keep their own spawn stations supplied with grain bags and spore syringes,
    /// from the rack already picked in their Supplies field, instead of costing a handler.
    /// </summary>
    public class Mod : MelonMod
    {
        private static MelonLogger.Instance? _log;
        public static MelonLogger.Instance Log => _log!;

        private bool _sawGameLoaded;

        public override void OnInitializeMelon()
        {
            _log = LoggerInstance;
            Settings.Init();
            Patches.Apply(HarmonyInstance);
            Log.Msg("Smart Botanists ready. Press F9 in-game to re-read settings from disk.");
        }

        public override void OnUpdate()
        {
            TrackSaveLifecycle();
            if (!UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.F9)) return;

            try { Settings.Reload(); Settings.LogCurrent("reloaded via F9"); }
            catch (Exception e) { Log.Error($"settings reload failed: {e.Message}"); }
        }

        /// <summary>Drops everything cached when a save is left; it points at a dead world.</summary>
        private void TrackSaveLifecycle()
        {
            bool loaded;
            try
            {
                // Not "?.": Unity overloads ==, and ?. skips that overload.
                var loadManager = Il2CppScheduleOne.Persistence.LoadManager.Instance;
                if (loadManager == null) return;
                loaded = loadManager.IsGameLoaded;
            }
            catch { return; }

            if (loaded == _sawGameLoaded) return;
            _sawGameLoaded = loaded;
            if (!loaded) Supply.Reset();
        }
    }
}
