using HarmonyLib;
using TotS;
using TotS.SaveGame;
using TotS.UI;

namespace TOTS_ModdingTools;

/// <summary>
/// "Auto Continue Save" — when <see cref="Configs.AutoContinueSave"/> is on, skips the studio/legal
/// splash screens and the main menu on startup, loading the most recent save directly.
///
/// Two hooks, both gated on the config toggle:
///  1. <see cref="SimpleLegalScreen.UpdateScreen"/> is forced to report Done so the boot logos are
///     fast-tracked. This only removes the per-logo display timers; LegalLoading still gates the
///     transition to the front-end on background loading being complete, so nothing races ahead.
///  2. <see cref="FrontEndMainMenuPage.Start"/> invokes the game's own OnContinue() — the exact
///     method the vanilla "Continue" button calls — which loads the most recent save and enters the
///     world. Only ever evaluated on the very first main-menu load of the session (i.e. at boot),
///     so enabling the toggle later from the in-game settings menu takes effect on the next launch
///     rather than yanking the player into a save, and quitting to the menu in-game leaves it up.
/// </summary>
[HarmonyPatch]
public static class AutoContinueSavePatches
{
    // The first main-menu load of a session always happens at boot, before the player can open
    // settings. We only auto-continue there, and mark it handled regardless of the toggle's state
    // so a later toggle-on (from settings, or a quit-to-menu) never retroactively triggers a load.
    private static bool s_initialMenuHandled;

    [HarmonyPatch(typeof(SimpleLegalScreen), nameof(SimpleLegalScreen.UpdateScreen))]
    [HarmonyPostfix]
    private static void SimpleLegalScreen_UpdateScreen_Postfix(ref LegalScreen.ScreenState __result)
    {
        if (!Configs.AutoContinueSave) return;
        __result = LegalScreen.ScreenState.Done;
    }

    [HarmonyPatch(typeof(FrontEndMainMenuPage), "Start")]
    [HarmonyPostfix]
    private static void FrontEndMainMenuPage_Start_Postfix(FrontEndMainMenuPage __instance)
    {
        // Only the very first main menu of the session (the boot menu) is eligible; mark it handled
        // no matter what, so enabling Auto Continue Save later only takes effect on the next launch.
        if (s_initialMenuHandled) return;
        s_initialMenuHandled = true;

        if (!Configs.AutoContinueSave) return;

        // Nothing to continue into: fall through to the normal main menu.
        if (!SaveGameManager.Exists || !SaveGameManager.Instance.CanLoad()) return;

        APILogger.LogInfo("[AutoContinueSave] Boot menu reached with the option on — continuing most recent save.");

        // Reuse the game's own Continue path (loads the date-newest save, plays SFX, loads the world).
        __instance.OnContinue();
    }
}
