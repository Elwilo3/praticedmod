using System;
using System.Globalization;
using BepInEx.Configuration;
using Rewired;
using UnityEngine;

namespace PracticeMod;

internal enum PlayerBallDisplayMode
{
    BallOnly,
    PlayerAndBall,
    PlayerOnly,
}

internal static class ModConfig
{
    private const float SaveDebounceSeconds = 0.5f;

    private static ConfigFile _config;
    private static bool _dirty;
    private static float _saveAtRealtime;

    public static KeyBinding MenuKey { get; private set; }
    public static KeyBinding NoclipKey { get; private set; }
    public static KeyBinding NoclipUpKey { get; private set; }
    public static KeyBinding NoclipDownKey { get; private set; }
    public static KeyBinding NoclipFastKey { get; private set; }
    public static KeyBinding TeleportKey { get; private set; }
    public static KeyBinding TimeScaleKey { get; private set; }
    public static KeyBinding TempCheckpointKey { get; private set; }
    public static KeyBinding PhysicsModKey { get; private set; }
    public static KeyBinding[] All { get; private set; }
    public static KeyBinding[] Actionable { get; private set; }

    public static ConfigEntry<bool> FreezeTimeWhileMenuOpen { get; private set; }
    public static ConfigEntry<bool> FreezeCameraWhileMenuOpen { get; private set; }
    public static ConfigEntry<bool> UiOnRightSide { get; private set; }
    public static ConfigEntry<bool> FreezeAfterTeleport { get; private set; }
    public static ConfigEntry<bool> SnapCameraAfterTeleport { get; private set; }
    public static ConfigEntry<bool> CloseMenuAfterTeleport { get; private set; }
    public static ConfigEntry<float> NoclipSpeed { get; private set; }
    public static ConfigEntry<float> NoclipFastMultiplier { get; private set; }
    public static ConfigEntry<float> SlowMotionScale { get; private set; }
    public static ConfigEntry<float> MenuWidthPercent { get; private set; }
    public static ConfigEntry<int> DefaultMenuTab { get; private set; }
    public static ConfigEntry<int> LastMenuTab { get; private set; }
    public static ConfigEntry<bool> MovementMenuEnabled { get; private set; }
    public static ConfigEntry<bool> CheckpointsMenuEnabled { get; private set; }

    public static ConfigEntry<bool> RagdollDisabled { get; private set; }
    public static ConfigEntry<PlayerBallDisplayMode> PlayerBallDisplay { get; private set; }
    public static ConfigEntry<bool> PhysicsEnabled { get; private set; }

    public static ConfigEntry<bool> FrictionEnabled { get; private set; }
    public static ConfigEntry<float> Friction { get; private set; }
    public static ConfigEntry<bool> AccelerationEnabled { get; private set; }
    public static ConfigEntry<float> Acceleration { get; private set; }
    public static ConfigEntry<bool> DragEnabled { get; private set; }
    public static ConfigEntry<float> Drag { get; private set; }
    public static ConfigEntry<bool> ConstantSpeedEnabled { get; private set; }
    public static ConfigEntry<float> ConstantSpeed { get; private set; }
    public static ConfigEntry<bool> GravityEnabled { get; private set; }
    public static ConfigEntry<float> Gravity { get; private set; }
    public static ConfigEntry<bool> MaxGravityAngleEnabled { get; private set; }
    public static ConfigEntry<float> MaxGravityAngle { get; private set; }
    public static ConfigEntry<bool> MaxTorqueEnabled { get; private set; }
    public static ConfigEntry<float> MaxTorque { get; private set; }
    public static ConfigEntry<bool> GrabAbilityDragEnabled { get; private set; }
    public static ConfigEntry<float> GrabAbilityDrag { get; private set; }
    public static ConfigEntry<bool> GroundBouncinessEnabled { get; private set; }
    public static ConfigEntry<float> GroundBounciness { get; private set; }
    public static ConfigEntry<bool> AirBouncinessEnabled { get; private set; }
    public static ConfigEntry<float> AirBounciness { get; private set; }
    public static ConfigEntry<bool> BallRadiusEnabled { get; private set; }
    public static ConfigEntry<float> BallRadius { get; private set; }

