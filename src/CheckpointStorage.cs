using System;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace PracticeMod.Checkpoints;

internal sealed class CheckpointRepository
{
    internal const long MaximumFileBytes = 16L * 1024L * 1024L;
    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
    {
        ContractResolver = new CamelCasePropertyNamesContractResolver(),
        Formatting = Formatting.Indented,
        ObjectCreationHandling = ObjectCreationHandling.Replace,
        CheckAdditionalContent = true,
        Converters = { new StringEnumConverter() }
    };

    public string FilePath { get; }
    public string TemporaryPath => FilePath + ".tmp";
    public string BackupPath => FilePath + ".bak";

    public CheckpointRepository(string filePath)
    {
        FilePath = Path.GetFullPath(filePath);
    }

    private string _lastSave;
    private (long, DateTime) _lastWrite;

    private (long, DateTime) FileStamp()
    {
        var file = new FileInfo(FilePath);
        return file.Exists ? (file.Length, file.LastWriteTimeUtc) : default;
    }

    private static CheckpointLibrary Parse(string json)
    {
        var library = JsonConvert.DeserializeObject<CheckpointLibrary>(json, JsonSettings);
        if (library == null) throw new InvalidDataException("Empty checkpoint file.");
        library.CheckOnLoad();
        return library;
    }

    public CheckpointLibrary Load(bool restoreBackup = false)
    {
        string path = restoreBackup ? BackupPath : FilePath;
        if (new FileInfo(path).Length > MaximumFileBytes)
            throw new InvalidDataException("The checkpoint file exceeds 16 MiB.");

        string json = File.ReadAllText(path, Utf8);
        var library = Parse(json);
        if (restoreBackup)
        {
            string damaged = FilePath + ".damaged-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            WriteFile(json, damaged);
        }
        _lastSave = json;
        _lastWrite = FileStamp();
        return library;
    }

    public CheckpointLibrary LastSave() => Parse(_lastSave);

    private void WriteFile(string json, string backup)
    {
        File.WriteAllText(TemporaryPath, json, Utf8);
        if (File.Exists(FilePath)) File.Replace(TemporaryPath, FilePath, backup);
        else File.Move(TemporaryPath, FilePath);
    }

    public bool TrySave(CheckpointLibrary library, out string error)
    {
        error = null;
        try
        {
            string json = JsonConvert.SerializeObject(library, JsonSettings);
            if (Utf8.GetByteCount(json) > MaximumFileBytes)
                throw new InvalidDataException("The checkpoint file exceeds 16 MiB.");

            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            // File.Replace will quite happily back up a trashed file over the good one.
            if (FileStamp() != _lastWrite)
                throw new IOException("Checkpoint file changed on disk. Reload it before saving.");

            WriteFile(json, BackupPath);
            _lastSave = json;
            _lastWrite = FileStamp();
            return true;
        }
        catch (Exception exception)
        {
            error = "Could not save checkpoints: " + exception.Message;
            return false;
        }
    }

    public static CheckpointLibrary ImportLegacy(string path)
    {
        var library = CheckpointLibrary.CreateEmpty();
        var folder = library.AddFolder(library.FindFolder(library.RootFolderId), "Imported Checkpoints");
        int lineNumber = 0;
        foreach (string line in File.ReadLines(path, Utf8))
        {
            lineNumber++;
            var parts = line.Split(',');
            string name = parts[0].Trim();
            if (name.Length == 0 || !TryReadState(parts, out var state))
            {
                PracticeModMain.Log?.LogWarning($"Skipped legacy checkpoint line {lineNumber}.");
                continue;
            }
            library.AddCheckpoint(folder, name, state);
        }
        return library;
    }

    private static bool TryReadState(string[] parts, out CheckpointState state)
    {
        state = null;
        if (parts.Length != 15 && parts.Length != 18) return false;

        var values = new float[parts.Length];
        for (int i = 1; i < parts.Length; i++)
        {
            if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]))
                return false;
        }

        CheckpointVector3 Vector(int i) => new CheckpointVector3(values[i], values[i + 1], values[i + 2]);
        CheckpointQuaternion Rotation(int i) =>
            new CheckpointQuaternion(values[i], values[i + 1], values[i + 2], values[i + 3]);

        // 18 fields means they stuck angular velocity in front of the rotations.
        bool hasAngularVelocity = parts.Length == 18;
        state = new CheckpointState
        {
            Position = Vector(1),
            LinearVelocity = Vector(4),
            AngularVelocity = hasAngularVelocity ? Vector(7) : CheckpointVector3.Zero,
            PlayerRotation = Rotation(hasAngularVelocity ? 10 : 7),
            CameraRotation = Rotation(hasAngularVelocity ? 14 : 11)
        };
        return state.NormalizeRotations();
    }
}
