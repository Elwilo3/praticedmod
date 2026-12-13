using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Isto.GTW.Player;
using PracticeMod.Checkpoints;
using PracticeMod.UI;
using UnityEngine;

namespace PracticeMod;

internal static class CheckpointController
{
    private static CheckpointRepository _repository;
    private static string _recoveryPath;

    public static CheckpointLibrary Library { get; private set; }
    public static string RecoveryError { get; private set; }
    public static bool RecoveryRequired => RecoveryError != null;
    public static bool BackupAvailable => File.Exists(_repository.BackupPath);
    public static bool IsMemoryOnly { get; private set; }
    public static string SelectedCheckpointId { get; private set; }
    public static CheckpointRecord SelectedCheckpoint => FindCheckpoint(SelectedCheckpointId);

    private static string ConfigFolder => Path.Combine(Paths.ConfigPath, "PracticeMod");
    public static string LibraryFilePath => Path.Combine(ConfigFolder, "checkpoints-v2.json");
    private static string LegacyFilePath => Path.Combine(ConfigFolder, "customcheckpoints.txt");
    private static string OriginalLegacyFilePath => Path.Combine(Paths.ConfigPath, "customcheckpoints.txt");

    public static void Load()
    {
        _repository = new CheckpointRepository(LibraryFilePath);
        _recoveryPath = LibraryFilePath;
        try
        {
            if (File.Exists(LibraryFilePath))
            {
                OpenLibrary(_repository.Load());
                return;
            }
            if (BackupAvailable)
                throw new IOException("The checkpoint file is missing, but a backup is available.");

            // Only seed these once. If somebody deletes Moon, leave it deleted.
            _recoveryPath = File.Exists(LegacyFilePath) ? LegacyFilePath : OriginalLegacyFilePath;
            OpenLibrary(File.Exists(_recoveryPath)
                ? CheckpointRepository.ImportLegacy(_recoveryPath)
                : CreateStarterLibrary());

            if (!_repository.TrySave(Library, out var error))
            {
                IsMemoryOnly = true;
                PracticeModMain.Log.LogError("Checkpoints are session-only: " + error);
            }
        }
        catch (Exception exception)
        {
            StartEmptyRecoverySession();
            RecoveryError = exception.Message;
            PracticeModMain.Log.LogError("Could not load checkpoints: " + RecoveryError);
        }
    }

    private static void OpenLibrary(CheckpointLibrary library)
    {
        Library = library;
        RecoveryError = null;
        IsMemoryOnly = false;
        var temp = Library.FindTempCheckpoint();
        if (temp?.Name == "Quick Checkpoint") temp.Name = "Temp Checkpoint";
        EnsureSelection();
    }

    public static bool TryUseBackup(out string error)
    {
        try
        {
            OpenLibrary(_repository.Load(restoreBackup: true));
            error = null;
            return true;
        }
        catch (Exception exception)
        {
            error = "Failed to restore the checkpoint backup: " + exception.Message;
            return false;
        }
    }

    public static void StartEmptyRecoverySession()
    {
        OpenLibrary(CheckpointLibrary.CreateEmpty());
        IsMemoryOnly = true;
    }

    public static void CopyDamagedFileLocation()
    {
        GUIUtility.systemCopyBuffer = _recoveryPath;
    }

    public static bool SelectCheckpoint(string checkpointId)
    {
        if (FindCheckpoint(checkpointId) == null) return false;

        SelectedCheckpointId = checkpointId;
        return true;
    }

    public static bool TeleportSelected()
    {
        var checkpoint = SelectedCheckpoint;
        if (checkpoint == null)
        {
            ShowError("No checkpoint is selected.");
            return false;
        }

        var body = PlayerContext.Controller?.Rigidbody;
        if (body == null)
        {
            ShowError("Player is not ready.");
            return false;
        }

        GetCheckpointDefaults(checkpoint.ParentFolderId, out bool freeze, out bool camera);
        var state = checkpoint.State;
        var options = checkpoint.Teleport;
        var request = new TeleportRequest
        {
            Position = state.Position,
            PlayerRotation = state.PlayerRotation,
            CameraRotation = state.CameraRotation,
            LinearVelocity = ResolveVelocity(options.LinearVelocityMode, state.LinearVelocity,
                FromUnity(body.linearVelocity), options.CustomLinearVelocity),
            AngularVelocity = ResolveVelocity(options.AngularVelocityMode, state.AngularVelocity,
                FromUnity(body.angularVelocity), options.CustomAngularVelocity),
            FreezeAfterTeleport = ResolveOverride(options.FreezeAfterTeleport, freeze),
            RestoreCameraRotation = ResolveOverride(options.SnapCamera, camera)
        };

        if (!TeleportController.Begin(request))
        {
            NotificationController.Show("Teleport failed");
            return false;
        }

        NotificationController.Show("Teleported to checkpoint");
        PracticeModMain.Log?.LogInfo("Teleported to checkpoint: " + checkpoint.Name);
        return true;
    }

