using PracticeMod.UI;
using System.Reflection;
using HarmonyLib;
using Isto.Core.Inputs;
using Isto.GTW.Camera;
using Isto.GTW.Inputs;
using Isto.GTW.Player;
using PracticeMod.Checkpoints;
using RewiredJoystick = Rewired.Joystick;
using UnityEngine;

namespace PracticeMod;

internal static class NoclipController
{
    private static readonly FieldInfo PositionDampingField =
        typeof(PlayerVirtualCameraController).GetField(
            "_defaultCameraPositionDamping",
            BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo RotationDampingField =
        typeof(PlayerVirtualCameraController).GetField(
            "_defaultCameraRotationDamping",
            BindingFlags.NonPublic | BindingFlags.Instance);

    private static PlayerController _controller;
    private static PlayerVirtualCameraController _dampingCamera;
    private static Vector3 _positionDamping;
    private static Vector3 _rotationDamping;
    private static bool _haveDamping;

    public static bool IsActive => OwnsNativeNoclipState();

    public static void Toggle()
    {
        PlayerController controller = PlayerContext.Controller;
        if (controller == null) return;

        if (_controller == controller)
        {
            DisableManual();
        }
        else
        {
            EnableManual(controller, notify: true);
        }
    }

    public static void Update()
    {
        if (_controller == null) return;
        if (_controller != PlayerContext.Controller)
        {
            ClearForLifecycle();
            return;
        }
        if (!OwnsNativeNoclipState())
        {
            PlayerController controller = _controller;
            _controller = null;
            if (controller.IsMoveState)
            {
                controller.PlayerVirtualCameraController?.SetDefaultCameraDamping();
            }
            ReadDamping(null);
            return;
        }

        // HACK: Noclip sets the damping back to zero. Doing this once on entry doesn't cut it.
        ApplyDamping(_controller);
    }

    internal static bool SuspendManualForTeleport(PlayerController controller)
    {
        if (_controller != controller) return false;

        _controller = null;
        ExitNativeNoclip(controller);
        return true;
    }

    internal static void RestoreManualAfterTeleport(PlayerController controller)
    {
        EnableManual(controller, notify: false);
    }

    internal static bool HandleNativeMovement(PlayerController controller)
    {
        if (controller == null || controller != _controller) return false;

        Transform transform = controller.PlayerTransform;
        if (transform == null || Time.deltaTime <= 0f) return true;

        Vector3 movement = GameInput.ReadNoclipMovement(controller);
        if (movement.sqrMagnitude <= 0f) return true;

        float speed = ModConfig.NoclipSpeed.Value;
        if (GameInput.IsNoclipFast())
        {
            speed *= ModConfig.NoclipFastMultiplier.Value;
        }
        transform.position += movement * speed * Time.deltaTime;
        return true;
    }

    internal static void ClearForLifecycle()
    {
        PlayerController controller = _controller;
        _controller = null;
        ExitNativeNoclip(controller);
    }

    private static void EnableManual(PlayerController controller, bool notify)
    {
        if (controller == null) return;
        if (_controller != null && _controller != controller)
        {
            ClearForLifecycle();
        }
        if (controller.IsRagdollState)
        {
            controller.ChangeToMoveState();
        }
        if (!controller.IsMoveState && controller.CurrentState != controller._noClipState)
        {
            if (notify)
            {
                NotificationController.Show("Noclip is unavailable in the current state");
            }
            return;
        }

        ReadDamping(controller.PlayerVirtualCameraController);
        _controller = controller;
        if (controller.CurrentState != controller._noClipState)
        {
            controller.ChangeToCustomState(controller._noClipState);
        }
        if (notify)
        {
            NotificationController.Show("Noclip Enabled");
        }
    }

    private static void DisableManual()
    {
        PlayerController controller = _controller;
        _controller = null;
        ExitNativeNoclip(controller);
        NotificationController.Show("Noclip Disabled");
    }

    private static void ExitNativeNoclip(PlayerController controller)
    {
        if (controller == null) return;
        if (controller.CurrentState == controller._noClipState)
        {
            controller.ChangeToMoveState();
        }
        if (controller.IsMoveState)
        {
            controller.PlayerVirtualCameraController?.SetDefaultCameraDamping();
        }
        ReadDamping(null);
    }

    private static void ApplyDamping(PlayerController controller)
    {
        var camera = controller.PlayerVirtualCameraController;
        if (camera == null) return;
        if (!ReferenceEquals(camera, _dampingCamera)) ReadDamping(camera);
        if (_haveDamping)
            camera.SetCameraDamping(_positionDamping, _rotationDamping);
    }

    private static void ReadDamping(PlayerVirtualCameraController camera)
    {
        _dampingCamera = camera;
        _haveDamping = false;
        if (camera == null) return;

        if (PositionDampingField?.GetValue(camera) is Vector3 position &&
            RotationDampingField?.GetValue(camera) is Vector3 rotation)
        {
            _positionDamping = position;
            _rotationDamping = rotation;
            _haveDamping = true;
        }
        else
        {
            PracticeModMain.Log.LogWarning("Couldn't read the default camera damping for noclip.");
        }
    }

    private static bool OwnsNativeNoclipState()
    {
        return _controller != null
            && _controller == PlayerContext.Controller
            && _controller.CurrentState == _controller._noClipState;
    }
}

[HarmonyPatch(typeof(PlayerController), nameof(PlayerController.UpdateNoClipMovements))]
internal static class NoclipHarmonyPatches
{
    [HarmonyPrefix]
    private static bool Prefix(PlayerController __instance)
    {
        return !TeleportController.HandleNativeMovement(__instance)
            && !NoclipController.HandleNativeMovement(__instance);
    }
}

internal static class GameInput
{
    private const float ReleaseAxisThreshold = 0.25f;

