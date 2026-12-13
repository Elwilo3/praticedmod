using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace PracticeMod.Checkpoints;

internal sealed class CheckpointLibrary
{
    public const int CurrentSchemaVersion = 2;
    public const string DefaultTempCheckpointId = "practice-mod-quick-checkpoint";

    [JsonProperty(Required = Required.Always)]
    public int SchemaVersion { get; set; }
    [JsonProperty(Required = Required.Always)]
    public string RootFolderId { get; set; }
    // Used to be called Quick Checkpoint. This name is in the save file.
    [JsonProperty("quickCheckpointId")]
    public string TempCheckpointId { get; set; }
    [JsonProperty(Required = Required.Always)]
    public List<FolderRecord> Folders { get; set; } = new List<FolderRecord>();
    [JsonProperty(Required = Required.Always)]
    public List<CheckpointRecord> Checkpoints { get; set; } = new List<CheckpointRecord>();

    public static CheckpointLibrary CreateEmpty()
    {
        var root = new FolderRecord { Id = Guid.NewGuid().ToString("N"), Name = "Root" };
        return new CheckpointLibrary
        {
            SchemaVersion = CurrentSchemaVersion,
            RootFolderId = root.Id,
            Folders = { root }
        };
    }

    public FolderRecord FindFolder(string id) => Folders.Find(f => f.Id == id);
    public CheckpointRecord FindCheckpoint(string id) => Checkpoints.Find(c => c.Id == id);
    public CheckpointRecord FindTempCheckpoint() => FindCheckpoint(TempCheckpointId);

    public IReadOnlyList<FolderRecord> GetBreadcrumbs(string folderId)
    {
        var path = new List<FolderRecord>();
        var folder = FindFolder(folderId);
        while (folder != null)
        {
            path.Add(folder);
            folder = FindFolder(folder.ParentFolderId);
        }
        path.Reverse();
        return path;
    }

    public bool IsDescendantOf(string folderId, string ancestorId)
    {
        var folder = FindFolder(folderId);
        while (folder?.ParentFolderId != null)
        {
            if (folder.ParentFolderId == ancestorId) return true;
            folder = FindFolder(folder.ParentFolderId);
        }
        return false;
    }

