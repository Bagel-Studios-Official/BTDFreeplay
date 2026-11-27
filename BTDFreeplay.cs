global using BTD_Mod_Helper.Extensions;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using BTDFreeplay;
using HarmonyLib;
using Il2CppAssets.Scripts.Simulation;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.Stats;
using Il2CppAssets.Scripts.Unity.UI_New.Main.ModeSelect;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

[assembly: MelonInfo(typeof(BTDFreeplay.BTDFreeplay), ModHelperData.Name, ModHelperData.Version, ModHelperData.Author)]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6")]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6-Epic")]

namespace BTDFreeplay;

public class BTDFreeplay : BloonsTD6Mod
{
    private const string ButtonName = "BTDFreeplayButton";

    /// <summary>
    /// Set when the Freeplay button is clicked; consumed when the match starts.
    /// </summary>
    private static bool startInFreeplay;

    public override void OnApplicationStart()
    {
        ModHelper.Msg<BTDFreeplay>("BTDFreeplay loaded!");
    }

    /// <summary>
    /// True while the current match was started with the Freeplay button.
    /// </summary>
    private static bool inFreeplayGame;

    public override void OnMatchStart()
    {
        roundDisplay = null;
        inFreeplayGame = startInFreeplay;
        if (!startInFreeplay) return;
        startInFreeplay = false;

        // Put the game into freeplay right away, so it plays from round 1.
        InGame.instance.bridge.EnterFreeplay();

        // The game only skips the end-round victory once the match is already "won"
        // (that's what normally happens before freeplay). Mark it as won so no victory
        // screen appears at round 40/60/80. This is also stored in the save, so it
        // keeps working if you leave and continue the game.
        InGame.instance.bridge.simulation.gameWon = true;

        ModHelper.Msg<BTDFreeplay>("Started a new game in freeplay mode.");
    }

    public override void OnMatchEnd()
    {
        inFreeplayGame = false;
        roundDisplay = null;
    }

    /// <summary>
    /// Backup: never let a Freeplay-button game trigger a victory.
    /// </summary>
    [HarmonyPatch(typeof(Simulation), nameof(Simulation.SetVictory))]
    internal static class Simulation_SetVictory
    {
        [HarmonyPrefix]
        private static bool Prefix(ref bool __result)
        {
            if (!inFreeplayGame) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(InGame), nameof(InGame.OnVictory))]
    internal static class InGame_OnVictory
    {
        [HarmonyPrefix]
        private static bool Prefix() => !inFreeplayGame;
    }

    private static RoundDisplay? roundDisplay;

    /// <summary>
    /// The round counter still shows the difficulty's end round ("Round 1/40") because we entered
    /// freeplay before reaching it. Once the match counts as won (i.e. freeplay), drop the "/40"
    /// part like the vanilla freeplay HUD. Done in LateUpdate so it runs after the game sets the text.
    /// </summary>
    public override void OnLateUpdate()
    {
        var inGame = InGame.instance;
        if (inGame == null || inGame.bridge?.simulation == null || !inGame.bridge.simulation.gameWon) return;

        if (roundDisplay == null)
        {
            roundDisplay = Object.FindObjectOfType<RoundDisplay>();
            if (roundDisplay == null) return;
        }

        var label = roundDisplay.text;
        var current = label?.text;
        if (label == null || string.IsNullOrEmpty(current)) return;

        var slash = current.IndexOf('/');
        if (slash >= 0)
        {
            label.SetText(current.Substring(0, slash).TrimEnd());
        }
    }

    [HarmonyPatch(typeof(ModeScreen), nameof(ModeScreen.Open))]
    internal static class ModeScreen_Open
    {
        [HarmonyPostfix]
        private static void Postfix(ModeScreen __instance)
        {
            // If a previous click was cancelled (e.g. the overwrite-save prompt), forget it.
            startInFreeplay = false;

            if (__instance.transform.Find(ButtonName) != null) return;

            var button = ModHelperButton.Create(
                new Info(ButtonName, 0, 225, 650, 200, new Vector2(0.5f, 0)),
                VanillaSprites.GreenBtnLong,
                new System.Action(() =>
                {
                    startInFreeplay = true;
                    // Start a fresh Standard game on the selected map/difficulty.
                    __instance.OnModeSelected("Standard", false);
                }));
            button.AddText(new Info("Text", InfoPreset.FillParent), "Freeplay", 80, TextAlignmentOptions.Center);
            button.transform.SetParent(__instance.transform, false);
        }
    }
}
