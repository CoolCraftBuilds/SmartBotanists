using System;
using System.Reflection;
using HarmonyLib;
using Il2CppScheduleOne.Employees;
using Il2CppScheduleOne.NPCs.Behaviour;

namespace SmartBotanist
{
    /// <summary>
    /// Two hooks. Right after Botanist.UpdateBehaviour the game has just decided what this
    /// botanist should do; if the answer was "nothing", a delivery may be handed over.
    /// MoveItemBehaviour.Initialize tells us a delivery was just handed out, so that ours
    /// never replaces one of the game's.
    /// </summary>
    internal static class Patches
    {
        public static void Apply(HarmonyLib.Harmony harmony)
        {
            // Without the guard the main hook is not safe to run, so it goes first.
            if (!Patch(harmony, typeof(MoveItemBehaviour), "Initialize", nameof(InitializePostfix))) return;
            Patch(harmony, typeof(Botanist), "UpdateBehaviour", nameof(UpdateBehaviourPostfix));
        }

        private static bool Patch(HarmonyLib.Harmony harmony, Type type, string name, string postfix)
        {
            try
            {
                var method = type.GetMethod(name,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (method == null)
                {
                    Mod.Log.Error($"{type.Name}.{name} does not exist on this build of the game. "
                                + "Smart Botanists needs an update; nothing else is affected.");
                    return false;
                }

                harmony.Patch(method, postfix: new HarmonyMethod(typeof(Patches), postfix));
                Mod.Log.Msg($"patched {type.Name}.{name}");
                return true;
            }
            catch (Exception e)
            {
                Mod.Log.Error($"failed to patch {type.Name}.{name}: {e.Message}");
                return false;
            }
        }

        private static void InitializePostfix(MoveItemBehaviour __instance)
        {
            try { Supply.NoteJob(__instance); }
            catch (Exception e)
            {
                if (Settings.Debug) Mod.Log.Warning($"job note failed: {e.Message}");
            }
        }

        private static void UpdateBehaviourPostfix(Botanist __instance)
        {
            try { Supply.Consider(__instance); }
            catch (Exception e)
            {
                // Never let this throw into the game's own update loop.
                if (Settings.Debug) Mod.Log.Warning($"supply check failed: {e.Message}");
            }
        }
    }
}