    public static Vector3 ReadNoclipMovement(PlayerController controller)
    {
        Camera activeCamera = Camera.main;
        Transform view = activeCamera != null ? activeCamera.transform : null;

        if (controller == null || controller.InputControls == null || view == null) return Vector3.zero;

        float horizontal = controller.InputControls.GetAxis(Controls.MovementAxis.MoveHorizontal);
        float vertical = controller.InputControls.GetAxis(Controls.MovementAxis.MoveVertical);

        // AimTarget picks up the player tilt. W should go where the camera is looking.
        Vector3 movement = view.forward * vertical + view.right * horizontal;
        if (ModConfig.NoclipUpKey.IsHeld())
        {
            movement += Vector3.up;
        }
        if (ModConfig.NoclipDownKey.IsHeld())
        {
            movement -= Vector3.up;
        }

        return Vector3.ClampMagnitude(movement, 1f);
    }

    public static bool IsNoclipFast()
    {
        return ModConfig.NoclipFastKey.IsHeld();
    }

    public static bool WasNativeRespawnPressed(PlayerController controller)
    {
        return controller != null
            && controller.InputControls != null
            && (controller.InputControls.GetButtonDown(GTWUserActions.RESPAWNACTIVECHECKPOINT)
                || controller.InputControls.GetButtonDown(GTWUserActions.RESPAWNSTARTINGCHECKPOINT));
    }

    public static bool WasAnyButtonPressed()
    {
        if (Input.anyKeyDown) return true;

        if (!Rewired.ReInput.isReady) return false;

        foreach (RewiredJoystick joystick in Rewired.ReInput.controllers.Joysticks)
        {
            if (joystick.GetAnyButtonDown()) return true;
        }

        return false;
    }

    public static int ReadTeleportReleaseAxisMask(PlayerController controller)
    {
        if (controller == null || controller.InputControls == null) return 0;

        int active = 0;
        AddAxisPoleToMask(
            controller.InputControls.GetAxis(Controls.MovementAxis.MoveHorizontal), 1 << 0, 1 << 1, ref active);
        AddAxisPoleToMask(
            controller.InputControls.GetAxis(Controls.MovementAxis.MoveVertical), 1 << 2, 1 << 3, ref active);
        AddAxisPoleToMask(
            controller.InputControls.GetAxis(Controls.MovementAxis.SecondaryHorizontal), 1 << 4, 1 << 5, ref active);
        AddAxisPoleToMask(
            controller.InputControls.GetAxis(Controls.MovementAxis.SecondaryVertical), 1 << 6, 1 << 7, ref active);
        AddBindingToMask(ModConfig.NoclipUpKey, 8, ref active);
        AddBindingToMask(ModConfig.NoclipDownKey, 10, ref active);
        AddBindingToMask(ModConfig.NoclipFastKey, 12, ref active);
        return active;
    }

    private static void AddAxisPoleToMask(
        float value,
        int positiveBit,
        int negativeBit,
        ref int active)
    {
        if (value > ReleaseAxisThreshold)
        {
            active |= positiveBit;
        }
        else if (value < -ReleaseAxisThreshold)
        {
            active |= negativeBit;
        }
    }