    public static void Initialize(ConfigFile config)
    {
        if (_config != null)
        {
            _config.SettingChanged -= OnSettingChanged;
        }
        if (All != null)
        {
            foreach (KeyBinding binding in All)
            {
                binding?.Dispose();
            }
        }

        _config = config;
        _config.SaveOnConfigSet = false;
        _config.SettingChanged += OnSettingChanged;
        _dirty = false;

        MenuKey = new KeyBinding(config, ModAction.Menu, "Menu", KeyCode.Tab);
        if (!MenuKey.Primary.IsBound && !MenuKey.Secondary.IsBound)
        {
            MenuKey.Primary.SetKey(KeyCode.Tab);
        }
        NoclipKey = new KeyBinding(config, ModAction.Noclip, "Noclip", KeyCode.N);
        NoclipUpKey = new KeyBinding(config, ModAction.NoclipUp, "Noclip Up", KeyCode.Space);
        NoclipDownKey = new KeyBinding(config, ModAction.NoclipDown, "Noclip Down", KeyCode.LeftControl);
        NoclipFastKey = new KeyBinding(config, ModAction.NoclipFast, "Noclip Fast", KeyCode.LeftShift);
        TeleportKey = new KeyBinding(config, ModAction.Teleport, "Teleport", KeyCode.O);
        TimeScaleKey = new KeyBinding(config, ModAction.TimeScale, "Time Scale", KeyCode.P);
        TempCheckpointKey = new KeyBinding(config, ModAction.TempCheckpoint, "Temp Checkpoint", KeyCode.C);
        PhysicsModKey = new KeyBinding(config, ModAction.PhysicsMod, "Physics Mod", KeyCode.K);
        All = new[] { MenuKey, NoclipKey, NoclipUpKey, NoclipDownKey, NoclipFastKey,
            TeleportKey, TimeScaleKey, TempCheckpointKey, PhysicsModKey };
        Actionable = new[] { MenuKey, NoclipKey, TeleportKey, TimeScaleKey, TempCheckpointKey, PhysicsModKey };

        FreezeTimeWhileMenuOpen = config.Bind("Settings", "FreezeTimeWhileMenuOpen", false, "Freeze Time While Menu Open");
        FreezeCameraWhileMenuOpen = config.Bind("Settings", "FreezeCameraWhileMenuOpen", false, "Freeze Camera While Menu Open");
        UiOnRightSide = config.Bind("Settings", "UiOnRightSide", true, "Menu On Right Side");
        FreezeAfterTeleport = config.Bind(
            "Settings",
            "KeepNoclipAfterTeleport",
            true,
            "Hold the player in place after teleporting until fresh input");
        SnapCameraAfterTeleport = config.Bind(
            "Settings",
            "SnapCameraAfterTeleport",
            true,
            "Restore the checkpoint's saved camera rotation after teleporting");
        CloseMenuAfterTeleport = config.Bind(
            "Settings",
            "CloseMenuAfterTeleport",
            true,
            "Close the Practice Mod menu after teleporting from the checkpoint browser");
        NoclipSpeed = BindFloat("Settings", "NoclipSpeed", 10f, 1f, 30f, "Noclip Speed");
        NoclipFastMultiplier = BindFloat("Settings", "NoclipFastMultiplier", 3f, 1f, 5f, "Noclip Fast Multiplier");
        SlowMotionScale = BindFloat("Settings", "SlowMotionScale", 0.5f, 0.1f, 1f, "Slow Motion Scale");
        MenuWidthPercent = BindFloat("Settings", "MenuWidthPercent", 25f, 5f, 100f, "Menu width as a percentage of the screen");
        DefaultMenuTab = BindInt("Settings", "DefaultMenuTab", 1, 0, 3,
            "Start page (0=Practice 1=Checkpoints 2=Settings 3=Last Used)");
        LastMenuTab = BindInt("Settings", "LastMenuTab", 1, 0, 2, "Most recently opened menu tab");
        MovementMenuEnabled = config.Bind("Enabled Menus", "Movement", true, "Show the Practice tab");
        CheckpointsMenuEnabled = config.Bind("Enabled Menus", "Checkpoints", true, "Show the Checkpoints tab");
        RagdollDisabled = config.Bind("Player", "RagdollDisabled", false, "Disable Ragdoll");
        ConfigEntry<bool> retiredBallVisualizer = config.Bind("Player", "BallVisualizerEnabled", false, "Retired: replaced by PlayerBallDisplayMode");
        PlayerBallDisplayMode migratedDisplayMode = retiredBallVisualizer.Value
            ? PlayerBallDisplayMode.BallOnly
            : PlayerBallDisplayMode.PlayerOnly;
        config.Remove(retiredBallVisualizer.Definition);
        PlayerBallDisplay = config.Bind(
            "Player",
            "PlayerBallDisplayMode",
            migratedDisplayMode,
            "Visible player and physics-ball models");
        if (!Enum.IsDefined(typeof(PlayerBallDisplayMode), PlayerBallDisplay.Value))
            PlayerBallDisplay.Value = PlayerBallDisplayMode.PlayerOnly;

        PhysicsEnabled = config.Bind("Physics", "PhysicsEnabled", false, "Enable Physics Modifications");
        FrictionEnabled = config.Bind("Physics", "FrictionEnabled", false, "Override Friction");
        Friction = BindFloat("Physics", "Friction", 1f, 0f, 2f, "Friction");
        AccelerationEnabled = config.Bind("Physics", "AccelerationEnabled", false, "Override Acceleration");
        Acceleration = BindFloat("Physics", "Acceleration", 200f, 10f, 400f, "Acceleration");
        DragEnabled = config.Bind("Physics", "DragEnabled", false, "Override Drag");
        Drag = BindFloat("Physics", "Drag", 0.01f, 0f, 0.1f, "Drag");
        ConstantSpeedEnabled = config.Bind("Physics", "ConstantSpeedEnabled", false, "Override Constant Speed");
        ConstantSpeed = BindFloat("Physics", "ConstantSpeed", 10f, 1f, 60f, "Constant Speed");
        GravityEnabled = config.Bind("Physics", "GravityEnabled", false, "Override Gravity");
        Gravity = BindFloat("Physics", "Gravity", 9.8f, 0f, 20f, "Gravity");
        MaxGravityAngleEnabled = config.Bind("Physics", "MaxGravityAngleEnabled", false, "Override Max Gravity Angle");
        MaxGravityAngle = BindFloat("Physics", "MaxGravityAngle", 25f, 0f, 90f, "Max Gravity Angle");
        MaxTorqueEnabled = config.Bind("Physics", "MaxTorqueEnabled", false, "Override Max Torque");
        MaxTorque = BindFloat("Physics", "MaxTorque", 60f, 10f, 200f, "Max Torque");
        GrabAbilityDragEnabled = config.Bind("Physics", "GrabAbilityDragEnabled", false, "Override Grab Ability Drag");
        GrabAbilityDrag = BindFloat("Physics", "GrabAbilityDrag", 5f, 0f, 20f, "Grab Ability Drag");
        GroundBouncinessEnabled = config.Bind("Physics", "GroundBouncinessEnabled", false, "Override Ground Bounciness");
        GroundBounciness = BindFloat("Physics", "GroundBounciness", 0.5f, 0f, 1f, "Ground Bounciness");
        AirBouncinessEnabled = config.Bind("Physics", "AirBouncinessEnabled", false, "Override Air Bounciness");
        AirBounciness = BindFloat("Physics", "AirBounciness", 0.5f, 0f, 1f, "Air Bounciness");
        BallRadiusEnabled = config.Bind("Physics", "BallRadiusEnabled", false, "Override Ball Radius");
        BallRadius = BindFloat("Physics", "BallRadius", 0.25f, 0.1f, 1f, "Ball Radius");

        ScheduleSave();
    }

