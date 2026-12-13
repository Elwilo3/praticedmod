using System.Reflection;
using HarmonyLib;
using Isto.GTW.Player;
using UnityEngine;

namespace PracticeMod;

internal static class PhysicsController
{
    private static readonly FieldInfo PresetField =
        typeof(TorquePhysics).GetField("_playerPhysicsPreset", BindingFlags.NonPublic | BindingFlags.Instance);

    private static PlayerController _controller;
    private static TorquePlayerPhysicsPreset _preset;
    private static float? _acceleration, _drag, _gravity, _angle, _torque, _grabDrag;
    private static float? _groundBounce, _airBounce, _radius;
    private static AnimationCurve _originalFrictionCurve;
    private static AnimationCurve _appliedFrictionCurve;
    private static float? _lastAppliedFriction;

    private static Transform _displayDebugBall;
    private static Transform _displayModelRoot;
    private static bool _originalDebugBallVisible;
    private static bool _originalModelVisible;

    public static void Update()
    {
        RefreshBinding();
        UpdateRagdollState();
        UpdateDisplay();

        if (_preset != null) ApplyPhysics(ModConfig.PhysicsEnabled.Value);
    }

    private static void ApplyPhysics(bool on)
    {
        SyncFriction(on && ModConfig.FrictionEnabled.Value, ModConfig.Friction.Value);
        Set(ref _preset.acceleration, ref _acceleration, on && ModConfig.AccelerationEnabled.Value, ModConfig.Acceleration.Value);
        Set(ref _preset.velocityDrag, ref _drag, on && ModConfig.DragEnabled.Value, ModConfig.Drag.Value);
        Set(ref _preset.gravity, ref _gravity, on && ModConfig.GravityEnabled.Value, ModConfig.Gravity.Value);
        Set(ref _preset.maxGravityAngle, ref _angle, on && ModConfig.MaxGravityAngleEnabled.Value, ModConfig.MaxGravityAngle.Value);
        Set(ref _preset.maxTorque, ref _torque, on && ModConfig.MaxTorqueEnabled.Value, ModConfig.MaxTorque.Value);
        Set(ref _preset.grabAbilityDrag, ref _grabDrag, on && ModConfig.GrabAbilityDragEnabled.Value, ModConfig.GrabAbilityDrag.Value);
        Set(ref _preset.groundedBounciness, ref _groundBounce, on && ModConfig.GroundBouncinessEnabled.Value, ModConfig.GroundBounciness.Value);
        Set(ref _preset.airBounciness, ref _airBounce, on && ModConfig.AirBouncinessEnabled.Value, ModConfig.AirBounciness.Value);
        Set(ref _preset.ballRadius, ref _radius, on && ModConfig.BallRadiusEnabled.Value, ModConfig.BallRadius.Value);
    }

    private static void Set(ref float field, ref float? original, bool enabled, float value)
    {
        if (enabled)
        {
            original ??= field;
            field = value;
        }
        else if (original.HasValue)
        {
            field = original.Value;
            original = null;
        }
    }

    public static void Restore()
    {
        if (_preset != null) ApplyPhysics(false);
        _acceleration = _drag = _gravity = _angle = _torque = _grabDrag = null;
        _groundBounce = _airBounce = _radius = _lastAppliedFriction = null;
        _originalFrictionCurve = _appliedFrictionCurve = null;
        RestoreDisplay();
        _controller = null;
        _preset = null;
    }

    private static void RefreshBinding()
    {
        PlayerController controller = PlayerContext.Controller;
        if (ReferenceEquals(controller, _controller)) return;

        // Put these back first. The new player can have the same goddamn preset.
        Restore();
        _controller = controller;
        if (controller == null) return;
        BindDisplay(controller);
        if (controller.TorquePhysics == null) return;
        _preset = PresetField?.GetValue(controller.TorquePhysics) as TorquePlayerPhysicsPreset;
        if (_preset == null) PracticeModMain.Log.LogWarning("Couldn't find the physics preset.");
    }