    private static void AddBindingToMask(KeyBinding binding, int bitOffset, ref int active)
    {
        if (binding.Primary.IsHeld())
        {
            active |= 1 << bitOffset;
        }
        if (binding.Secondary.IsHeld())
        {
            active |= 1 << (bitOffset + 1);
        }
    }
}

internal static class TeleportController
{
    private enum TeleportPhase
    {
        None,
        Loading,
        Holding,
    }

    private static TeleportPhase _phase;
    private static PlayerController _controller;
    private static bool _restoreManualNoclip;
    private static bool _holdAfterLoading;
    private static Quaternion? _desiredCameraRotation;
    private static Vector3 _holdVelocity;
    private static Vector3 _holdAngularVelocity;
    private static int _holdEnteredFrame = -1;
    private static int _holdInputMask;

    public static bool Begin(TeleportRequest request)
    {
        // If the player is in a state that doesn't allow teleporting we cant do anything (I think?)
        PlayerController controller = PlayerContext.Controller;
        if (controller == null || controller.Rigidbody == null || request == null) return false;

        bool restoreManualNoclip = _phase != TeleportPhase.None && _restoreManualNoclip;
        CancelForRestart();
        restoreManualNoclip |= NoclipController.SuspendManualForTeleport(controller);

        if (controller.IsRagdollState)
        {
            controller.ChangeToMoveState();
        }
        else if (controller.CurrentState == controller._noClipState)
        {
            controller.ChangeToMoveState();
            controller.PlayerVirtualCameraController?.SetDefaultCameraDamping();
        }

        if (!controller.IsMoveState)
        {
            PracticeModMain.Log.LogWarning(
                $"Teleport rejected while player is in state {controller.CurrentState?.GetType().Name ?? "<none>"}.");
            return false;
        }

        Quaternion? desiredCameraRotation = CheckpointController.ToUnity(request.CameraRotation);
        if (!request.RestoreCameraRotation)
        {
            desiredCameraRotation = controller.PlayerVirtualCameraController?.AimTarget != null
                ? controller.PlayerVirtualCameraController.AimTarget.rotation
                : (Quaternion?)null;
        }

        Vector3 position = CheckpointController.ToUnity(request.Position);
        Quaternion playerRotation = CheckpointController.ToUnity(request.PlayerRotation);
        Vector3 linearVelocity = CheckpointController.ToUnity(request.LinearVelocity);
        Vector3 angularVelocity = CheckpointController.ToUnity(request.AngularVelocity);

        controller.TeleportCharacter(position, playerRotation);
        controller.ResetVelocityToZero();
        if (linearVelocity.sqrMagnitude > Mathf.Epsilon)
        {
            controller.SetDirection(linearVelocity);
        }

        if (controller.PlayerVirtualCameraController != null)
        {
            controller.PlayerVirtualCameraController.UpdateCamera(instantUpdate: true);
            ApplyCameraRotation(controller, desiredCameraRotation);
        }
        controller.ChangeToWaitForSectionLoadingState(linearVelocity, angularVelocity);

        _controller = controller;
        _phase = TeleportPhase.Loading;
        _restoreManualNoclip = restoreManualNoclip;
        _holdAfterLoading = request.FreezeAfterTeleport;
        _desiredCameraRotation = desiredCameraRotation;
        GameTime.ReleaseMenuFreezeForTeleport();
        return true;
    }

    public static void Update()
    {
        if (_phase == TeleportPhase.Loading)
        {
            UpdateLoading();
        }
        else if (_phase == TeleportPhase.Holding)
        {
            UpdateHold();
        }
    }

    internal static bool HandleNativeMovement(PlayerController controller)
    {
        return _phase == TeleportPhase.Holding
            && controller != null
            && controller == _controller;
    }

    public static void ClearForLifecycle()
    {
        PlayerController controller = _controller;
        TeleportPhase phase = _phase;
        Vector3 velocity = _holdVelocity;
        Vector3 angularVelocity = _holdAngularVelocity;
        Clear();

        if (phase == TeleportPhase.Holding && controller != null)
        {
            ExitNativeHold(controller);
            if (controller.IsMoveState)
            {
                controller.SetVelocity(velocity, angularVelocity);
            }
        }
        NoclipController.ClearForLifecycle();
    }