    public FolderRecord AddFolder(FolderRecord parent, string name)
    {
        var folder = new FolderRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            ParentFolderId = parent.Id,
            Name = name
        };
        Folders.Add(folder);
        parent.ChildOrder.Add(new EntryRef(CheckpointEntryKind.Folder, folder.Id));
        return folder;
    }

    public CheckpointRecord AddCheckpoint(FolderRecord parent, string name, CheckpointState state, string id = null)
    {
        var checkpoint = new CheckpointRecord
        {
            Id = id ?? Guid.NewGuid().ToString("N"),
            ParentFolderId = parent.Id,
            Name = name,
            State = state,
            Teleport = new TeleportOptions()
        };
        Checkpoints.Add(checkpoint);
        parent.ChildOrder.Add(new EntryRef(CheckpointEntryKind.Checkpoint, checkpoint.Id));
        return checkpoint;
    }

    public CheckpointRecord SetTempCheckpoint(CheckpointState state)
    {
        var temp = FindTempCheckpoint();
        if (temp == null)
        {
            string id = DefaultTempCheckpointId;
            if (FindCheckpoint(id) != null || FindFolder(id) != null) id = null;
            temp = AddCheckpoint(FindFolder(RootFolderId), "Temp Checkpoint", state, id);
            TempCheckpointId = temp.Id;
        }
        else
        {
            temp.State = state;
        }
        return temp;
    }

    public bool TryMove(EntryRef entry, string folderId, int index, out string error)
    {
        error = null;
        var target = FindFolder(folderId);
        var folder = entry.Kind == CheckpointEntryKind.Folder ? FindFolder(entry.Id) : null;
        var point = entry.Kind == CheckpointEntryKind.Checkpoint ? FindCheckpoint(entry.Id) : null;
        var parent = FindFolder(folder?.ParentFolderId ?? point?.ParentFolderId);
        if (target == null || parent == null)
        {
            error = "Can't move this entry.";
            return false;
        }
        if (folder != null && (folder == target || IsDescendantOf(target.Id, folder.Id)))
        {
            error = "A folder cannot be moved into itself or one of its children.";
            return false;
        }
        if (parent == target && index < 0) return true;

        parent.ChildOrder.RemoveAll(child => child.Id == entry.Id);
        // The drop slot already accounts for the missing row.
        if (index < 0 || index >= target.ChildOrder.Count) target.ChildOrder.Add(entry);
        else target.ChildOrder.Insert(index, entry);

        if (folder != null) folder.ParentFolderId = target.Id;
        else point.ParentFolderId = target.Id;
        return true;
    }

    public bool TryDelete(EntryRef entry, out string error)
    {
        error = null;
        if (entry.Kind == CheckpointEntryKind.Folder)
        {
            var folder = FindFolder(entry.Id);
            if (folder == null || entry.Id == RootFolderId)
            {
                error = "Can't delete this folder.";
                return false;
            }

            var ids = GetFolderTree(folder, Folders.ToDictionary(f => f.Id));
            FindFolder(folder.ParentFolderId).ChildOrder.RemoveAll(child => child.Id == entry.Id);
            Checkpoints.RemoveAll(cp => ids.Contains(cp.ParentFolderId));
            Folders.RemoveAll(f => ids.Contains(f.Id));
        }
        else
        {
            var checkpoint = FindCheckpoint(entry.Id);
            if (checkpoint == null)
            {
                error = "The checkpoint no longer exists.";
                return false;
            }
            FindFolder(checkpoint.ParentFolderId).ChildOrder.RemoveAll(child => child.Id == entry.Id);
            Checkpoints.Remove(checkpoint);
        }
        if (FindTempCheckpoint() == null) TempCheckpointId = null;
        return true;
    }

    public void CheckOnLoad()
    {
        if (SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException($"Unsupported checkpoint version {SchemaVersion}.");

        var folders = Folders.ToDictionary(f => f.Id);
        if (!folders.TryGetValue(RootFolderId, out var root) || root.ParentFolderId != null)
            throw new InvalidDataException("Missing or invalid root folder.");

        var missing = new Dictionary<string, (string parent, CheckpointEntryKind kind)>();
        foreach (var folder in Folders)
        {
            folder.ChildOrder ??= new List<EntryRef>();
            if (folder == root) continue;
            missing.Add(folder.Id, (folder.ParentFolderId, CheckpointEntryKind.Folder));
        }

        foreach (var cp in Checkpoints)
        {
            if (cp.Id == RootFolderId || !cp.State.NormalizeRotations() ||
                !cp.Teleport.CustomLinearVelocity.IsFinite() || !cp.Teleport.CustomAngularVelocity.IsFinite())
                throw new InvalidDataException($"Invalid checkpoint '{cp.Name}'.");
            missing.Add(cp.Id, (cp.ParentFolderId, CheckpointEntryKind.Checkpoint));
        }
        if (TempCheckpointId != null && FindTempCheckpoint() == null)
            throw new InvalidDataException("Missing temp checkpoint.");

        // Some older saves left entries out of childOrder.
        foreach (var folder in Folders)
        {
            foreach (var child in folder.ChildOrder)
            {
                if (!missing.TryGetValue(child.Id, out var expected) || expected != (folder.Id, child.Kind))
                    throw new InvalidDataException($"Invalid entry in '{folder.Name}'.");
                missing.Remove(child.Id);
            }
        }
        foreach (var item in missing)
            folders[item.Value.parent].ChildOrder.Add(new EntryRef(item.Value.kind, item.Key));

        if (GetFolderTree(root, folders).Count != Folders.Count)
            throw new InvalidDataException("Some folders aren't connected to the root.");
    }

    private static HashSet<string> GetFolderTree(FolderRecord start, Dictionary<string, FolderRecord> folders)
    {
        var ids = new HashSet<string>();
        var pending = new Stack<FolderRecord>();
        pending.Push(start);
        while (pending.Count > 0)
        {
            var folder = pending.Pop();
            if (!ids.Add(folder.Id)) continue;
            foreach (var child in folder.ChildOrder)
                if (child.Kind == CheckpointEntryKind.Folder) pending.Push(folders[child.Id]);
        }
        return ids;
    }
}

internal enum CheckpointEntryKind
{
    Folder,
    Checkpoint,
}

internal enum TeleportOptionOverride
{
    UseGlobal,
    Always,
    Never,
}

internal enum CheckpointVelocityMode
{
    Captured,
    Zero,
    PreserveCurrent,
    Custom,
}

internal struct CheckpointVector3
{
    [JsonProperty(Required = Required.Always)]
    public float X { get; set; }
    [JsonProperty(Required = Required.Always)]
    public float Y { get; set; }
    [JsonProperty(Required = Required.Always)]
    public float Z { get; set; }

    public static CheckpointVector3 Zero => new CheckpointVector3(0f, 0f, 0f);

    public CheckpointVector3(float x, float y, float z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    public bool IsFinite()
    {
        return NumberUtility.IsFinite(X)
            && NumberUtility.IsFinite(Y)
            && NumberUtility.IsFinite(Z);
    }
}

internal struct CheckpointQuaternion
{
    private const double MinimumLengthSquared = 1e-12;

    [JsonProperty(Required = Required.Always)]
    public float X { get; set; }
    [JsonProperty(Required = Required.Always)]
    public float Y { get; set; }
    [JsonProperty(Required = Required.Always)]
    public float Z { get; set; }
    [JsonProperty(Required = Required.Always)]
    public float W { get; set; }

