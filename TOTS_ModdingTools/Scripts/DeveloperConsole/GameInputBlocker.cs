using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace TOTS_ModdingTools;

/// <summary>
/// Keeps the game's own input action maps disabled while something of ours owns the keyboard
/// (the console while it is open, the free-roam camera while it runs). Reference counted, so the
/// two can overlap. Maps the game enables meanwhile are disabled again on the next tick and
/// re-enabled with the rest on the last release.
/// </summary>
internal static class GameInputBlocker
{
    private static int s_references;
    private static readonly HashSet<InputActionMap> s_disabledMaps = new HashSet<InputActionMap>();

    public static bool IsBlocking => s_references > 0;

    public static void Acquire()
    {
        s_references++;
        Tick();
    }

    public static void Release()
    {
        if (s_references == 0)
        {
            return;
        }

        if (--s_references > 0)
        {
            return;
        }

        foreach (InputActionMap map in s_disabledMaps)
        {
            if (map != null)
            {
                map.Enable();
            }
        }
        s_disabledMaps.Clear();
    }

    /// <summary>Call every frame while blocking: disables maps the game turned back on.</summary>
    public static void Tick()
    {
        if (s_references == 0)
        {
            return;
        }

        InputActionAsset asset = Hotkeys.MasterInputAsset;
        if (asset == null)
        {
            return;
        }

        foreach (InputActionMap map in asset.actionMaps)
        {
            if (map.enabled)
            {
                map.Disable();
                s_disabledMaps.Add(map);
            }
        }
    }
}
