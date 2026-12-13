using System;
using System.Collections.Generic;
using System.Globalization;
using Isto.Core.Inputs;
using PracticeMod.Checkpoints;
using UnityEngine;
using CP = PracticeMod.CheckpointController;

namespace PracticeMod.UI;

internal static partial class ModMenu
{
    private enum CheckpointPopup
    {
        None,
        CreateCheckpoint,
        CreateFolder,
        Move,
        Delete,
    }

    private sealed class EditFields
    {
        public string PositionX;
        public string PositionY;
        public string PositionZ;
        public string PlayerPitch;
        public string PlayerYaw;
        public string CameraPitch;
        public string CameraYaw;
        public string CustomLinearX;
        public string CustomLinearY;
        public string CustomLinearZ;
        public string CustomAngularX;
        public string CustomAngularY;
        public string CustomAngularZ;
        public bool PlayerRotationEdited;
        public bool CameraRotationEdited;
    }

    private struct NavInput
    {
        public int Vertical;
        public bool Submit;
        public bool Cancel;
    }

    private const float RowHeight = ModMenuWidgets.ButtonHeight;
    private const float RowStep = RowHeight + 5f;
    private const float DeleteWidth = RowHeight;
    private const float DeleteGap = 3.2f;
    private const float HandleWidth = 30f;
    private const int ListScrollId = 0x504D434C;
    private const int DragId = 0x504D4344;
    private const int EditorScrollId = 0x504D4345;
    private const int MoveScrollId = 0x504D434D;

    private static string _currentFolderId;
    private static Vector2 _listScroll;
    private static Vector2 _editorScroll;
    private static Vector2 _popupScroll;
    private static float _editorHeight = 760f;
    private static bool _moveMode;
    private static EntryRef _selectedEntry;
    private static EntryRef _dragEntry;
    private static Vector2 _dragStart;
    private static bool _dragging;
    private static int _dragControl;
    private static int _dropSlot = -1;
    private static CheckpointPopup _checkpointPopup;
    private static EntryRef _popupEntry;
    private static string _popupText = "";
    private static string _destinationId;
    private static int _popupRow;
    private static bool _focusText;
    private static CheckpointRecord _draft;
    private static EditFields _fields;
    private static FolderRecord _folderDraft;
    private static int _focusRow;
    private static int _lastNavFrame = -1;
    private static float _lastVertical;

    internal static bool CanUseTeleportKeybind =>
        IsOpen
        && _currentCategory == MenuCategory.Checkpoints
        && !_moveMode
        && _checkpointPopup == CheckpointPopup.None
        && _draft == null
        && _folderDraft == null;

    // I just wanted to put checkpoints in folders and somehow I ended up writing a fucking file explorer Im so dogshit at programming I cant believe this
    // Next time I have to write UI code Ill kill myself.
    private static void DrawCheckpointsTab(MenuLayout layout)
    {
        CheckFolder();
        if (CP.RecoveryRequired)
        {
            DrawRecovery(layout);
            return;
        }

        if (_draft != null)
        {
            DrawCheckpointEditor(layout);
            return;
        }
        if (_folderDraft != null)
        {
            DrawFolderEditor(layout);
            return;
        }

        DrawHeader(layout);
        DrawBrowser(layout);
    }

    private static void CheckFolder()
    {
        if (!CP.FolderExists(_currentFolderId))
        {
            _currentFolderId = CP.Library.RootFolderId;
            _selectedEntry = null;
            _listScroll = Vector2.zero;
        }
    }

    private static void DrawRecovery(MenuLayout layout)
    {
        ModMenuWidgets.SectionHeader(layout, "Checkpoint Recovery");
        DrawWrappedLabel(
            layout.GetRect(64f),
            CP.RecoveryError);

        if (CP.BackupAvailable
            && ModMenuWidgets.ActionButton(layout, "Open Backup"))
        {
            if (!CP.TryUseBackup(out string error))
            {
                ShowError(error);
            }
            else
            {
                _currentFolderId = CP.Library.RootFolderId;
            }
        }
        if (ModMenuWidgets.ActionButton(layout, "Retry"))
        {
            CP.Load();
            CheckFolder();
        }
        if (ModMenuWidgets.ActionButton(layout, "Copy Recovery File Location"))
        {
            CP.CopyDamagedFileLocation();
            NotificationController.Show("Checkpoint recovery file path copied");
        }
        if (ModMenuWidgets.ActionButton(layout, "Use Empty Session"))
        {
            CP.StartEmptyRecoverySession();
            _currentFolderId = CP.Library.RootFolderId;
        }
    }

    private static void DrawHeader(MenuLayout layout)
    {
        ModMenuWidgets.SectionHeader(layout, "Checkpoints");
        if (CP.IsMemoryOnly)
        {
            DrawWrappedLabel(
                layout.GetRect(38f),
                "Session only: checkpoint changes will not be saved to disk.");
        }
        DrawButtonRow(
            layout.GetRect(ModMenuWidgets.ButtonHeight),
            new[] { "New Checkpoint", "New Folder" },
            true,
            index =>
            {
                if (index == 0)
                {
                    OpenTextPopup(CheckpointPopup.CreateCheckpoint, "Checkpoint");
                }
                else if (index == 1)
                {
                    OpenTextPopup(CheckpointPopup.CreateFolder, "Folder");
                }
            });

        DrawFolderPath(layout.GetRect(ModMenuWidgets.RowHeight));
    }

    private static void DrawFolderPath(Rect row)
    {
        IReadOnlyList<FolderRecord> breadcrumbs = CP.Library.GetBreadcrumbs(_currentFolderId);
        if (breadcrumbs.Count == 0)
        {
            GUI.Label(row, "Root /", GuiResources.ListRowStyle);
            return;
        }

        const float separatorWidth = 14f;
        const float ellipsisWidth = 34f;
        float[] widths = new float[breadcrumbs.Count];
        for (int index = 0; index < breadcrumbs.Count; index++)
        {
            string label = index == 0 ? "Root" : breadcrumbs[index].Name;
            widths[index] = Mathf.Max(
                28f,
                Mathf.Ceil(GuiResources.ButtonStyle.CalcSize(new GUIContent(label)).x + 4f));
        }

        int firstVisible = breadcrumbs.Count - 1;
        while (firstVisible > 0)
        {
            int candidate = firstVisible - 1;
            if (PathWidth(widths, candidate, separatorWidth, ellipsisWidth) > row.width) break;
            firstVisible = candidate;
        }

        float requiredWidth = PathWidth(
            widths,
            firstVisible,
            separatorWidth,
            ellipsisWidth);
        if (requiredWidth > row.width)
        {
            float fixedWidth = separatorWidth;
            if (firstVisible > 0)
            {
                fixedWidth += ellipsisWidth + separatorWidth;
            }
            widths[firstVisible] = Mathf.Max(1f, row.width - fixedWidth);
        }

        float x = row.x;
        if (firstVisible > 0)
        {
            Rect ellipsis = new Rect(x, row.y, ellipsisWidth, row.height);
            if (ModMenuWidgets.DrawButton(
                ellipsis,
                "...",
                GuiResources.ButtonTexture,
                GuiResources.ButtonStyle))
            {
                OpenFolder(breadcrumbs[firstVisible - 1].Id);
            }
            x = ellipsis.xMax;
            DrawSeparator(new Rect(x, row.y, separatorWidth, row.height));
            x += separatorWidth;
        }

        for (int index = firstVisible; index < breadcrumbs.Count; index++)
        {
            FolderRecord folder = breadcrumbs[index];
            Rect segment = new Rect(x, row.y, widths[index], row.height);
            string label = index == 0 ? "Root" : folder.Name;
            if (ModMenuWidgets.DrawButton(
                segment,
                label,
                GuiResources.ButtonTexture,
                GuiResources.ButtonStyle)
                && folder.Id != _currentFolderId)
            {
                OpenFolder(folder.Id);
            }
            x = segment.xMax;
            if (index < breadcrumbs.Count - 1)
            {
                DrawSeparator(new Rect(x, row.y, separatorWidth, row.height));
                x += separatorWidth;
            }
        }

        DrawSeparator(new Rect(x, row.y, separatorWidth, row.height));
    }