    public static CheckpointQuaternion Identity => new CheckpointQuaternion(0f, 0f, 0f, 1f);

    public CheckpointQuaternion(float x, float y, float z, float w)
    {
        X = x;
        Y = y;
        Z = z;
        W = w;
    }

    public bool TryNormalize(out CheckpointQuaternion normalized)
    {
        normalized = Identity;
        double lengthSquared = (double)X * X
            + (double)Y * Y
            + (double)Z * Z
            + (double)W * W;
        if (lengthSquared <= MinimumLengthSquared || double.IsNaN(lengthSquared) || double.IsInfinity(lengthSquared)) return false;

        float inverseLength = (float)(1d / Math.Sqrt(lengthSquared));
        normalized = new CheckpointQuaternion(
            X * inverseLength,
            Y * inverseLength,
            Z * inverseLength,
            W * inverseLength);
        return true;
    }
}

internal sealed class EntryRef
{
    [JsonProperty(Required = Required.Always)]
    public CheckpointEntryKind Kind { get; set; }
    [JsonProperty(Required = Required.Always)]
    public string Id { get; set; }

    public EntryRef()
    {
    }

    public EntryRef(CheckpointEntryKind kind, string id)
    {
        Kind = kind;
        Id = id;
    }
}

internal sealed class FolderRecord
{
    [JsonProperty(Required = Required.Always)]
    public string Id { get; set; }
    [JsonProperty(Required = Required.AllowNull)]
    public string ParentFolderId { get; set; }
    [JsonProperty(Required = Required.Always)]
    public string Name { get; set; }
    public List<EntryRef> ChildOrder { get; set; } = new List<EntryRef>();
    public TeleportOptionOverride FreezeAfterTeleport { get; set; } = TeleportOptionOverride.UseGlobal;
    public TeleportOptionOverride SnapCamera { get; set; } = TeleportOptionOverride.UseGlobal;

    public FolderRecord Clone()
    {
        return (FolderRecord)MemberwiseClone();
    }
}

internal sealed class CheckpointRecord
{
    [JsonProperty(Required = Required.Always)]
    public string Id { get; set; }
    [JsonProperty(Required = Required.Always)]
    public string ParentFolderId { get; set; }
    [JsonProperty(Required = Required.Always)]
    public string Name { get; set; }
    [JsonProperty(Required = Required.Always)]
    public CheckpointState State { get; set; }
    [JsonProperty(Required = Required.Always)]
    public TeleportOptions Teleport { get; set; }

    public CheckpointRecord Clone()
    {
        return new CheckpointRecord
        {
            Id = Id,
            ParentFolderId = ParentFolderId,
            Name = Name,
            State = State.Clone(),
            Teleport = Teleport.Clone(),
        };
    }
}

internal sealed class CheckpointState
{
    [JsonProperty(Required = Required.Always)]
    public CheckpointVector3 Position { get; set; }
    [JsonProperty(Required = Required.Always)]
    public CheckpointQuaternion PlayerRotation { get; set; } = CheckpointQuaternion.Identity;
    [JsonProperty(Required = Required.Always)]
    public CheckpointQuaternion CameraRotation { get; set; } = CheckpointQuaternion.Identity;
    [JsonProperty(Required = Required.Always)]
    public CheckpointVector3 LinearVelocity { get; set; }
    [JsonProperty(Required = Required.Always)]
    public CheckpointVector3 AngularVelocity { get; set; }

    public bool NormalizeRotations()
    {
        if (!Position.IsFinite() || !LinearVelocity.IsFinite() || !AngularVelocity.IsFinite() ||
            !PlayerRotation.TryNormalize(out var player) || !CameraRotation.TryNormalize(out var camera))
            return false;

        PlayerRotation = player;
        CameraRotation = camera;
        return true;
    }

    public CheckpointState Clone() => (CheckpointState)MemberwiseClone();
}

internal sealed class TeleportOptions
{
    [JsonProperty(Required = Required.Always)]
    public TeleportOptionOverride FreezeAfterTeleport { get; set; } = TeleportOptionOverride.UseGlobal;
    [JsonProperty(Required = Required.Always)]
    public TeleportOptionOverride SnapCamera { get; set; } = TeleportOptionOverride.UseGlobal;
    [JsonProperty(Required = Required.Always)]
    public CheckpointVelocityMode LinearVelocityMode { get; set; } = CheckpointVelocityMode.Captured;
    [JsonProperty(Required = Required.Always)]
    public CheckpointVector3 CustomLinearVelocity { get; set; }
    [JsonProperty(Required = Required.Always)]
    public CheckpointVelocityMode AngularVelocityMode { get; set; } = CheckpointVelocityMode.Captured;
    [JsonProperty(Required = Required.Always)]
    public CheckpointVector3 CustomAngularVelocity { get; set; }

    public TeleportOptions Clone() => (TeleportOptions)MemberwiseClone();
}

internal static class NumberUtility
{
    public static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