    public static void Update()
    {
        if (_dirty && Time.realtimeSinceStartup >= _saveAtRealtime)
        {
            Flush();
        }
    }

    public static void Flush()
    {
        if (!_dirty || _config == null) return;

        try
        {
            _config.Save();
            _dirty = false;
        }
        catch (Exception e)
        {
            PracticeModMain.Log?.LogError($"Failed to save Practice Mod settings: {e.Message}");
            _saveAtRealtime = Time.realtimeSinceStartup + 2f;
        }
    }

    private static ConfigEntry<float> BindFloat(
        string section,
        string key,
        float defaultValue,
        float minimum,
        float maximum,
        string description)
    {
        return _config.Bind(
            section,
            key,
            defaultValue,
            new ConfigDescription(description, new AcceptableValueRange<float>(minimum, maximum)));
    }

    private static ConfigEntry<int> BindInt(
        string section,
        string key,
        int defaultValue,
        int minimum,
        int maximum,
        string description)
    {
        return _config.Bind(
            section,
            key,
            defaultValue,
            new ConfigDescription(description, new AcceptableValueRange<int>(minimum, maximum)));
    }

    private static void OnSettingChanged(object sender, SettingChangedEventArgs eventArgs)
    {
        ScheduleSave();
    }

    private static void ScheduleSave()
    {
        _dirty = true;
        _saveAtRealtime = Time.realtimeSinceStartup + SaveDebounceSeconds;
    }
}