    private static float PathWidth(
        float[] widths,
        int firstVisible,
        float separatorWidth,
        float ellipsisWidth)
    {
        float width = separatorWidth;
        if (firstVisible > 0)
        {
            width += ellipsisWidth + separatorWidth;
        }
        for (int index = firstVisible; index < widths.Length; index++)
        {
            width += widths[index];
            if (index < widths.Length - 1)
            {
                width += separatorWidth;
            }
        }
        return width;
    }

    private static void DrawSeparator(Rect rect)
    {
        GUI.Label(rect, "/", GuiResources.BreadcrumbSeparatorStyle);
    }

    private static void DrawBrowser(MenuLayout layout)
    {
        EntryRef selected = SelectedEntry();
        float panelHeight = selected == null ? 135f : 205f;
        if (selected?.Kind == CheckpointEntryKind.Folder) panelHeight -= ModMenuWidgets.ButtonHeight;
        float listHeight = Mathf.Max(80f, layout.RemainingHeight - panelHeight);
        Rect listArea = layout.GetRect(listHeight);
        DrawList(listArea);

        string selectedName = selected == null ? null : CP.GetEntryName(selected);
        ModMenuWidgets.SectionHeader(
            layout,
            "Selected" + (selectedName == null ? "" : ": " + selectedName));
        if (selected == null)
        {
            GUI.Label(layout.GetElementRect(28f), "No item selected", GuiResources.LabelStyle);
            if (ModMenuWidgets.ActionButton(layout, _moveMode ? "Done" : "Move"))
            {
                SetMoveMode(!_moveMode);
            }
            return;
        }

        if (selected.Kind == CheckpointEntryKind.Checkpoint)
        {
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !_moveMode;
            if (ModMenuWidgets.DrawButton(
                layout.GetRect(ModMenuWidgets.ButtonHeight),
                "Teleport",
                _moveMode ? GuiResources.ToggleOffTexture : GuiResources.ButtonTexture,
                GuiResources.ButtonStyle) && CP.TeleportSelected())
            {
                AfterCheckpointTeleport();
            }
            GUI.enabled = enabled;
        }

        DrawButtonRow(
            layout.GetRect(ModMenuWidgets.ButtonHeight),
            new[] { "Move to Folder", _moveMode ? "Done" : "Move" },
            !_moveMode,
            index =>
            {
                if (index == 0) OpenMovePopup(selected);
                else SetMoveMode(!_moveMode);
            });
        DrawEditAndDeleteRow(layout, selected);
    }

    private static void DrawList(Rect area)
    {
        IReadOnlyList<EntryRef> entries = CP.GetEntries(_currentFolderId);
        float contentHeight = Mathf.Max(area.height, entries.Count * RowStep);
        float contentWidth = ModMenuWidgets.StyledScrollContentWidth(area, contentHeight);
        Rect content = new Rect(0f, 0f, contentWidth, contentHeight);
        _listScroll = ModMenuWidgets.BeginStyledScrollView(area, _listScroll, content);
        int dragControlId = GUIUtility.GetControlID(DragId, FocusType.Passive);

        _focusRow = entries.Count == 0
            ? 0
            : Mathf.Clamp(_focusRow, 0, entries.Count - 1);
        int draggedIndex = _moveMode && _dragging
            ? FindRow(entries, _dragEntry)
            : -1;
        int targetIndex = draggedIndex < 0
            ? -1
            : Mathf.Clamp(_dropSlot, 0, entries.Count - 1);
        for (int index = 0; index < entries.Count; index++)
        {
            if (index == draggedIndex) continue;

            EntryRef entry = entries[index];
            // Just move the rows on screen. Do the actual move on mouse up aga :)
            int previewIndex = index;
            if (draggedIndex >= 0 && targetIndex > draggedIndex && index > draggedIndex && index <= targetIndex)
            {
                previewIndex--;
            }
            else if (draggedIndex >= 0 && targetIndex < draggedIndex && index >= targetIndex && index < draggedIndex)
            {
                previewIndex++;
            }
            Rect row = new Rect(0f, previewIndex * RowStep, contentWidth, RowHeight);
            bool selected = EntriesMatch(_selectedEntry, entry)
                || (_selectedEntry == null
                    && entry.Kind == CheckpointEntryKind.Checkpoint
                    && entry.Id == CP.SelectedCheckpointId);
            string name = CP.GetEntryName(entry) ?? "Missing entry";
            DrawRow(row, index, entry, name, selected, dragControlId);
        }

        if (draggedIndex >= 0)
        {
            Rect dropSlot = new Rect(
                0f,
                targetIndex * RowStep,
                contentWidth,
                RowHeight);
            ModMenuWidgets.DrawBox(dropSlot, GuiResources.HeaderTexture);
            GUI.Label(dropSlot, "Drop here", GuiResources.BreadcrumbSeparatorStyle);

            float pointerOffset = Mathf.Clamp(
                _dragStart.y - draggedIndex * RowStep,
                0f,
                RowHeight);
            float floatingY = Mathf.Clamp(
                Event.current.mousePosition.y - pointerOffset,
                0f,
                Mathf.Max(0f, (entries.Count - 1) * RowStep));
            EntryRef draggedEntry = entries[draggedIndex];
            DrawRow(
                new Rect(0f, floatingY, contentWidth, RowHeight),
                draggedIndex,
                draggedEntry,
                CP.GetEntryName(draggedEntry) ?? "Missing entry",
                highlighted: true,
                dragControlId);
        }

        UpdateDrag(entries, dragControlId);

        _listScroll = ModMenuWidgets.EndStyledScrollView(
            area,
            contentHeight,
            _listScroll,
            ListScrollId);
        Navigate(entries, area.height);
    }