    private static void UpdateLoading()
    {
        PlayerController controller = _controller;
        if (controller == null || controller != PlayerContext.Controller)
        {
            Clear();
            return;
        }
        if (controller.CurrentState == controller._waitForSectionLoading) return;

        if (!controller.IsMoveState)
        {
            Clear();
            return;
        }

        ApplyCameraRotation(controller, _desiredCameraRotation);
        _desiredCameraRotation = null;
        if (!_holdAfterLoading)
        {
            bool restoreManual = _restoreManualNoclip;
            Clear();
            if (restoreManual)
            {
                NoclipController.RestoreManualAfterTeleport(controller);
            }
            return;
        }

        Rigidbody rigidbody = controller.Rigidbody;
        _holdVelocity = rigidbody != null ? rigidbody.linearVelocity : Vector3.zero;
        _holdAngularVelocity = rigidbody != null ? rigidbody.angularVelocity : Vector3.zero;
        _phase = TeleportPhase.Holding;
        _holdEnteredFrame = Time.frameCount;
        _holdInputMask = GameInput.ReadTeleportReleaseAxisMask(controller);
        // HACKHACK: Borrow noclip for the hold. We eat the movement in UpdateNoClipMovements.
        if (controller.CurrentState != controller._noClipState)
        {
            controller.ChangeToCustomState(controller._noClipState);
        }
    }

    private static void UpdateHold()
    {
        PlayerController controller = _controller;
        if (controller == null || controller != PlayerContext.Controller)
        {
            Clear();
            return;
        }

        if (controller.CurrentState != controller._noClipState)
        {
            bool respawning = GameInput.WasNativeRespawnPressed(controller);
            bool restoreManual = _restoreManualNoclip && !respawning;
            Vector3 velocity = _holdVelocity;
            Vector3 angularVelocity = _holdAngularVelocity;
            Clear();
            if (controller.IsMoveState)
            {
                controller.PlayerVirtualCameraController?.SetDefaultCameraDamping();
                if (restoreManual)
                {
                    NoclipController.RestoreManualAfterTeleport(controller);
                }
                else if (!respawning)
                {
                    controller.SetVelocity(velocity, angularVelocity);
                }
            }
            return;
        }

        int inputMask = GameInput.ReadTeleportReleaseAxisMask(controller);
        if (Time.frameCount == _holdEnteredFrame)
        {
            _holdInputMask = inputMask;
            return;
        }

        // Holding forward across a teleport doesn't count as pressing forward.
        bool freshAxis = (inputMask & ~_holdInputMask) != 0;
        _holdInputMask = inputMask;
        if (GameInput.WasAnyButtonPressed() || freshAxis)
        {
            ReleaseHold();
        }
    }

    private static void ReleaseHold()
    {
        bool restoreManualNoclip = _restoreManualNoclip;
        PlayerController controller = _controller;
        Vector3 velocity = _holdVelocity;
        Vector3 angularVelocity = _holdAngularVelocity;
        Clear();

        if (restoreManualNoclip
            && controller != null
            && controller.CurrentState == controller._noClipState)
        {
            NoclipController.RestoreManualAfterTeleport(controller);
            return;
        }

        ExitNativeHold(controller);
        if (controller == null || !controller.IsMoveState) return;
        controller.SetVelocity(velocity, angularVelocity);
    }

    private static void CancelForRestart()
    {
        PlayerController controller = _controller;
        TeleportPhase phase = _phase;
        Clear();
        if (controller == null || controller != PlayerContext.Controller) return;
        if (phase == TeleportPhase.Loading
            && controller.CurrentState == controller._waitForSectionLoading)
        {
            controller.ChangeToMoveState();
        }
        else if (phase == TeleportPhase.Holding)
        {
            ExitNativeHold(controller);
        }
    }

    private static void ExitNativeHold(PlayerController controller)
    {
        if (controller == null) return;
        if (controller.CurrentState == controller._noClipState)
        {
            controller.ChangeToMoveState();
        }
        if (controller.IsMoveState)
        {
            controller.PlayerVirtualCameraController?.SetDefaultCameraDamping();
        }
    }

    private static void Clear()
    {
        _phase = TeleportPhase.None;
        _controller = null;
        _restoreManualNoclip = false;
        _holdAfterLoading = false;
        _desiredCameraRotation = null;
        _holdVelocity = Vector3.zero;
        _holdAngularVelocity = Vector3.zero;
        _holdEnteredFrame = -1;
        _holdInputMask = 0;
    }

    private static void ApplyCameraRotation(PlayerController controller, Quaternion? rotation)
    {
        if (!rotation.HasValue || controller?.PlayerVirtualCameraController == null) return;

        Vector3 cameraEuler = rotation.Value.eulerAngles;
        float signedPitch = Mathf.DeltaAngle(0f, cameraEuler.x);
        controller.PlayerVirtualCameraController.SetCameraRotation(
            new Vector2(signedPitch, cameraEuler.y));
    }
}