internal enum ModAction
{
    Menu,
    Noclip,
    NoclipUp,
    NoclipDown,
    NoclipFast,
    Teleport,
    TimeScale,
    TempCheckpoint,
    PhysicsMod,
}

internal sealed class BindingSlot : IDisposable
{
    private enum SourceType { None, Key, JoystickButton, JoystickAxis }

    private const float AxisPressThreshold = 0.6f;
    private const float AxisReleaseThreshold = 0.35f;

    private readonly ConfigEntry<string> _entry;
    private readonly string _defaultValue;

    private SourceType _type;
    private KeyCode _key;
    private int _elementId;
    private bool _positivePole;
    private string _displayName = "";
    private bool _waitingForRelease;

    public BindingSlot(ConfigFile config, string identifier, string displayName, KeyCode defaultKey)
    {
        _defaultValue = defaultKey == KeyCode.None ? "None" : "Key:" + defaultKey;
        _entry = config.Bind("Keybinds", identifier, _defaultValue, displayName);
        _entry.SettingChanged += OnSettingChanged;
        Parse(_entry.Value);
    }

    public string Label => _type == SourceType.None ? "---" : _displayName;
    public bool IsBound => _type != SourceType.None;

    public void SetKey(KeyCode key)
    {
        _entry.Value = key == KeyCode.None ? "None" : "Key:" + key;
    }

    public void SetJoystickButton(int elementId, string name)
    {
        _entry.Value = $"JoyBtn:{elementId.ToString(CultureInfo.InvariantCulture)}:{name}";
    }

    public void SetJoystickAxis(int elementId, bool positivePole, string name)
    {
        string sign = positivePole ? "+" : "-";
        _entry.Value = $"JoyAxis:{elementId.ToString(CultureInfo.InvariantCulture)}:{sign}:{name} {sign}";
    }

    public void Clear()
    {
        _entry.Value = "None";
    }

    private float ReadAxis()
    {
        float strongest = 0f;
        foreach (var stick in ReInput.controllers.Joysticks)
        {
            float value = stick.GetAxisById(_elementId);
            if (!_positivePole) value = -value;
            if (value > strongest) strongest = value;
        }
        return strongest;
    }