    public static CheckpointRecord FindCheckpoint(string checkpointId)
    {
        return Library.FindCheckpoint(checkpointId);
    }

    public static IReadOnlyList<EntryRef> GetEntries(string folderId)
    {
        IReadOnlyList<EntryRef> children = Library.FindFolder(folderId)?.ChildOrder;
        return children ?? Array.Empty<EntryRef>();
    }

    public static bool FolderExists(string folderId)
    {
        return Library.FindFolder(folderId) != null;
    }

    public static string GetEntryName(EntryRef entry)
    {
        if (entry == null) return null;
        if (entry.Kind == CheckpointEntryKind.Folder) return Library.FindFolder(entry.Id)?.Name;
        return FindCheckpoint(entry.Id)?.Name;
    }

    public static string GetParentFolderId(EntryRef entry)
    {
        if (entry == null) return null;
        return entry.Kind == CheckpointEntryKind.Folder
            ? Library.FindFolder(entry.Id)?.ParentFolderId
            : Library.FindCheckpoint(entry.Id)?.ParentFolderId;
    }

    private static bool CheckName(string name, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(name)) error = "The name cannot be empty.";
        else if (name.Trim().Length > 128) error = "Names cannot be longer than 128 characters.";
        else if (name.Contains("\n") || name.Contains("\r")) error = "Names cannot contain line breaks.";
        return error == null;
    }

    private static bool TryGetFolder(string id, out FolderRecord folder, out string error)
    {
        folder = Library.FindFolder(id);
        error = folder == null ? "Folder no longer exists." : null;
        return folder != null;
    }

    public static bool TryCreateFolder(string parentId, string name, out FolderRecord created, out string error)
    {
        created = null;
        if (!CheckName(name, out error)) return false;
        if (!TryGetFolder(parentId, out var parent, out error)) return false;
        var folder = Library.AddFolder(parent, name.Trim());
        if (!SaveEdit(out error)) return false;
        created = folder;
        return true;
    }

    public static bool TryCreateCheckpointFromCurrent(
        string parentId, string name, out CheckpointRecord created, out string error)
    {
        created = null;
        if (!CheckName(name, out error)) return false;
        if (!TryGetFolder(parentId, out var parent, out error)) return false;
        if (!TryCaptureCurrentState(out var state, out error)) return false;
        var point = Library.AddCheckpoint(parent, name.Trim(), state);
        if (!SaveEdit(out error)) return false;
        created = point;
        return true;
    }

    public static bool TrySaveCheckpointDraft(CheckpointRecord draft, out string error)
    {
        if (!CheckName(draft.Name, out error)) return false;
        var point = FindCheckpoint(draft.Id);
        if (point == null || !draft.State.NormalizeRotations())
        {
            error = "Invalid checkpoint or rotation.";
            return false;
        }
        point.Name = draft.Name.Trim();
        point.State = draft.State;
        point.Teleport = draft.Teleport;
        return SaveEdit(out error);
    }

    public static bool TrySaveFolderDraft(FolderRecord draft, out string error)
    {
        if (!CheckName(draft.Name, out error)) return false;
        if (!TryGetFolder(draft.Id, out var folder, out error)) return false;
        folder.Name = draft.Name.Trim();
        folder.FreezeAfterTeleport = draft.FreezeAfterTeleport;
        folder.SnapCamera = draft.SnapCamera;
        return SaveEdit(out error);
    }

    public static bool TryMove(EntryRef entry, string folderId, int index, out string error)
    {
        return Library.TryMove(entry, folderId, index, out error) && SaveEdit(out error);
    }

    public static bool TryDelete(EntryRef entry, out string error)
    {
        return Library.TryDelete(entry, out error) && SaveEdit(out error);
    }

    public static void CaptureTempCheckpoint()
    {
        if (RecoveryRequired)
        {
            ShowError("Choose a recovery option in the Checkpoints menu first.");
            return;
        }
        if (!TryCaptureCurrentState(out var state, out var error))
        {
            ShowError(error);
            return;
        }
        var temp = Library.SetTempCheckpoint(state);
        if (!SaveEdit(out error))
        {
            ShowError(error);
            return;
        }

        SelectedCheckpointId = temp.Id;
        NotificationController.Show(IsMemoryOnly
            ? "Temp checkpoint updated for this session"
            : "Temp checkpoint saved");
    }

    public static bool TryCaptureCurrentState(out CheckpointState state, out string error)
    {
        state = null;
        error = null;
        PlayerController controller = PlayerContext.Controller;
        if (controller == null || controller.Rigidbody == null || controller.PlayerTransform == null)
        {
            error = "Player is not ready.";
            return false;
        }

        if (controller.IsRagdollState)
        {
            error = "Exit ragdoll before capturing a checkpoint.";
            return false;
        }

        Transform cameraAimTarget = controller.PlayerVirtualCameraController?.AimTarget;
        if (cameraAimTarget == null)
        {
            error = "Camera is not ready.";
            return false;
        }

        Quaternion cameraRotation = cameraAimTarget.rotation;
        Rigidbody body = controller.Rigidbody;
        state = new CheckpointState
        {
            Position = FromUnity(controller.PlayerTransform.position),
            PlayerRotation = FromUnity(controller.PlayerTransform.rotation),
            CameraRotation = FromUnity(cameraRotation),
            LinearVelocity = FromUnity(body.linearVelocity),
            AngularVelocity = FromUnity(body.angularVelocity),
        };
        if (state.NormalizeRotations()) return true;
        error = "Invalid player position, rotation or velocity.";
        return false;
    }

    public static bool TryCaptureCurrentPosition(out CheckpointVector3 position, out string error)
    {
        position = CheckpointVector3.Zero;
        PlayerController controller = PlayerContext.Controller;
        if (controller == null || controller.PlayerTransform == null)
        {
            error = "Player is not ready.";
            return false;
        }

        position = FromUnity(controller.PlayerTransform.position);
        error = null;
        return true;
    }

    public static string GetFolderPath(string folderId)
    {
        IReadOnlyList<FolderRecord> breadcrumbs = Library.GetBreadcrumbs(folderId);
        if (breadcrumbs.Count == 0) return "Unknown folder";

        string[] names = new string[breadcrumbs.Count];
        for (int i = 0; i < breadcrumbs.Count; i++)
        {
            names[i] = i == 0 ? "Root" : breadcrumbs[i].Name;
        }
        return string.Join(" / ", names);
    }

    public static void GetInheritedFolderDefaults(
        string folderId,
        out bool freezeAfterTeleport,
        out bool restoreCameraRotation)
    {
        GetCheckpointDefaults(Library.FindFolder(folderId)?.ParentFolderId,
            out freezeAfterTeleport, out restoreCameraRotation);
    }

    public static void GetCheckpointDefaults(
        string parentFolderId,
        out bool freezeAfterTeleport,
        out bool restoreCameraRotation)
    {
        freezeAfterTeleport = ModConfig.FreezeAfterTeleport.Value;
        restoreCameraRotation = ModConfig.SnapCameraAfterTeleport.Value;
        foreach (var folder in Library.GetBreadcrumbs(parentFolderId))
        {
            freezeAfterTeleport = ResolveOverride(folder.FreezeAfterTeleport, freezeAfterTeleport);
            restoreCameraRotation = ResolveOverride(folder.SnapCamera, restoreCameraRotation);
        }
    }

    public static Vector3 ToUnity(CheckpointVector3 value) => new Vector3(value.X, value.Y, value.Z);

    public static Quaternion ToUnity(CheckpointQuaternion value) => new Quaternion(value.X, value.Y, value.Z, value.W);

    public static CheckpointVector3 FromUnity(Vector3 value) => new CheckpointVector3(value.x, value.y, value.z);

    public static CheckpointQuaternion FromUnity(Quaternion value) =>
        new CheckpointQuaternion(value.x, value.y, value.z, value.w);

    private static bool ResolveOverride(TeleportOptionOverride option, bool inherited)
    {
        return option == TeleportOptionOverride.UseGlobal ? inherited : option == TeleportOptionOverride.Always;
    }

    private static CheckpointVector3 ResolveVelocity(CheckpointVelocityMode mode,
        CheckpointVector3 captured, CheckpointVector3 current, CheckpointVector3 custom)
    {
        return mode switch
        {
            CheckpointVelocityMode.Zero => CheckpointVector3.Zero,
            CheckpointVelocityMode.PreserveCurrent => current,
            CheckpointVelocityMode.Custom => custom,
            _ => captured
        };
    }

    private static bool SaveEdit(out string error)
    {
        error = null;
        if (!IsMemoryOnly && !_repository.TrySave(Library, out error))
        {
            OpenLibrary(_repository.LastSave());
            return false;
        }
        EnsureSelection();
        return true;
    }

    private static void EnsureSelection()
    {
        if (FindCheckpoint(SelectedCheckpointId) != null) return;

        SelectedCheckpointId = Library.TempCheckpointId ?? (Library.Checkpoints.Count > 0 ? Library.Checkpoints[0].Id : null);
    }

    private static CheckpointLibrary CreateStarterLibrary()
    {
        CheckpointLibrary library = CheckpointLibrary.CreateEmpty();
        var presets = library.AddFolder(library.FindFolder(library.RootFolderId), "Main Areas");

        void Add(string name, Vector3 position, Quaternion? player = null, Quaternion? camera = null)
        {
            var state = new CheckpointState
            {
                Position = FromUnity(position),
                PlayerRotation = FromUnity(player ?? Quaternion.identity),
                CameraRotation = FromUnity(camera ?? Quaternion.identity)
            };
            library.AddCheckpoint(presets, name, state);
        }

        // To test these, move checkpoints-v2.json AND the .bak out of the way I would make this simpler but Im scared of breaking the checkpoint data format and I dont want to have to deal with that again
        Add("Applying For Jobs", new Vector3(-390.225f, 144.25f, 113.187f),
            Quaternion.Euler(0f, -0.000352f, 0f), Quaternion.Euler(0f, -0.000352f, 0f));
        Add("Your First Interview", new Vector3(-289.6071f, 195.25f, 82.85135f));
        Add("Warehouse Trainee", new Vector3(-228.4114f, 78.10172f, 147.1342f),
            Quaternion.Euler(-46.76984f, -98.62009f, 0f), Quaternion.Euler(-12.17999f, 179.14f, 0f));
        Add("Warehouse Worker", new Vector3(-208.1098f, 97.25f, 139.1872f),
            Quaternion.Euler(0.000316f, 90.28267f, 0f), Quaternion.Euler(-8.119995f, 90.66001f, 0f));
        Add("Unpaid Intern", new Vector3(-170.3318f, 234.25f, 122.8188f));
        Add("Junior Financial Analyst", new Vector3(-131.5249f, 304.6553f, 78.66881f));
        Add("Middle Manager Interview", new Vector3(-101.127f, 503.8748f, -15.96631f),
            Quaternion.Euler(2.693376f, -1.327057f, 0f), Quaternion.Euler(-10.70001f, -0.619934f, 0f));
        Add("Middle Management", new Vector3(-97.28113f, 437.7774f, 163.6396f),
            Quaternion.Euler(7.077695f, -56.65125f, 0f), Quaternion.Euler(-7.459991f, -23.96005f, 0f));
        Add("Department Head", new Vector3(-141.2988f, 539.2501f, 298.4738f),
            Quaternion.Euler(6.536453f, 87.95413f, 0f), Quaternion.Euler(-10.25998f, 90.03983f, 0f));
        Add("Vice President", new Vector3(-95.37256f, 624.7501f, 315.2366f));
        Add("CEO", new Vector3(-79.30243f, 791.2501f, 313.3521f));
        Add("Moon", new Vector3(39.55524f, 1155.197f, 219.6855f),
            Quaternion.Euler(-4.539825f, -53.87802f, 0f), Quaternion.Euler(-6.73999f, 93.08024f, 0f));

        return library;
    }

    private static void ShowError(string error)
    {
        if (string.IsNullOrEmpty(error)) return;

        PracticeModMain.Log?.LogWarning(error);
        NotificationController.Show(error);
    }
}

internal sealed class TeleportRequest
{
    public CheckpointVector3 Position { get; internal set; }
    public CheckpointQuaternion PlayerRotation { get; internal set; }
    public CheckpointQuaternion CameraRotation { get; internal set; }
    public CheckpointVector3 LinearVelocity { get; internal set; }
    public CheckpointVector3 AngularVelocity { get; internal set; }
    public bool FreezeAfterTeleport { get; internal set; }
    public bool RestoreCameraRotation { get; internal set; }
}
