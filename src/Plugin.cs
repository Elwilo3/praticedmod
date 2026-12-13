using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Isto.Core.StateMachine;
using Isto.Core.UI;
using Isto.GTW;
using Isto.GTW.Camera;
using Isto.GTW.Player;
using PixelCrushers;
using PracticeMod.UI;
using UnityEngine;

namespace PracticeMod;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[DefaultExecutionOrder(200)]
public sealed class PracticeModMain : BaseUnityPlugin
{
    public const string PluginGuid = "com.palmblom.practicemod";
    public const string PluginName = "Practice Mod";
    public const string PluginVersion = "3.0.0";

    internal static ManualLogSource Log { get; private set; }

    private Harmony _harmony;
    private bool _running;

    private void Awake()
    {
        Log = Logger;
        _harmony = new Harmony(PluginGuid);
        try
        {
            ModConfig.Initialize(Config);
            CheckpointController.Load();
            _harmony.PatchAll(Assembly.GetExecutingAssembly());
            _running = true;
            Log.LogInfo($"{PluginName} {PluginVersion} initialized");
        }
        catch (Exception error)
        {
            Log.LogError(error);
            _harmony.UnpatchSelf();
            enabled = false;
        }
    }

    private void Update()
    {
        if (!_running) return;

        var previous = PlayerContext.Controller;
        PlayerContext.Refresh();
        // Don't use != here. A destroyed Unity object compares equal to null and we skip cleanup.
        if (previous is not null && !ReferenceEquals(previous, PlayerContext.Controller))
        {
            GameTime.ResetMenu();
            TeleportController.ClearForLifecycle();
        }

        ModConfig.Update();
        GameTime.Update();
        TeleportController.Update();
        PhysicsController.Update();

        bool paused = GameTime.IsNativePauseOpen;
        ReadHotkeys(PlayerContext.IsReady && !paused);
        if (!paused) NoclipController.Update();
    }

    private static void ReadHotkeys(bool allowActions)
    {
        bool blocked = !allowActions || ModMenu.IsRebinding;
        bool menuHasInput = ModMenu.IsCapturingInput;
        foreach (var binding in ModConfig.Actionable)
        {
            // Check blocked last. The axis bindings still have to see the release.
            if (!binding.WasPressedThisFrame() || blocked) continue;

            bool teleport = binding.Action == ModAction.Teleport && ModMenu.CanUseTeleportKeybind;
            if (!menuHasInput || binding.Action == ModAction.Menu || teleport)
                HandleAction(binding.Action);
        }
    }

    private void OnGUI()
    {
        if (_running) ModMenu.Draw();
    }

    private void LateUpdate()
    {
        if (_running) GameTime.Apply();
    }

    private void OnApplicationQuit() => Cleanup();
    private void OnDestroy() => Cleanup();

    private void Cleanup()
    {
        if (!_running) return;
        _running = false;
        try
        {
            GameTime.Restore();
            TeleportController.ClearForLifecycle();
            PhysicsController.Restore();
        }
        finally
        {
            ModConfig.Flush();
            _harmony.UnpatchSelf();
            PlayerContext.Clear();
        }
    }

    private static void HandleAction(ModAction action)
    {
        switch (action)
        {
            case ModAction.Menu:
                ModMenu.Toggle();
                break;

            case ModAction.Noclip:
                NoclipController.Toggle();
                break;

            case ModAction.Teleport:
                if (CheckpointController.TeleportSelected())
                {
                    ModMenu.AfterCheckpointTeleport();
                }
                break;

            case ModAction.TimeScale:
                GameTime.Toggle();
                break;

            case ModAction.TempCheckpoint:
                CheckpointController.CaptureTempCheckpoint();
                break;

            case ModAction.PhysicsMod:
                ModConfig.PhysicsEnabled.Value = !ModConfig.PhysicsEnabled.Value;
                NotificationController.Show(
                    $"Physics Mod: {(ModConfig.PhysicsEnabled.Value ? "Enabled" : "Disabled")}");
                break;
        }
    }
}

internal static class PlayerContext
{
    public static PlayerController Controller { get; private set; }

    public static bool IsReady => Controller != null;

    public static void Refresh()
    {
        Controller = PlayerController.CurrentPlayer;
    }