    private static void DrawRow(
        Rect row,
        int index,
        EntryRef entry,
        string name,
        bool highlighted,
        int dragControlId)
    {
        bool folder = entry.Kind == CheckpointEntryKind.Folder;
        bool showDelete = !folder;
        Texture2D texture = highlighted ? GuiResources.SelectedTexture : GuiResources.ButtonTexture;
        float deleteWidth = showDelete ? DeleteWidth : 0f;
        Rect delete = showDelete
            ? new Rect(
                row.xMax - deleteWidth,
                row.y,
                deleteWidth,
                row.height)
            : new Rect(row.xMax, row.y, 0f, 0f);
        Rect blueRow = showDelete
            ? new Rect(
                row.x,
                row.y,
                Mathf.Max(1f, row.width - deleteWidth - DeleteGap),
                row.height)
            : row;
        ModMenuWidgets.DrawBox(blueRow, texture);

        float left = blueRow.x + 10f;
        if (_moveMode)
        {
            Rect handle = new Rect(blueRow.x, blueRow.y, HandleWidth, blueRow.height);
            GUI.Label(handle, "â‰¡", GuiResources.ButtonStyle);
            StartDrag(handle, index, entry, dragControlId);
            left = handle.xMax;
        }

        Rect body = new Rect(left, blueRow.y, Mathf.Max(1f, blueRow.xMax - left), blueRow.height);
        if (GUI.Button(body, "", GuiResources.ButtonStyle))
        {
            _focusRow = index;
            SelectEntry(entry);
        }
        if (showDelete)
        {
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && !_moveMode;
            Texture2D deleteTexture = _moveMode
                ? GuiResources.ToggleOffTexture
                : GuiResources.DeleteTexture;
            if (ModMenuWidgets.DrawButton(
                delete,
                "X",
                deleteTexture,
                GuiResources.DeleteButtonStyle))
            {
                _focusRow = index;
                RequestDelete(entry);
            }
            GUI.enabled = previousEnabled;
        }

        string suffix = folder
            ? " (" + CP.GetEntries(entry.Id).Count + ")"
            : entry.Id == CP.Library.TempCheckpointId ? " (Temp)" : "";
        GUI.Label(
            new Rect(body.x + 6f, body.y, Mathf.Max(1f, body.xMax - body.x - 10f), body.height),
            name + suffix,
            GuiResources.ListRowStyle);
    }

    private static void SelectEntry(EntryRef entry)
    {
        if (entry.Kind == CheckpointEntryKind.Folder)
        {
            if (EntriesMatch(_selectedEntry, entry))
            {
                OpenFolder(entry.Id);
            }
            else
            {
                _selectedEntry = entry;
            }
            return;
        }

        _selectedEntry = entry;
        if (!CP.SelectCheckpoint(entry.Id))
        {
            ShowError("That checkpoint no longer exists.");
        }
    }

    private static void DrawEditAndDeleteRow(MenuLayout layout, EntryRef entry)
    {
        Rect row = layout.GetRect(ModMenuWidgets.ButtonHeight);
        float gap = 5f;
        float width = Mathf.Max(1f, (row.width - gap) * 0.5f);
        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && !_moveMode;
        Texture2D actionTexture = _moveMode
            ? GuiResources.ToggleOffTexture
            : GuiResources.ButtonTexture;
        Texture2D deleteTexture = _moveMode
            ? GuiResources.ToggleOffTexture
            : GuiResources.DeleteTexture;
        if (ModMenuWidgets.DrawButton(
            new Rect(row.x, row.y, width, row.height),
            "Edit",
            actionTexture,
            GuiResources.ButtonStyle))
        {
            if (entry.Kind == CheckpointEntryKind.Folder)
                OpenFolderEditor(CP.Library.FindFolder(entry.Id));
            else
                OpenCheckpointEditor(CP.FindCheckpoint(entry.Id));
        }
        if (ModMenuWidgets.DrawButton(
            new Rect(row.x + width + gap, row.y, width, row.height),
            "Delete",
            deleteTexture,
            GuiResources.ButtonStyle))
        {
            RequestDelete(entry);
        }
        GUI.enabled = previousEnabled;
    }

    private static void SetMoveMode(bool enabled)
    {
        _moveMode = enabled;
        CancelDrag();
    }

    private static void StartDrag(
        Rect handle,
        int index,
        EntryRef entry,
        int controlId)
    {
        Event current = Event.current;
        if (current.rawType == EventType.MouseDown
            && current.button == 0
            && handle.Contains(current.mousePosition))
        {
            GUIUtility.hotControl = controlId;
            _dragControl = controlId;
            _dragEntry = entry;
            _dragStart = current.mousePosition;
            _dragging = false;
            _dropSlot = index;
            _focusRow = index;
            current.Use();
        }
    }

    private static void UpdateDrag(
        IReadOnlyList<EntryRef> entries,
        int controlId)
    {
        if (_dragEntry == null
            || _dragControl != controlId
            || GUIUtility.hotControl != controlId)
        {
            return;
        }

        Event current = Event.current;
        int sourceIndex = FindRow(entries, _dragEntry);
        if (sourceIndex < 0)
        {
            CancelDrag();
            return;
        }

        if (current.rawType == EventType.MouseDrag)
        {
            _dragging |= Vector2.Distance(_dragStart, current.mousePosition) >= 4f;
            if (_dragging)
            {
                UpdateDropSlot(sourceIndex, entries.Count, current.mousePosition.y);
            }
            current.Use();
            return;
        }

        if (current.rawType != EventType.MouseUp) return;

        if (_dragging)
        {
            UpdateDropSlot(sourceIndex, entries.Count, current.mousePosition.y);
            int target = _dropSlot;
            if (target != sourceIndex)
            {
                if (CP.TryMove(_dragEntry, _currentFolderId, target, out string error))
                    _focusRow = target;
                else
                    ShowError(error);
            }
        }
        CancelDrag();
        current.Use();
    }

    private static void CancelDrag()
    {
        if (_dragControl != 0 && GUIUtility.hotControl == _dragControl)
        {
            GUIUtility.hotControl = 0;
        }
        _dragEntry = null;
        _dragging = false;
        _dragControl = 0;
        _dropSlot = -1;
    }

    private static void UpdateDropSlot(int sourceIndex, int entryCount, float pointerY)
    {
        float pointerOffset = _dragStart.y - sourceIndex * RowStep;
        float floatingTop = pointerY - pointerOffset;
        _dropSlot = Mathf.Clamp(
            Mathf.RoundToInt(floatingTop / RowStep),
            0,
            Mathf.Max(0, entryCount - 1));
    }

    private static int FindRow(IReadOnlyList<EntryRef> entries, EntryRef target)
    {
        if (target == null) return -1;
        for (int index = 0; index < entries.Count; index++)
        {
            if (EntriesMatch(entries[index], target)) return index;
        }
        return -1;
    }

    private static bool EntriesMatch(EntryRef left, EntryRef right)
    {
        return left != null && right != null && left.Kind == right.Kind && left.Id == right.Id;
    }

    private static void OpenFolder(string folderId)
    {
        string root = CP.Library.RootFolderId;
        _currentFolderId = CP.FolderExists(folderId) ? folderId : root;
        _selectedEntry = _currentFolderId == root ? null : new EntryRef(CheckpointEntryKind.Folder, _currentFolderId);
        _listScroll = Vector2.zero;
        _focusRow = 0;
        CancelDrag();
    }