    public bool WasPressedThisFrame()
    {
        if (_type == SourceType.Key) return Input.GetKeyDown(_key);
        if (!ReInput.isReady) return false;

        if (_type == SourceType.JoystickButton)
        {
            foreach (var stick in ReInput.controllers.Joysticks)
                if (stick.GetButtonDownById(_elementId)) return true;
        }
        if (_type != SourceType.JoystickAxis) return false;

        float axis = ReadAxis();
        if (axis < AxisReleaseThreshold) _waitingForRelease = false;
        if (_waitingForRelease || axis <= AxisPressThreshold) return false;
        _waitingForRelease = true;
        return true;
    }

    public bool IsHeld()
    {
        if (_type == SourceType.Key) return Input.GetKey(_key);
        if (!ReInput.isReady) return false;
        if (_type == SourceType.JoystickAxis) return ReadAxis() > AxisPressThreshold;
        if (_type == SourceType.JoystickButton)
        {
            foreach (var stick in ReInput.controllers.Joysticks)
                if (stick.GetButtonById(_elementId)) return true;
        }
        return false;
    }

    private void Parse(string stored)
    {
        if (TryParse(stored)) return;

        PracticeModMain.Log?.LogWarning(
            $"Invalid keybinding value '{stored}' for {_entry.Definition.Key}; resetting to '{_defaultValue}'");

        if (stored != _defaultValue)
        {
            _entry.Value = _defaultValue;
        }
    }

    private bool TryParse(string stored)
    {
        _type = SourceType.None;
        if (stored == "None") return true;
        if (string.IsNullOrEmpty(stored)) return false;

        if (stored.StartsWith("Key:", StringComparison.Ordinal))
        {
            if (!Enum.TryParse(stored.Substring(4), out KeyCode key)
                || key == KeyCode.None || !Enum.IsDefined(typeof(KeyCode), key)) return false;

            _type = SourceType.Key;
            _key = key;
            _displayName = key.ToString();
            return true;
        }

        bool axis = stored.StartsWith("JoyAxis:", StringComparison.Ordinal);
        if (!axis && !stored.StartsWith("JoyBtn:", StringComparison.Ordinal)) return false;

        int count = axis ? 4 : 3;
        string[] parts = stored.Split(new[] { ':' }, count);
        if (parts.Length != count || string.IsNullOrWhiteSpace(parts[count - 1])) return false;
        if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) || id < 0)
            return false;
        if (axis && parts[2] != "+" && parts[2] != "-") return false;

        _type = axis ? SourceType.JoystickAxis : SourceType.JoystickButton;
        _elementId = id;
        _positivePole = axis && parts[2] == "+";
        _displayName = parts[count - 1];
        _waitingForRelease = axis;
        return true;
    }

    public void Dispose()
    {
        _entry.SettingChanged -= OnSettingChanged;
    }

    private void OnSettingChanged(object sender, EventArgs eventArgs)
    {
        Parse(_entry.Value);
    }
}

internal sealed class KeyBinding : IDisposable
{
    public ModAction Action { get; }
    public string DisplayName { get; }
    public BindingSlot Primary { get; }
    public BindingSlot Secondary { get; }

    public KeyBinding(ConfigFile config, ModAction action, string displayName, KeyCode defaultKey)
    {
        Action = action;
        DisplayName = displayName;
        string identifier = action.ToString();
        Primary = new BindingSlot(config, identifier + "Binding1", displayName + " (Key 1)", defaultKey);
        Secondary = new BindingSlot(config, identifier + "Binding2", displayName + " (Key 2)", KeyCode.None);
    }

    public bool WasPressedThisFrame()
    {
        // Don't short circuit this. Both bindings have to see button up.
        return Primary.WasPressedThisFrame() | Secondary.WasPressedThisFrame();
    }

    public bool IsHeld() => Primary.IsHeld() || Secondary.IsHeld();

    public BindingSlot Slot(bool primary) => primary ? Primary : Secondary;

    public void Dispose()
    {
        Primary.Dispose();
        Secondary.Dispose();
    }
}