    public static void Clear()
    {
        Controller = null;
    }
}

internal static class GameTime
{
    private static SimpleGameMenuStateMachine _gameMenu;
    private static bool _loading;
    private static bool _frozen;
    private static float _normalSpeed = 1f;

    public static bool SlowMotion { get; private set; }
    public static bool IsCameraFrozen => UI.ModMenu.IsOpen && ModConfig.FreezeCameraWhileMenuOpen.Value;
    public static bool IsNativePauseOpen
    {
        get
        {
            if (_gameMenu == null)
            {
                _gameMenu = UnityEngine.Object.FindAnyObjectByType<SimpleGameMenuStateMachine>();
            }
            return _gameMenu != null && _gameMenu.CurrentMenu != MenusEnum.CLOSED;
        }
    }

    public static void Toggle()
    {
        if (!_frozen && Time.timeScale <= 0f) return;
        if (!SlowMotion && !_frozen) _normalSpeed = Time.timeScale;
        SlowMotion = !SlowMotion;
        if (!_frozen) Time.timeScale = RunningSpeed;
        NotificationController.Show(SlowMotion ? $"Time Scale: {RunningSpeed}x" : "Normal Time Scale");
    }

    private static float RunningSpeed => SlowMotion ? ModConfig.SlowMotionScale.Value : _normalSpeed;

    public static void Update()
    {
        if (IsNativePauseOpen)
        {
            if (UI.ModMenu.IsOpen) UI.ModMenu.ForceClose();
            _frozen = false;
            _loading = false;
            return;
        }

        var player = PlayerContext.Controller;
        if (!UI.ModMenu.IsOpen || player == null || player.CurrentState != player._waitForSectionLoading)
            _loading = false;

        Apply();
    }

    public static void Apply()
    {
        if (IsNativePauseOpen || (!_frozen && Time.timeScale <= 0f)) return;

        bool freeze = UI.ModMenu.IsOpen && ModConfig.FreezeTimeWhileMenuOpen.Value && !_loading;
        if (freeze && !_frozen && !SlowMotion) _normalSpeed = Time.timeScale;
        if (freeze || _frozen || SlowMotion)
        {
            float target = freeze ? 0f : RunningSpeed;
            if (Time.timeScale != target) Time.timeScale = target;
        }
        _frozen = freeze;
    }

    public static void ReleaseMenuFreezeForTeleport()
    {
        // HACK: Let the game run until we get out of _waitForSectionLoading.
        // Spent way too long debugging the loader with the fucking game paused.
        _loading = UI.ModMenu.IsOpen;
        Apply();
    }

    public static void ResetMenu()
    {
        if (UI.ModMenu.IsOpen) UI.ModMenu.ForceClose();
        if (_frozen && !IsNativePauseOpen) Time.timeScale = RunningSpeed;
        _loading = false;
        _frozen = false;
        _gameMenu = null;
    }

    public static void Restore()
    {
        ResetMenu();
        if (SlowMotion && !IsNativePauseOpen && Time.timeScale > 0f)
            Time.timeScale = _normalSpeed;
        SlowMotion = false;
    }
}

[HarmonyPatch(typeof(GTWGameMenuClosedState), nameof(GTWGameMenuClosedState.Run))]
internal static class PauseHarmonyPatches
{
    [HarmonyPrefix]
    private static bool Prefix(GTWGameMenuClosedState __instance, ref MonoState __result)
    {
        if (!ModMenu.IsOpen) return true;

        __result = __instance;
        return false;
    }
}

[HarmonyPatch(typeof(CursorControl), nameof(CursorControl.SetCursorActive))]
internal static class CursorHarmonyPatches
{
    [HarmonyPrefix]
    private static void Prefix(ref bool value)
    {
        if (UI.ModMenu.IsOpen)
        {
            value = true;
        }
    }
}

[HarmonyPatch(typeof(PlayerVirtualCameraController), "GetCameraRotationInput")]
internal static class CameraHarmonyPatches
{
    [HarmonyPrefix]
    private static bool Prefix(ref Vector2 __result)
    {
        if (!GameTime.IsCameraFrozen) return true;

        __result = Vector2.zero;
        return false;
    }
}