    private static void SyncFriction(bool enabled, float value)
    {
        if (!enabled)
        {
            if (!_lastAppliedFriction.HasValue) return;
            _preset.slopeFrictionCurve = _originalFrictionCurve;
            _originalFrictionCurve = _appliedFrictionCurve = null;
            _lastAppliedFriction = null;
            return;
        }

        if (_lastAppliedFriction == value && ReferenceEquals(_preset.slopeFrictionCurve, _appliedFrictionCurve)) return;
        if (!_lastAppliedFriction.HasValue) _originalFrictionCurve = _preset.slopeFrictionCurve;
        _appliedFrictionCurve = CreateFrictionOverrideCurve(_originalFrictionCurve, value);
        _lastAppliedFriction = value;
        if (_appliedFrictionCurve != null) _preset.slopeFrictionCurve = _appliedFrictionCurve;
    }

    private static AnimationCurve CreateFrictionOverrideCurve(AnimationCurve original, float value)
    {
        if (original == null) return null;

        // AnimationCurve.keys returns a copy. For once this is what we want.
        Keyframe[] keys = original.keys;
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i].value = value;
        }

        return new AnimationCurve(keys)
        {
            preWrapMode = original.preWrapMode,
            postWrapMode = original.postWrapMode,
        };
    }

    private static void UpdateRagdollState()
    {
        if (_controller != null && ModConfig.RagdollDisabled.Value && _controller.IsRagdollState)
        {
            _controller.ChangeToMoveState();
        }
    }

    private static void UpdateDisplay()
    {
        PlayerBallDisplayMode mode = ModConfig.PlayerBallDisplay.Value;
        bool showBall = mode != PlayerBallDisplayMode.PlayerOnly;
        bool showPlayer = mode != PlayerBallDisplayMode.BallOnly;

        if (_displayDebugBall != null && _displayDebugBall.gameObject.activeSelf != showBall)
        {
            _displayDebugBall.gameObject.SetActive(showBall);
        }

        if (_displayModelRoot != null && _displayModelRoot.gameObject.activeSelf != showPlayer)
        {
            _displayModelRoot.gameObject.SetActive(showPlayer);
        }
    }

    private static void BindDisplay(PlayerController controller)
    {
        _displayDebugBall = controller.DebugBallTransform;
        _displayModelRoot = controller.PlayerModelController != null
            ? controller.PlayerModelController.ModelRoot
            : null;

        _originalDebugBallVisible = _displayDebugBall != null
            && _displayDebugBall.gameObject.activeSelf;
        _originalModelVisible = _displayModelRoot != null
            && _displayModelRoot.gameObject.activeSelf;
    }

    private static void RestoreDisplay()
    {
        if (_displayDebugBall != null
            && _displayDebugBall.gameObject.activeSelf != _originalDebugBallVisible)
        {
            _displayDebugBall.gameObject.SetActive(_originalDebugBallVisible);
        }

        if (_displayModelRoot != null
            && _displayModelRoot.gameObject.activeSelf != _originalModelVisible)
        {
            _displayModelRoot.gameObject.SetActive(_originalModelVisible);
        }

        _displayDebugBall = null;
        _displayModelRoot = null;
    }
}

[HarmonyPatch(typeof(PlayerController), nameof(PlayerController.UpdateDirectionalVectorsAndSpeed))]
internal static class PhysicsHarmonyPatches
{
    [HarmonyPostfix]
    private static void Postfix(PlayerController __instance)
    {
        if (!ModConfig.PhysicsEnabled.Value || !ModConfig.ConstantSpeedEnabled.Value) return;

        // The early out in the game code doesn't skip our postfix.
        if (Time.timeScale == 0f || Mathf.Approximately(Time.deltaTime, 0f)) return;

        if (__instance != PlayerController.CurrentPlayer) return;

        Rigidbody rigidbody = __instance.Rigidbody;
        if (!__instance.IsMoveState || rigidbody == null || rigidbody.isKinematic) return;

        Vector3 velocity = rigidbody.linearVelocity;
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
        if (horizontal.sqrMagnitude <= 0.0001f) return;

        horizontal = horizontal.normalized * ModConfig.ConstantSpeed.Value;
        rigidbody.linearVelocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
    }
}