    private static EntryRef SelectedEntry()
    {
        if (CP.GetEntryName(_selectedEntry) != null) return _selectedEntry;
        var selected = CP.SelectedCheckpoint;
        return selected == null ? null : new EntryRef(CheckpointEntryKind.Checkpoint, selected.Id);
    }

    private static string ShortPath(
        string folderId,
        string leaf,
        float width,
        string separator)
    {
        IReadOnlyList<FolderRecord> breadcrumbs = CP.Library.GetBreadcrumbs(folderId);
        if (breadcrumbs.Count == 0) return leaf;

        for (int startIndex = 0; startIndex < breadcrumbs.Count; startIndex++)
        {
            string candidate = BuildPath(breadcrumbs, startIndex, leaf, separator);
            if (GuiResources.LabelStyle.CalcSize(new GUIContent(candidate)).x <= width) return candidate;
        }

        return leaf;
    }

    private static string BuildPath(
        IReadOnlyList<FolderRecord> breadcrumbs,
        int startIndex,
        string leaf,
        string separator)
    {
        List<string> parts = new List<string>();
        if (startIndex > 0)
        {
            parts.Add("...");
        }
        for (int index = startIndex; index < breadcrumbs.Count; index++)
        {
            parts.Add(index == 0 ? "Root" : breadcrumbs[index].Name);
        }
        parts.Add(leaf);
        return string.Join(separator, parts);
    }

    private static void OpenTextPopup(CheckpointPopup popup, string text)
    {
        _checkpointPopup = popup;
        _popupEntry = null;
        _popupText = text ?? "";
        _focusText = true;
        GUIUtility.keyboardControl = 0;
    }

    private static void OpenMovePopup(EntryRef entry)
    {
        _checkpointPopup = CheckpointPopup.Move;
        _popupEntry = entry;
        _destinationId = CP.GetParentFolderId(entry)
            ?? CP.Library.RootFolderId;
        List<FolderRecord> folders = SortedEditableFolders();
        _popupRow = Mathf.Max(
            0,
            folders.FindIndex(folder => folder.Id == _destinationId));
        _popupScroll = Vector2.zero;
    }

    private static void RequestDelete(EntryRef entry)
    {
        if (entry == null || _moveMode) return;
        if ((Event.current != null && Event.current.control)
            || Input.GetKey(KeyCode.LeftControl)
            || Input.GetKey(KeyCode.RightControl))
        {
            DeleteEntry(entry);
            return;
        }
        OpenDeletePopup(entry);
    }

    private static void OpenDeletePopup(EntryRef entry)
    {
        _checkpointPopup = CheckpointPopup.Delete;
        _popupEntry = entry;
    }

    private static void DrawCheckpointPopupOverlay()
    {
        float width = Mathf.Clamp(Screen.width * 0.34f, 300f, 560f);
        bool creating = _checkpointPopup == CheckpointPopup.CreateCheckpoint
            || _checkpointPopup == CheckpointPopup.CreateFolder;
        float height = _checkpointPopup == CheckpointPopup.Move ? 460f : creating ? 180f : 190f;
        Rect popup = new Rect(
            (Screen.width - width) * 0.5f,
            (Screen.height - height) * 0.5f,
            width,
            height);
        ModMenuWidgets.DrawBox(popup, GuiResources.WindowTexture);

        Event current = Event.current;
        if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape)
        {
            CancelPopup();
            current.Use();
            return;
        }
        if (current.type == EventType.KeyDown
            && (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter))
        {
            AcceptPopup();
            current.Use();
            return;
        }

        if (_checkpointPopup == CheckpointPopup.Move)
        {
            DrawMovePopup(popup);
        }
        else if (_checkpointPopup == CheckpointPopup.Delete)
        {
            DrawDeletePopup(popup);
        }
        else
        {
            DrawTextPopup(popup);
        }
    }

    private static void AcceptPopup()
    {
        switch (_checkpointPopup)
        {
            case CheckpointPopup.CreateCheckpoint:
            case CheckpointPopup.CreateFolder:
                ConfirmTextPopup();
                break;
            case CheckpointPopup.Move:
                ConfirmMovePopup();
                break;
            case CheckpointPopup.Delete:
                if (DeleteEntry(_popupEntry))
                {
                    CancelPopup();
                }
                break;
        }
    }

    private static void DrawTextPopup(Rect popup)
    {
        Event current = Event.current;
        bool checkpoint = _checkpointPopup == CheckpointPopup.CreateCheckpoint;
        string title = checkpoint ? "Create Checkpoint" : "Create Folder";
        GUI.Label(new Rect(popup.x + 12f, popup.y + 12f, popup.width - 24f, 30f), title, GuiResources.HeaderStyle);

        Rect pathRow = new Rect(popup.x + 16f, popup.y + 58f, popup.width - 32f, 32f);
        const float gap = 4f;
        float suffixWidth = checkpoint ? 0f : 12f;
        float trailingGap = suffixWidth > 0f ? gap : 0f;
        float minimumNameWidth = Mathf.Min(160f, pathRow.width * 0.5f);
        float maximumPathWidth = Mathf.Max(
            40f,
            pathRow.width - minimumNameWidth - suffixWidth - gap - trailingGap);
        string path = ShortPath(_currentFolderId, "", maximumPathWidth, " / ");
        if (string.IsNullOrEmpty(path))
        {
            path = "... / ";
        }
        float pathWidth = Mathf.Clamp(
            GuiResources.LabelStyle.CalcSize(new GUIContent(path)).x,
            40f,
            maximumPathWidth);
        Rect pathRect = new Rect(pathRow.x, pathRow.y, pathWidth, pathRow.height);
        Rect field = new Rect(
            pathRect.xMax + gap,
            pathRow.y,
            pathRow.width - pathWidth - gap - suffixWidth - trailingGap,
            pathRow.height);
        Rect suffixRect = new Rect(field.xMax + trailingGap, pathRow.y, suffixWidth, pathRow.height);
        GUI.Label(pathRect, path, GuiResources.LabelStyle);
        GUI.SetNextControlName("CheckpointPopupText");
        _popupText = ModMenuWidgets.DrawTextField(
            field,
            _popupText,
            GuiResources.TextFieldTexture,
            GuiResources.TextFieldStyle);
        if (!checkpoint)
        {
            GUI.Label(suffixRect, "/", GuiResources.LabelStyle);
        }
        if (_focusText)
        {
            GUI.FocusControl("CheckpointPopupText");
            // FocusControl can take a repaint. Check who actually got the keyboard.
            if (current.type == EventType.Repaint
                && GUI.GetNameOfFocusedControl() == "CheckpointPopupText")
            {
                TextEditor editor = (TextEditor)GUIUtility.GetStateObject(
                    typeof(TextEditor),
                    GUIUtility.keyboardControl);
                editor.SelectAll();
                _focusText = false;
            }
        }

        DrawPopupButtons(popup, new[] { "Confirm", "Cancel" }, index =>
        {
            if (index == 0)
            {
                ConfirmTextPopup();
            }
            else
            {
                CancelPopup();
            }
        });
    }

    private static void ConfirmTextPopup()
    {
        string error;
        if (_checkpointPopup == CheckpointPopup.CreateCheckpoint)
        {
            if (!CP.TryCreateCheckpointFromCurrent(_currentFolderId, _popupText, out var cp, out error))
            {
                ShowError(error);
                return;
            }
            CP.SelectCheckpoint(cp.Id);
            _selectedEntry = new EntryRef(CheckpointEntryKind.Checkpoint, cp.Id);
        }
        else if (_checkpointPopup == CheckpointPopup.CreateFolder)
        {
            if (!CP.TryCreateFolder(_currentFolderId, _popupText, out var folder, out error))
            {
                ShowError(error);
                return;
            }
            _selectedEntry = new EntryRef(CheckpointEntryKind.Folder, folder.Id);
        }
        CancelPopup();
    }

    private static void DrawMovePopup(Rect popup)
    {
        GUI.Label(
            new Rect(popup.x + 12f, popup.y + 10f, popup.width - 24f, 30f),
            "Move to Folder",
            GuiResources.HeaderStyle);
        List<FolderRecord> folders = SortedEditableFolders();
        Rect view = new Rect(popup.x + 14f, popup.y + 48f, popup.width - 28f, popup.height - 112f);
        float contentHeight = Mathf.Max(view.height, folders.Count * RowStep);
        float contentWidth = ModMenuWidgets.StyledScrollContentWidth(view, contentHeight);
        _popupScroll = ModMenuWidgets.BeginStyledScrollView(
            view,
            _popupScroll,
            new Rect(0f, 0f, contentWidth, contentHeight));
        for (int index = 0; index < folders.Count; index++)
        {
            FolderRecord folder = folders[index];
            Rect row = new Rect(0f, index * RowStep, contentWidth, RowHeight);
            Texture2D texture = folder.Id == _destinationId
                ? GuiResources.SelectedTexture
                : GuiResources.ButtonTexture;
            if (ModMenuWidgets.DrawButton(
                row,
                CP.GetFolderPath(folder.Id),
                texture,
                GuiResources.ButtonStyle))
            {
                _destinationId = folder.Id;
                _popupRow = index;
            }
        }
        _popupScroll = ModMenuWidgets.EndStyledScrollView(
            view,
            contentHeight,
            _popupScroll,
            MoveScrollId);

        if (folders.Count > 0)
        {
            _popupRow = Mathf.Clamp(_popupRow, 0, folders.Count - 1);
            NavInput navigation = ReadNavigation();
            if (navigation.Cancel)
            {
                CancelPopup();
                return;
            }
            if (navigation.Vertical != 0)
            {
                _popupRow = Mathf.Clamp(
                    _popupRow + navigation.Vertical,
                    0,
                    folders.Count - 1);
                _destinationId = folders[_popupRow].Id;
                ScrollToRow(ref _popupScroll, _popupRow, view.height);
            }
            if (navigation.Submit && CanConfirmMove())
            {
                ConfirmMovePopup();
                return;
            }
        }

        DrawPopupButtons(popup, new[] { "Move Here", "Cancel" }, index =>
        {
            if (index == 0) ConfirmMovePopup();
            else CancelPopup();
        }, CanConfirmMove());
    }

    private static bool CanConfirmMove()
    {
        return _popupEntry != null &&
            CP.GetParentFolderId(_popupEntry) != _destinationId;
    }

    private static void ConfirmMovePopup()
    {
        if (!CanConfirmMove()) return;

        if (!CP.TryMove(
            _popupEntry,
            _destinationId,
            -1,
            out string error))
        {
            ShowError(error);
            return;
        }

        if (EntriesMatch(_selectedEntry, _popupEntry))
        {
            _selectedEntry = null;
        }
        CancelPopup();
    }

    private static void DrawDeletePopup(Rect popup)
    {
        string name = CP.GetEntryName(_popupEntry) ?? "entry";
        string message = _popupEntry?.Kind == CheckpointEntryKind.Folder
            ? "Delete folder '" + name + "' and everything inside it?"
            : "Delete checkpoint '" + name + "'?";
        GUI.Label(
            new Rect(popup.x + 16f, popup.y + 28f, popup.width - 32f, 80f),
            message,
            GuiResources.PopupMessageStyle);
        DrawPopupButtons(popup, new[] { "Delete", "Cancel" }, index =>
        {
            if (index != 0)
            {
                CancelPopup();
                return;
            }
            if (DeleteEntry(_popupEntry))
            {
                CancelPopup();
            }
        });
    }

    private static bool DeleteEntry(EntryRef entry)
    {
        if (_moveMode) return false;

        bool deletingBrowseEntry = EntriesMatch(_selectedEntry, entry);
        if (!CP.TryDelete(entry, out string error))
        {
            ShowError(error);
            return false;
        }
        if (deletingBrowseEntry)
        {
            _selectedEntry = null;
        }
        return true;
    }

    private static void DrawPopupButtons(Rect popup, string[] labels, Action<int> pressed, bool canConfirm = true)
    {
        Rect row = new Rect(popup.x + 16f, popup.yMax - 48f, popup.width - 32f, 32f);
        DrawButtonRow(row, labels, canConfirm, pressed);
    }

    private static void CancelPopup()
    {
        _checkpointPopup = CheckpointPopup.None;
        _popupEntry = null;
        _popupText = "";
        _destinationId = null;
        _popupRow = 0;
        _focusText = false;
        _popupScroll = Vector2.zero;
        GUIUtility.keyboardControl = 0;
    }

    private static List<FolderRecord> SortedEditableFolders()
    {
        var folders = new List<FolderRecord>(CP.Library.Folders);
        if (_popupEntry?.Kind == CheckpointEntryKind.Folder)
        {
            string movingFolderId = _popupEntry.Id;
            folders.RemoveAll(folder => folder.Id == movingFolderId
                || CP.Library.IsDescendantOf(folder.Id, movingFolderId));
        }
        // FIXME: Why the hell are I building both pathnames on every compare?
        folders.Sort((left, right) => string.Compare(
            CP.GetFolderPath(left.Id),
            CP.GetFolderPath(right.Id),
            StringComparison.OrdinalIgnoreCase));
        return folders;
    }

    private static void OpenCheckpointEditor(CheckpointRecord checkpoint)
    {
        if (checkpoint == null) return;
        _draft = checkpoint.Clone();
        _fields = CreateDraftFields(_draft);
        _editorScroll = Vector2.zero;
        _editorHeight = 820f;
        GUIUtility.keyboardControl = 0;
    }

    private static void OpenFolderEditor(FolderRecord folder)
    {
        if (folder == null) return;
        _folderDraft = folder.Clone();
        GUIUtility.keyboardControl = 0;
    }

    private static void DrawFolderEditor(MenuLayout layout)
    {
        const float footerHeight = 95f;
        float editorHeight = Mathf.Max(1f, layout.RemainingHeight - footerHeight);
        Rect editorArea = new Rect(layout.MenuX, layout.CurrentY, layout.Width, editorHeight);
        GUI.BeginGroup(editorArea);
        MenuLayout editor = new MenuLayout(0f, 0f, editorArea.width, editorArea.height);

        ModMenuWidgets.SectionHeader(editor, "Edit Folder");
        GUI.Label(editor.GetElementRect(20f), "Folder name", GuiResources.LabelStyle);
        _folderDraft.Name = ModMenuWidgets.DrawTextField(
            editor.GetElementRect(ModMenuWidgets.RowHeight),
            _folderDraft.Name,
            GuiResources.TextFieldTexture,
            GuiResources.TextFieldStyle);

        ModMenuWidgets.SectionHeader(editor, "Folder Overrides");
        CP.GetInheritedFolderDefaults(
            _folderDraft.Id,
            out bool inheritedFreeze,
            out bool inheritedCamera);
        _folderDraft.FreezeAfterTeleport = (TeleportOptionOverride)ModMenuWidgets.SegmentedChoiceRow(
            editor,
            "Freeze after teleport",
            OverrideLabels(inheritedFreeze),
            (int)_folderDraft.FreezeAfterTeleport);
        _folderDraft.SnapCamera = (TeleportOptionOverride)ModMenuWidgets.SegmentedChoiceRow(
            editor,
            "Restore saved camera view",
            OverrideLabels(inheritedCamera),
            (int)_folderDraft.SnapCamera);
        GUI.EndGroup();

        layout.CurrentY += editorHeight;
        DrawCheckpointEditorFooter(
            layout,
            _folderDraft.Name,
            CloseFolderEditor,
            SaveFolderEditor);
    }

    private static void SaveFolderEditor()
    {
        if (!CP.TrySaveFolderDraft(_folderDraft, out string error))
        {
            ShowError(error);
            return;
        }
        if (CP.IsMemoryOnly)
        {
            NotificationController.Show("Folder changes kept for this session");
        }
        CloseFolderEditor();
    }

    private static void CloseFolderEditor()
    {
        _folderDraft = null;
        GUIUtility.keyboardControl = 0;
    }

    private static void DrawCheckpointEditor(MenuLayout layout)
    {
        const float footerHeight = 95f;
        float editorHeight = Mathf.Max(1f, layout.RemainingHeight - footerHeight);
        Rect view = new Rect(layout.MenuX, layout.CurrentY, layout.Width, editorHeight);
        float contentHeight = Mathf.Max(view.height, _editorHeight);
        float contentWidth = ModMenuWidgets.StyledScrollContentWidth(view, contentHeight);
        Rect content = new Rect(0f, 0f, contentWidth, contentHeight);
        _editorScroll = ModMenuWidgets.BeginStyledScrollView(view, _editorScroll, content);
        MenuLayout editor = new MenuLayout(0f, 0f, contentWidth, contentHeight);

        ModMenuWidgets.SectionHeader(editor, "Edit Checkpoint");
        GUI.Label(editor.GetElementRect(20f), "Checkpoint name", GuiResources.LabelStyle);
        _draft.Name = ModMenuWidgets.DrawTextField(
            editor.GetElementRect(ModMenuWidgets.RowHeight),
            _draft.Name,
            GuiResources.TextFieldTexture,
            GuiResources.TextFieldStyle);
        DrawButtonRow(
            editor.GetElementRect(ModMenuWidgets.RowHeight),
            new[] { "Update to Current State", "Update to Current Position Only" },
            true,
            index =>
            {
                if (index == 0)
                {
                    CaptureFullDraftState();
                }
                else
                {
                    CaptureCurrentDraftPosition();
                }
            });

        ModMenuWidgets.SectionHeader(editor, "Checkpoint State");
        DrawVectorEditor(
            editor,
            "Location",
            ref _fields.PositionX,
            ref _fields.PositionY,
            ref _fields.PositionZ);
        DrawAngleEditor(
            editor,
            "Player Direction",
            ref _fields.PlayerPitch,
            ref _fields.PlayerYaw,
            ref _fields.PlayerRotationEdited);
        DrawAngleEditor(
            editor,
            "Camera View",
            ref _fields.CameraPitch,
            ref _fields.CameraYaw,
            ref _fields.CameraRotationEdited);

        // People keep thinking theres something wrong with the velocity code here. I dont think there is. I think the UI just sucks ass. You can hit Stop and the ball will still spin because theres a second Stop for that.
        // I should probably make that clearer but I will never because I fucking hate doing UI things
        ModMenuWidgets.SectionHeader(editor, "Movement After Teleport");
        GUI.Label(editor.GetElementRect(22f), "Movement speed", GuiResources.LabelStyle);
        _draft.Teleport.LinearVelocityMode = (CheckpointVelocityMode)DrawChoiceRow(
            editor,
            new[] { "Use Saved", "Stop", "Keep Current", "Set Value" },
            (int)_draft.Teleport.LinearVelocityMode);
        if (_draft.Teleport.LinearVelocityMode == CheckpointVelocityMode.Custom)
        {
            DrawVectorEditor(
                editor,
                "Movement values",
                ref _fields.CustomLinearX,
                ref _fields.CustomLinearY,
                ref _fields.CustomLinearZ);
        }

        GUI.Label(editor.GetElementRect(22f), "Spin speed", GuiResources.LabelStyle);
        _draft.Teleport.AngularVelocityMode = (CheckpointVelocityMode)DrawChoiceRow(
            editor,
            new[] { "Use Saved", "Stop", "Keep Current", "Set Value" },
            (int)_draft.Teleport.AngularVelocityMode);
        if (_draft.Teleport.AngularVelocityMode == CheckpointVelocityMode.Custom)
        {
            DrawVectorEditor(
                editor,
                "Spin values",
                ref _fields.CustomAngularX,
                ref _fields.CustomAngularY,
                ref _fields.CustomAngularZ);
        }

        ModMenuWidgets.SectionHeader(editor, "Checkpoint Options");
        CP.GetCheckpointDefaults(
            _draft.ParentFolderId,
            out bool inheritedFreeze,
            out bool inheritedCamera);
        _draft.Teleport.FreezeAfterTeleport = (TeleportOptionOverride)ModMenuWidgets.SegmentedChoiceRow(
            editor,
            "Freeze after teleport",
            OverrideLabels(inheritedFreeze),
            (int)_draft.Teleport.FreezeAfterTeleport);
        _draft.Teleport.SnapCamera = (TeleportOptionOverride)ModMenuWidgets.SegmentedChoiceRow(
            editor,
            "Restore saved camera view",
            OverrideLabels(inheritedCamera),
            (int)_draft.Teleport.SnapCamera);

        _editorHeight = Mathf.Max(view.height, editor.CurrentY + 10f);
        _editorScroll = ModMenuWidgets.EndStyledScrollView(
            view,
            _editorHeight,
            _editorScroll,
            EditorScrollId);

        layout.CurrentY += editorHeight;
        DrawCheckpointEditorFooter(
            layout,
            _draft.Name,
            CloseCheckpointEditor,
            SaveCheckpointEditor);
    }

    private static void DrawCheckpointEditorFooter(
        MenuLayout layout,
        string name,
        Action exit,
        Action save)
    {
        ModMenuWidgets.SectionHeader(layout, "Selected: " + name);
        DrawButtonRow(
            layout.GetRect(ModMenuWidgets.ButtonHeight),
            new[] { "Exit", "Save" },
            true,
            index =>
            {
                if (index == 0)
                {
                    exit();
                }
                else
                {
                    save();
                }
            });
    }

    private static string[] OverrideLabels(bool inheritedValue)
    {
        return new[] { "Default: " + (inheritedValue ? "On" : "Off"), "On", "Off" };
    }

    private static EditFields CreateDraftFields(CheckpointRecord checkpoint)
    {
        Vector3 playerAngles = NormalizeEuler(CP.ToUnity(checkpoint.State.PlayerRotation).eulerAngles);
        Vector3 cameraAngles = NormalizeEuler(CP.ToUnity(checkpoint.State.CameraRotation).eulerAngles);
        return new EditFields
        {
            PositionX = FormatEditable(checkpoint.State.Position.X),
            PositionY = FormatEditable(checkpoint.State.Position.Y),
            PositionZ = FormatEditable(checkpoint.State.Position.Z),
            PlayerPitch = FormatEditable(playerAngles.x),
            PlayerYaw = FormatEditable(playerAngles.y),
            CameraPitch = FormatEditable(cameraAngles.x),
            CameraYaw = FormatEditable(cameraAngles.y),
            CustomLinearX = FormatEditable(checkpoint.Teleport.CustomLinearVelocity.X),
            CustomLinearY = FormatEditable(checkpoint.Teleport.CustomLinearVelocity.Y),
            CustomLinearZ = FormatEditable(checkpoint.Teleport.CustomLinearVelocity.Z),
            CustomAngularX = FormatEditable(checkpoint.Teleport.CustomAngularVelocity.X),
            CustomAngularY = FormatEditable(checkpoint.Teleport.CustomAngularVelocity.Y),
            CustomAngularZ = FormatEditable(checkpoint.Teleport.CustomAngularVelocity.Z),
        };
    }

    private static void CaptureCurrentDraftPosition()
    {
        if (!CP.TryCaptureCurrentPosition(out CheckpointVector3 position, out string error))
        {
            ShowError(error);
            return;
        }
        _draft.State.Position = position;
        _fields.PositionX = FormatEditable(position.X);
        _fields.PositionY = FormatEditable(position.Y);
        _fields.PositionZ = FormatEditable(position.Z);
    }

    private static void CaptureFullDraftState()
    {
        if (!CP.TryCaptureCurrentState(out CheckpointState state, out string error))
        {
            ShowError(error);
            return;
        }
        _draft.State = state;
        EditFields stateFields = CreateDraftFields(_draft);
        stateFields.CustomLinearX = _fields.CustomLinearX;
        stateFields.CustomLinearY = _fields.CustomLinearY;
        stateFields.CustomLinearZ = _fields.CustomLinearZ;
        stateFields.CustomAngularX = _fields.CustomAngularX;
        stateFields.CustomAngularY = _fields.CustomAngularY;
        stateFields.CustomAngularZ = _fields.CustomAngularZ;
        _fields = stateFields;
    }

    private static void SaveCheckpointEditor()
    {
        if (!TryApplyDraftFields(out string error))
        {
            ShowError(error);
            return;
        }
        if (!CP.TrySaveCheckpointDraft(_draft, out error))
        {
            ShowError(error);
            return;
        }
        if (CP.IsMemoryOnly)
        {
            NotificationController.Show("Checkpoint changes kept for this session");
        }
        CloseCheckpointEditor();
    }

    private static bool TryApplyDraftFields(out string error)
    {
        error = "Enter valid numbers in every visible checkpoint field.";
        if (!TryVector(
            _fields.PositionX,
            _fields.PositionY,
            _fields.PositionZ,
            out CheckpointVector3 position))
        {
            return false;
        }

        if (_fields.PlayerRotationEdited)
        {
            if (!TryFloat(_fields.PlayerPitch, out float pitch)
                || !TryFloat(_fields.PlayerYaw, out float yaw))
            {
                return false;
            }
            _draft.State.PlayerRotation = CP.FromUnity(Quaternion.Euler(pitch, yaw, 0f));
        }
        if (_fields.CameraRotationEdited)
        {
            if (!TryFloat(_fields.CameraPitch, out float pitch)
                || !TryFloat(_fields.CameraYaw, out float yaw))
            {
                return false;
            }
            _draft.State.CameraRotation = CP.FromUnity(Quaternion.Euler(pitch, yaw, 0f));
        }

        if (_draft.Teleport.LinearVelocityMode == CheckpointVelocityMode.Custom)
        {
            if (!TryVector(
                _fields.CustomLinearX,
                _fields.CustomLinearY,
                _fields.CustomLinearZ,
                out CheckpointVector3 customLinear))
            {
                return false;
            }
            _draft.Teleport.CustomLinearVelocity = customLinear;
        }

        if (_draft.Teleport.AngularVelocityMode == CheckpointVelocityMode.Custom)
        {
            if (!TryVector(
                _fields.CustomAngularX,
                _fields.CustomAngularY,
                _fields.CustomAngularZ,
                out CheckpointVector3 customAngular))
            {
                return false;
            }
            _draft.Teleport.CustomAngularVelocity = customAngular;
        }

        _draft.State.Position = position;
        error = null;
        return true;
    }

    private static void CloseCheckpointEditor()
    {
        _draft = null;
        _fields = null;
        _editorScroll = Vector2.zero;
        GUIUtility.keyboardControl = 0;
    }

    private static void ResetCheckpointTransientUi()
    {
        CancelPopup();
        CloseCheckpointEditor();
        CloseFolderEditor();
        _selectedEntry = null;
        _moveMode = false;
        CancelDrag();
    }

    private static void DrawVectorEditor(
        MenuLayout layout,
        string label,
        ref string x,
        ref string y,
        ref string z)
    {
        GUI.Label(layout.GetElementRect(20f), label, GuiResources.LabelStyle);
        Rect row = layout.GetElementRect(ModMenuWidgets.RowHeight);
        float gap = 12f;
        float width = Mathf.Max(1f, (row.width - gap * 2f) / 3f);
        x = DrawTextCell(new Rect(row.x, row.y, width, row.height), "X", x);
        y = DrawTextCell(new Rect(row.x + width + gap, row.y, width, row.height), "Y", y);
        z = DrawTextCell(new Rect(row.x + (width + gap) * 2f, row.y, width, row.height), "Z", z);
    }

    private static void DrawAngleEditor(
        MenuLayout layout,
        string label,
        ref string pitch,
        ref string yaw,
        ref bool edited)
    {
        GUI.Label(layout.GetElementRect(20f), label, GuiResources.LabelStyle);
        Rect row = layout.GetElementRect(ModMenuWidgets.RowHeight);
        float gap = 12f;
        float width = Mathf.Max(1f, (row.width - gap) * 0.5f);
        string newPitch = DrawTextCell(new Rect(row.x, row.y, width, row.height), "Up / Down", pitch);
        string newYaw = DrawTextCell(new Rect(row.x + width + gap, row.y, width, row.height), "Left / Right", yaw);
        edited |= newPitch != pitch || newYaw != yaw;
        pitch = newPitch;
        yaw = newYaw;
    }

    private static string DrawTextCell(Rect rect, string label, string value)
    {
        float labelWidth = Mathf.Min(
            GuiResources.LabelStyle.CalcSize(new GUIContent(label)).x + 5f,
            rect.width * 0.48f);
        GUI.Label(new Rect(rect.x, rect.y, labelWidth, rect.height), label, GuiResources.LabelStyle);
        return ModMenuWidgets.DrawTextField(
            new Rect(rect.x + labelWidth, rect.y, Mathf.Max(1f, rect.width - labelWidth), rect.height),
            value,
            GuiResources.TextFieldTexture,
            GuiResources.TextFieldStyle);
    }

    private static int DrawChoiceRow(MenuLayout layout, string[] labels, int selected)
    {
        Rect row = layout.GetElementRect(ModMenuWidgets.RowHeight);
        float gap = 4f;
        float width = Mathf.Max(1f, (row.width - gap * (labels.Length - 1)) / labels.Length);
        for (int index = 0; index < labels.Length; index++)
        {
            Rect button = new Rect(row.x + index * (width + gap), row.y, width, row.height);
            Texture2D texture = selected == index
                ? GuiResources.ToggleOnTexture
                : GuiResources.ToggleOffTexture;
            if (ModMenuWidgets.DrawButton(button, labels[index], texture, GuiResources.ButtonStyle))
            {
                selected = index;
            }
        }
        return selected;
    }

    private static void DrawButtonRow(Rect row, string[] labels, bool firstEnabled, Action<int> pressed)
    {
        float gap = 5f;
        float width = Mathf.Max(1f, (row.width - gap * (labels.Length - 1)) / labels.Length);
        for (int index = 0; index < labels.Length; index++)
        {
            Rect button = new Rect(row.x + index * (width + gap), row.y, width, row.height);
            bool previousEnabled = GUI.enabled;
            bool interactive = index != 0 || firstEnabled;
            GUI.enabled = previousEnabled && interactive;
            Texture2D texture = interactive
                ? GuiResources.ButtonTexture
                : GuiResources.ToggleOffTexture;
            if (ModMenuWidgets.DrawButton(button, labels[index], texture, GuiResources.ButtonStyle))
            {
                pressed(index);
            }
            GUI.enabled = previousEnabled;
        }
    }

    private static void Navigate(IReadOnlyList<EntryRef> entries, float viewHeight)
    {
        if (GUIUtility.keyboardControl != 0 || _checkpointPopup != CheckpointPopup.None) return;

        NavInput navigation = ReadNavigation();
        if (navigation.Cancel)
        {
            string rootId = CP.Library.RootFolderId;
            if (_currentFolderId != rootId)
            {
                OpenFolder(CP.GetParentFolderId(
                    new EntryRef(CheckpointEntryKind.Folder, _currentFolderId)));
            }
            else if (_moveMode)
            {
                SetMoveMode(false);
            }
            return;
        }
        if (entries.Count == 0) return;
        if (navigation.Vertical != 0)
        {
            _focusRow = Mathf.Clamp(
                _focusRow + navigation.Vertical,
                0,
                entries.Count - 1);
            ScrollToRow(ref _listScroll, _focusRow, viewHeight);
        }
        if (navigation.Submit)
        {
            EntryRef focused = entries[Mathf.Clamp(_focusRow, 0, entries.Count - 1)];
            if (EntriesMatch(_selectedEntry, focused))
            {
                if (focused.Kind == CheckpointEntryKind.Folder)
                {
                    OpenFolder(focused.Id);
                }
                else if (CP.TeleportSelected())
                {
                    AfterCheckpointTeleport();
                }
            }
            else
            {
                SelectEntry(focused);
            }
        }
    }

    private static NavInput ReadNavigation()
    {
        NavInput result = default;
        Event current = Event.current;
        if (current.type == EventType.KeyDown)
        {
            switch (current.keyCode)
            {
                case KeyCode.UpArrow: result.Vertical = -1; break;
                case KeyCode.DownArrow: result.Vertical = 1; break;
                case KeyCode.Return:
                case KeyCode.KeypadEnter: result.Submit = true; break;
                case KeyCode.Backspace:
                case KeyCode.Escape: result.Cancel = true; break;
            }

            if (result.Vertical != 0 || result.Submit || result.Cancel)
            {
                current.Use();
            }
        }

        // One button down per frame, no matter how many times they call OnGUI.
        if (_lastNavFrame == Time.frameCount) return result;
        _lastNavFrame = Time.frameCount;

        IControls controls = PlayerContext.Controller?.InputControls;
        if (controls == null) return result;
        float vertical = controls.GetRawAxis(Controls.MovementAxis.UIVertical);
        if (Mathf.Abs(vertical) >= 0.55f && Mathf.Abs(_lastVertical) < 0.55f)
        {
            result.Vertical = vertical > 0f ? -1 : 1;
        }
        _lastVertical = vertical;
        result.Submit |= controls.GetButtonDown(UserActions.UISUBMIT);
        result.Cancel |= controls.GetButtonDown(UserActions.UICANCEL);
        return result;
    }

    private static void ScrollToRow(ref Vector2 scroll, int index, float height)
    {
        float top = index * RowStep;
        float bottom = top + RowHeight;
        if (top < scroll.y) scroll.y = top;
        else if (bottom > scroll.y + height) scroll.y = Mathf.Max(0f, bottom - height);
    }

    private static bool TryVector(string x, string y, string z, out CheckpointVector3 value)
    {
        value = CheckpointVector3.Zero;
        if (!TryFloat(x, out float parsedX)
            || !TryFloat(y, out float parsedY)
            || !TryFloat(z, out float parsedZ))
        {
            return false;
        }
        value = new CheckpointVector3(parsedX, parsedY, parsedZ);
        return true;
    }

    private static bool TryFloat(string text, out float value)
    {
        return float.TryParse(
            text,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out value)
            && NumberUtility.IsFinite(value);
    }

    private static string FormatEditable(float value)
    {
        return value.ToString("0.######", CultureInfo.InvariantCulture);
    }

    private static Vector3 NormalizeEuler(Vector3 euler)
    {
        return new Vector3(NormalizeAngle(euler.x), NormalizeAngle(euler.y), NormalizeAngle(euler.z));
    }

    private static float NormalizeAngle(float angle)
    {
        angle %= 360f;
        return angle > 180f ? angle - 360f : angle;
    }

    internal static void AfterCheckpointTeleport()
    {
        if (ModConfig.CloseMenuAfterTeleport.Value)
        {
            Close();
        }
    }

    private static void ShowError(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        NotificationController.Show(message);
        PracticeModMain.Log?.LogWarning(message);
    }

    private static void DrawWrappedLabel(Rect rect, string text)
    {
        GUI.Label(rect, text ?? "", GuiResources.PopupMessageStyle);
    }
}
