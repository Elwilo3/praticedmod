using System;
using System.Collections.Generic;
using FMODUnity;
using Isto.Core.Inputs;
using Isto.GTW;
using Rewired;
using UnityEngine;
// This whole thing is a stinky mess but it works. I dont really care about the code quality here because this is a mod that wont need to be maintained or updated for a long time. If it breaks, Ill fix it then. 
// I dont fucking understand Unitys UI system and I dont want to spend time learning it. So this is what I get I guess. I guess I deserve this I guess. 
namespace PracticeMod.UI;
internal static partial class ModMenu
{
    private enum MenuCategory
    {
        Practice = 0,
        Checkpoints = 1,
        Settings = 2,
    }

    private const int LastUsedStartPage = 3;
    private static readonly MenuCategory[] MenuTabOrder =
    {
        MenuCategory.Practice,
        MenuCategory.Checkpoints,
        MenuCategory.Settings,
    };

    private static bool _showMenu;
    private static MenuCategory _currentCategory = MenuCategory.Checkpoints;

    public static bool IsOpen => _showMenu;

    public static void Toggle()
    {
        if (!_showMenu && GameTime.IsNativePauseOpen)
        {
            NotificationController.Show("Close the game menu first");
            return;
        }

        if (_showMenu)
        {
            Close();
        }
        else
        {
            _showMenu = true;
            SetGameplayAudioPaused(true);
            int startTab = ModConfig.DefaultMenuTab.Value == LastUsedStartPage
                ? ModConfig.LastMenuTab.Value
                : ModConfig.DefaultMenuTab.Value;
            SetCurrentCategory((MenuCategory)startTab);

            GUIUtility.keyboardControl = 0;
        }
    }

    private static void Close() => CloseMenu(true);

    internal static void ForceClose() => CloseMenu(!GameTime.IsNativePauseOpen);

    private static void CloseMenu(bool restoreGame)
    {
        if (!_showMenu) return;

        ResetCheckpointTransientUi();
        ReleaseMenuUiControlMode(restoreGame);
        CancelMenuWidthDrag();
        _showMenu = false;
        _rebindTarget = null;
        ModMenuWidgets.ReleaseStyledScrollbar();
        GUIUtility.keyboardControl = 0;
        ModConfig.Flush();
        if (restoreGame)
        {
            SetGameplayAudioPaused(false);
        }
    }

    private static void SetGameplayAudioPaused(bool paused)
    {
        try
        {
            RuntimeManager.GetBus(GTWConstants.GAMEPLAY_SFX_BUS_PATH).setPaused(paused);
            RuntimeManager.GetBus(GTWConstants.GAMEPLAY_DIALOGUE_BUS_PATH).setPaused(paused);
            RuntimeManager.GetBus(GTWConstants.AMBIENT_BUS_PATH).setPaused(paused);
            RuntimeManager.GetBus(GTWConstants.MUSIC_BUS_PATH).setPaused(paused);
        }
        catch (Exception exception)
        {
            PracticeModMain.Log?.LogWarning(
                $"Failed to {(paused ? "pause" : "resume")} gameplay audio: {exception.Message}");
        }
    }

    public static void Draw()
    {
        GuiResources.EnsureInitialized();

        NotificationController.Draw();
        GUI.Label(new Rect(Screen.width - 120, Screen.height - 25, 100, 20), "Practice Mod", GuiResources.LabelStyle);

        if (!_showMenu) return;

        if (!IsCategoryEnabled(_currentCategory))
        {
            SetCurrentCategory(MenuCategory.Settings);
        }

        EnsureMenuUiControlMode();

        // Eat the Tab that opened the menu before the first edit control gets it.
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Tab)
        {
            Event.current.Use();
        }

        float menuWidth = Mathf.Clamp(
            Screen.width * ModConfig.MenuWidthPercent.Value * 0.01f,
            1f,
            Mathf.Max(1f, Screen.width));
        float remainingWidth = Mathf.Max(0f, Screen.width - menuWidth);
        float edgeMargin = Mathf.Min(10f, remainingWidth * 0.5f);
        float windowX = ModConfig.UiOnRightSide.Value
            ? Screen.width - menuWidth - edgeMargin
            : edgeMargin;

        ModMenuWidgets.DrawBox(new Rect(windowX, 10, menuWidth, Screen.height - 20), GuiResources.WindowTexture);
        GUI.Label(new Rect(windowX, 20, menuWidth, 25), "Practice Mod", GuiResources.TitleStyle);

        const float tabsY = 50f;
        bool previousGuiEnabled = GUI.enabled;
        GUI.enabled = previousGuiEnabled
            && _checkpointPopup == CheckpointPopup.None
            && _rebindTarget == null;
        DrawCategoryTabs(windowX, tabsY, menuWidth);

        float contentTop = tabsY + ModMenuWidgets.ButtonHeight + 10;
        float contentLeftInset = Mathf.Min(10f, menuWidth * 0.05f);
        float contentRightInset = contentLeftInset;
        Rect contentArea = new Rect(
            windowX + contentLeftInset,
            contentTop,
            Mathf.Max(1f, menuWidth - contentLeftInset - contentRightInset),
            Mathf.Max(1f, Screen.height - contentTop - 20f));
        GUI.BeginGroup(contentArea);

        MenuLayout layout = new MenuLayout(0, 0, contentArea.width, contentArea.height);
        switch (_currentCategory)
        {
            case MenuCategory.Practice:
                DrawMovementTab(layout);
                break;
            case MenuCategory.Checkpoints:
                DrawCheckpointsTab(layout);
                break;
            case MenuCategory.Settings:
                DrawSettingsTab(layout);
                break;
        }

        GUI.EndGroup();
        GUI.enabled = previousGuiEnabled;

        if (_checkpointPopup != CheckpointPopup.None)
        {
            DrawCheckpointPopupOverlay();
        }

        if (_rebindTarget != null)
        {
            DrawRebindPopup();
        }
    }

    private static void DrawCategoryTabs(float windowX, float y, float menuWidth)
    {
        float inset = Mathf.Min(10f, menuWidth * 0.05f);
        float availableWidth = Mathf.Max(3f, menuWidth - inset * 2f);
        int tabCount = EnabledTabCount();
        float gap = Mathf.Min(10f, availableWidth * 0.025f);
        float buttonWidth = Mathf.Max(
            1f,
            (availableWidth - gap * Mathf.Max(0, tabCount - 1)) / Mathf.Max(1, tabCount));
        float baseX = windowX + inset;
        float h = ModMenuWidgets.ButtonHeight;

        int visibleIndex = 0;
        foreach (MenuCategory category in MenuTabOrder)
        {
            if (!IsCategoryEnabled(category)) continue;

            string label = category.ToString();
            DrawCategoryButton(
                new Rect(baseX + visibleIndex * (buttonWidth + gap), y, buttonWidth, h),
                label,
                category);
            visibleIndex++;
        }
    }

    private static void DrawCategoryButton(Rect rect, string label, MenuCategory category)
    {
        GUIStyle style = GuiResources.TabStyle;
        style.fontSize = FittedTabFontSize(style, label, rect.width);
        Texture2D texture = category == _currentCategory
            ? GuiResources.ActiveTabTexture
            : GuiResources.ButtonTexture;
        if (ModMenuWidgets.DrawButton(rect, label, texture, style))
        {
            ModMenuWidgets.ReleaseStyledScrollbar();
            SetCurrentCategory(category);
        }
    }

    private static void SetCurrentCategory(MenuCategory category)
    {
        if (!IsCategoryEnabled(category)) category = MenuCategory.Settings;
        bool oldUsesUiControls = CategoryUsesUiControlMode(_currentCategory);
        bool newUsesUiControls = CategoryUsesUiControlMode(category);
        if (_currentCategory == MenuCategory.Checkpoints && category != MenuCategory.Checkpoints)
        {
            ResetCheckpointTransientUi();
        }
        if (oldUsesUiControls && !newUsesUiControls)
        {
            ReleaseMenuUiControlMode(restore: true);
        }

        _currentCategory = category;
        ModConfig.LastMenuTab.Value = (int)category;
        if (newUsesUiControls)
        {
            EnsureMenuUiControlMode();
        }
    }

    private static bool IsCategoryEnabled(MenuCategory category)
    {
        switch (category)
        {
            case MenuCategory.Practice:
                return ModConfig.MovementMenuEnabled.Value;
            case MenuCategory.Checkpoints:
                return ModConfig.CheckpointsMenuEnabled.Value;
            case MenuCategory.Settings:
                return true;
            default:
                return false;
        }
    }

    private static int EnabledTabCount()
    {
        return 1 + (ModConfig.MovementMenuEnabled.Value ? 1 : 0)
                 + (ModConfig.CheckpointsMenuEnabled.Value ? 1 : 0);
    }

    private static int FittedTabFontSize(GUIStyle style, string label, float width)
    {
        for (int fontSize = 12; fontSize >= 4; fontSize--)
        {
            style.fontSize = fontSize;
            if (style.CalcSize(new GUIContent(label)).x <= width) return fontSize;
        }
        return 4;
    }

    private static readonly int MovementScrollbarHash = "PracticeModMovementScrollbar".GetHashCode();
    private static Vector2 _movementScroll;

    private static float _movementContentHeight = 1600f;

    private static void DrawMovementTab(MenuLayout viewportLayout)
    {
        Rect viewRect = new Rect(
            viewportLayout.MenuX,
            viewportLayout.CurrentY,
            viewportLayout.Width,
            viewportLayout.RemainingHeight);
        float contentWidth = ModMenuWidgets.StyledScrollContentWidth(
            viewRect, _movementContentHeight);
        Rect contentRect = new Rect(0f, 0f, contentWidth, _movementContentHeight);

        _movementScroll = ModMenuWidgets.BeginStyledScrollView(
            viewRect, _movementScroll, contentRect);

        MenuLayout contentLayout = new MenuLayout(0f, 0f, contentWidth, _movementContentHeight);
        DrawMovementContent(contentLayout);
        _movementContentHeight = contentLayout.CurrentY;

        _movementScroll = ModMenuWidgets.EndStyledScrollView(
            viewRect, _movementContentHeight, _movementScroll, MovementScrollbarHash);
    }

    private static void DrawMovementContent(MenuLayout layout)
    {
        ModMenuWidgets.SectionHeader(layout, "NoClip Settings");

        bool noclipActive = ModMenuWidgets.ToggleRow(layout, "NoClip:", NoclipController.IsActive);
        if (noclipActive != NoclipController.IsActive)
        {
            NoclipController.Toggle();
        }

        ModConfig.NoclipSpeed.Value = ModMenuWidgets.LabeledSlider(layout,
            "Normal Speed:", ModConfig.NoclipSpeed.Value, 1f, 30f);
        ModConfig.NoclipFastMultiplier.Value = ModMenuWidgets.LabeledSlider(layout,
            "Fast Speed Multiplier:", ModConfig.NoclipFastMultiplier.Value, 1f, 5f);
        layout.AddSpace(15);

        ModMenuWidgets.SectionHeader(layout, "Physics Modifications");

        bool timeScaleActive = ModMenuWidgets.ToggleWithSlider(
            layout,
            "Time Scale:",
            GameTime.SlowMotion,
            ModConfig.SlowMotionScale,
            0.1f,
            1f,
            "F2");
        if (timeScaleActive != GameTime.SlowMotion)
        {
            GameTime.Toggle();
        }

        ModConfig.RagdollDisabled.Value = ModMenuWidgets.ToggleRow(
            layout, "Disable Ragdoll:", ModConfig.RagdollDisabled.Value);

        layout.AddSpace(5f);
        ModConfig.PlayerBallDisplay.Value = ModMenuWidgets.PlayerBallDisplayRow(
            layout,
            "Models:",
            ModConfig.PlayerBallDisplay.Value);

        ModConfig.PhysicsEnabled.Value = ModMenuWidgets.ToggleRow(layout,
            "Physics Mod:", ModConfig.PhysicsEnabled.Value);
        layout.AddSpace(5);

        DrawPhysicsProperties(layout, ModConfig.PhysicsEnabled.Value);
    }

    private static void DrawPhysicsProperties(MenuLayout layout, bool physicsEnabled)
    {
        ModMenuWidgets.ToggleWithSlider(layout, "Gravity:", ModConfig.GravityEnabled, ModConfig.Gravity, 0f, 20f, interactive: physicsEnabled);
        ModMenuWidgets.ToggleWithSlider(layout, "Max Gravity Angle:", ModConfig.MaxGravityAngleEnabled, ModConfig.MaxGravityAngle, 0f, 90f, interactive: physicsEnabled);
        ModMenuWidgets.ToggleWithSlider(layout, "Max Torque:", ModConfig.MaxTorqueEnabled, ModConfig.MaxTorque, 10f, 200f, interactive: physicsEnabled);
        ModMenuWidgets.ToggleWithSlider(layout, "Acceleration:", ModConfig.AccelerationEnabled, ModConfig.Acceleration, 10f, 400f, interactive: physicsEnabled);
        ModMenuWidgets.ToggleWithSlider(layout, "Friction:", ModConfig.FrictionEnabled, ModConfig.Friction, 0f, 2f, "F2", physicsEnabled);
        ModMenuWidgets.ToggleWithSlider(layout, "Drag:", ModConfig.DragEnabled, ModConfig.Drag, 0f, 0.1f, "F3", physicsEnabled);
        ModMenuWidgets.ToggleWithSlider(layout, "Constant Speed:", ModConfig.ConstantSpeedEnabled, ModConfig.ConstantSpeed, 1f, 60f, interactive: physicsEnabled);
        ModMenuWidgets.ToggleWithSlider(layout, "Grab Ability Drag:", ModConfig.GrabAbilityDragEnabled, ModConfig.GrabAbilityDrag, 0f, 20f, interactive: physicsEnabled);
        ModMenuWidgets.ToggleWithSlider(layout, "Bounciness:", ModConfig.GroundBouncinessEnabled, ModConfig.GroundBounciness, 0f, 1f, "F2", physicsEnabled);
        ModMenuWidgets.ToggleWithSlider(layout, "Air Bounciness:", ModConfig.AirBouncinessEnabled, ModConfig.AirBounciness, 0f, 1f, "F2", physicsEnabled);
        ModMenuWidgets.ToggleWithSlider(layout, "Ball Radius:", ModConfig.BallRadiusEnabled, ModConfig.BallRadius, 0.1f, 1f, "F2", physicsEnabled);
        layout.AddSpace(5);
    }

    private static readonly KeyCode[] AllKeyCodes = (KeyCode[])Enum.GetValues(typeof(KeyCode));
    private const int SettingsScrollbarHash = 0x50534D53;
    private static KeyBinding _rebindTarget;
    private static bool _rebindPrimarySlot;
    private static Vector2 _settingsScroll;
    private static float _settingsContentHeight = 1f;
    private static bool _menuWidthDragging;
    private static float _menuWidthDraft;

    public static bool IsRebinding => _rebindTarget != null;

    public static bool IsCapturingInput =>
        _rebindTarget != null
        || (_showMenu
            && (_currentCategory == MenuCategory.Checkpoints
                || _currentCategory == MenuCategory.Practice
                || GUIUtility.keyboardControl != 0
                || _checkpointPopup != CheckpointPopup.None));

    private static void DrawSettingsTab(MenuLayout layout)
    {
        Rect view = new Rect(layout.MenuX, layout.CurrentY, layout.Width, layout.RemainingHeight);
        float contentHeight = Mathf.Max(view.height, _settingsContentHeight);
        float contentWidth = ModMenuWidgets.StyledScrollContentWidth(view, contentHeight);
        Rect content = new Rect(0f, 0f, contentWidth, contentHeight);

        _settingsScroll = ModMenuWidgets.BeginStyledScrollView(view, _settingsScroll, content);
        MenuLayout scrolled = new MenuLayout(0f, 0f, contentWidth, contentHeight);
        DrawSettingsContent(scrolled);
        _settingsContentHeight = Mathf.Max(view.height, scrolled.CurrentY + 10f);
        _settingsScroll = ModMenuWidgets.EndStyledScrollView(
            view,
            _settingsContentHeight,
            _settingsScroll,
            SettingsScrollbarHash);
    }

    private static void DrawSettingsContent(MenuLayout layout)
    {
        ModMenuWidgets.SectionHeader(layout, "Keybinds");
        DrawKeybindTable(layout);

        ModMenuWidgets.SectionHeader(layout, "Enabled Menus");
        DrawEnabledMenuSelector(layout);
        layout.AddSpace(10f);

        ModMenuWidgets.SectionHeader(layout, "Menu Settings");

        DrawMenuWidthSlider(layout);
        ModConfig.UiOnRightSide.Value = ModMenuWidgets.ToggleRow(layout,
            ModConfig.UiOnRightSide.Value ? "UI Position: Right Side" : "UI Position: Left Side",
            ModConfig.UiOnRightSide.Value);
        ModConfig.FreezeTimeWhileMenuOpen.Value = ModMenuWidgets.ToggleRow(layout,
            "Freeze Time While Menu Open:", ModConfig.FreezeTimeWhileMenuOpen.Value);
        ModConfig.FreezeCameraWhileMenuOpen.Value = ModMenuWidgets.ToggleRow(layout,
            "Freeze Camera While Menu Open:", ModConfig.FreezeCameraWhileMenuOpen.Value);
        layout.AddSpace(5);

        DrawMenuStartPageSelector(layout);

        layout.AddSpace(10f);
        ModMenuWidgets.SectionHeader(layout, "Checkpoint Settings");
        ModConfig.FreezeAfterTeleport.Value = ModMenuWidgets.ToggleRow(
            layout,
            "Freeze after teleport by default:",
            ModConfig.FreezeAfterTeleport.Value);
        ModConfig.SnapCameraAfterTeleport.Value = ModMenuWidgets.ToggleRow(
            layout,
            "Restore saved camera view by default:",
            ModConfig.SnapCameraAfterTeleport.Value);
        ModConfig.CloseMenuAfterTeleport.Value = ModMenuWidgets.ToggleRow(
            layout,
            "Close Practice Menu after teleporting:",
            ModConfig.CloseMenuAfterTeleport.Value);
    }

    private static void DrawMenuWidthSlider(MenuLayout layout)
    {
        float configuredWidth = ModConfig.MenuWidthPercent.Value;
        if (!_menuWidthDragging)
        {
            _menuWidthDraft = configuredWidth;
        }

        EventType eventType = Event.current.rawType;
        float updatedWidth = ModMenuWidgets.LabeledSlider(
            layout, "Menu Width:", _menuWidthDraft, 5f, 100f, "F0", "%");
        if (!Mathf.Approximately(updatedWidth, _menuWidthDraft))
        {
            _menuWidthDraft = updatedWidth;
            _menuWidthDragging = eventType == EventType.MouseDown
                || eventType == EventType.MouseDrag
                || _menuWidthDragging;
        }

        // Wait for mouse up or the damn slider moves out from under the mouse.
        if (_menuWidthDragging && eventType != EventType.MouseUp) return;

        _menuWidthDragging = false;
        if (!Mathf.Approximately(configuredWidth, _menuWidthDraft))
        {
            ModConfig.MenuWidthPercent.Value = _menuWidthDraft;
        }
    }

    private static void CancelMenuWidthDrag()
    {
        if (!_menuWidthDragging) return;

        _menuWidthDragging = false;
        _menuWidthDraft = ModConfig.MenuWidthPercent.Value;
        GUIUtility.hotControl = 0;
    }

    private static void DrawMenuStartPageSelector(MenuLayout layout)
    {
        var choices = new List<int>(4);
        if (ModConfig.MovementMenuEnabled.Value)
        {
            choices.Add((int)MenuCategory.Practice);
        }
        if (ModConfig.CheckpointsMenuEnabled.Value)
        {
            choices.Add((int)MenuCategory.Checkpoints);
        }

        choices.Add((int)MenuCategory.Settings);
        choices.Add(LastUsedStartPage);

        if (layout.Width < 280f)
        {
            GUI.Label(layout.GetElementRect(20f), "Start Page:", GuiResources.LabelStyle);
            foreach (int choice in choices)
            {
                StartPageLabels(choice, out string label, out _);
                Texture2D texture = ModConfig.DefaultMenuTab.Value == choice
                    ? GuiResources.ToggleOnTexture
                    : GuiResources.ToggleOffTexture;
                if (ModMenuWidgets.DrawButton(
                    layout.GetElementRect(ModMenuWidgets.RowHeight),
                    label,
                    texture,
                    GuiResources.ButtonStyle))
                {
                    ModConfig.DefaultMenuTab.Value = choice;
                }
            }
            return;
        }

        Rect row = layout.GetElementRect(ModMenuWidgets.RowHeight);
        float labelWidth = Mathf.Min(72f, row.width * 0.22f);
        GUI.Label(
            new Rect(row.x, row.y, labelWidth, row.height),
            "Start Page:",
            GuiResources.LabelStyle);
        float segmentsX = row.x + labelWidth;
        float segmentsWidth = Mathf.Max(1f, row.xMax - segmentsX);
        float gap = Mathf.Min(8f, segmentsWidth * 0.02f);
        float segmentWidth = Mathf.Max(
            1f,
            (segmentsWidth - gap * (choices.Count - 1)) / choices.Count);
        for (int i = 0; i < choices.Count; i++)
        {
            Rect segment = new Rect(segmentsX + i * (segmentWidth + gap), row.y, segmentWidth, row.height);
            int choice = choices[i];
            StartPageLabels(choice, out string wideLabel, out string compactLabel);
            Texture2D texture = ModConfig.DefaultMenuTab.Value == choice
                ? GuiResources.ToggleOnTexture
                : GuiResources.ToggleOffTexture;
            if (ModMenuWidgets.DrawButton(
                segment,
                segmentWidth >= 82f ? wideLabel : compactLabel,
                texture,
                GuiResources.ButtonStyle))
            {
                ModConfig.DefaultMenuTab.Value = choice;
            }
        }
    }

    private static void DrawEnabledMenuSelector(MenuLayout layout)
    {
        string[] labels = { "Practice", "Checkpoints" };
        bool[] values =
        {
            ModConfig.MovementMenuEnabled.Value,
            ModConfig.CheckpointsMenuEnabled.Value,
        };

        Rect row = layout.GetElementRect(ModMenuWidgets.RowHeight);
        float gap = Mathf.Min(8f, row.width * 0.02f);
        float width = Mathf.Max(1f, (row.width - gap) / 2f);
        for (int index = 0; index < labels.Length; index++)
        {
            Rect segment = new Rect(row.x + index * (width + gap), row.y, width, row.height);
            Texture2D texture = values[index]
                ? GuiResources.ToggleOnTexture
                : GuiResources.ToggleOffTexture;
            if (ModMenuWidgets.DrawButton(
                segment,
                width >= 82f ? labels[index] : index == 1 ? "Points" : "Practice",
                texture,
                GuiResources.ButtonStyle))
            {
                values[index] = !values[index];
            }
        }

        ModConfig.MovementMenuEnabled.Value = values[0];
        ModConfig.CheckpointsMenuEnabled.Value = values[1];
    }

    private static void StartPageLabels(int choice, out string wideLabel, out string compactLabel)
    {
        switch (choice)
        {
            case (int)MenuCategory.Practice:
                wideLabel = "Practice";
                compactLabel = "Practice";
                break;
            case (int)MenuCategory.Checkpoints:
                wideLabel = "Checkpoints";
                compactLabel = "Points";
                break;
            case LastUsedStartPage:
                wideLabel = "Last Used";
                compactLabel = "Last";
                break;
            default:
                wideLabel = "Settings";
                compactLabel = "Settings";
                break;
        }
    }

    private static void DrawKeybindTable(MenuLayout layout)
    {
        const float rowHeight = ModMenuWidgets.RowHeight;

        foreach (KeyBinding binding in ModConfig.All)
        {
            if (layout.Width < 180f)
            {
                GUI.Label(layout.GetElementRect(20f), binding.DisplayName, GuiResources.LabelStyle);
                if (ModMenuWidgets.DrawButton(
                    layout.GetElementRect(rowHeight),
                    "1: " + binding.Primary.Label,
                    GuiResources.ButtonTexture,
                    GuiResources.ButtonStyle))
                {
                    _rebindTarget = binding;
                    _rebindPrimarySlot = true;
                }
                if (ModMenuWidgets.DrawButton(
                    layout.GetElementRect(rowHeight),
                    "2: " + binding.Secondary.Label,
                    GuiResources.ButtonTexture,
                    GuiResources.ButtonStyle))
                {
                    _rebindTarget = binding;
                    _rebindPrimarySlot = false;
                }
                layout.AddSpace(5f);
                continue;
            }

            Rect rowRect = layout.GetElementRect(rowHeight);
            float spacing = Mathf.Min(10f, rowRect.width * 0.03f);
            float bindingWidth = Mathf.Min(85f, Mathf.Max(1f, rowRect.width * 0.27f));
            float secondaryX = rowRect.xMax - bindingWidth;
            float primaryX = secondaryX - spacing - bindingWidth;
            GUI.Label(
                new Rect(rowRect.x, rowRect.y, Mathf.Max(1f, primaryX - rowRect.x - spacing), rowHeight),
                binding.DisplayName,
                GuiResources.LabelStyle);

            if (ModMenuWidgets.DrawButton(new Rect(primaryX, rowRect.y, bindingWidth, rowHeight), binding.Primary.Label, GuiResources.ButtonTexture, GuiResources.ButtonStyle))
            {
                _rebindTarget = binding;
                _rebindPrimarySlot = true;
            }

            if (ModMenuWidgets.DrawButton(new Rect(secondaryX, rowRect.y, bindingWidth, rowHeight), binding.Secondary.Label, GuiResources.ButtonTexture, GuiResources.ButtonStyle))
            {
                _rebindTarget = binding;
                _rebindPrimarySlot = false;
            }

            layout.AddSpace(5);
        }

        layout.AddSpace(10);
    }

    private static void DrawRebindPopup()
    {
        const float popupWidth = 360f;
        const float popupHeight = 160f;
        Rect popupRect = new Rect(Screen.width / 2 - popupWidth / 2, Screen.height / 2 - popupHeight / 2, popupWidth, popupHeight);
        ModMenuWidgets.DrawBox(popupRect, GuiResources.WindowTexture);

        GUI.Label(new Rect(popupRect.x + 10, popupRect.y + 20, popupRect.width - 20, 30),
            $"Press any key or controller button for: {_rebindTarget.DisplayName}", GuiResources.PopupMessageStyle);
        GUI.Label(new Rect(popupRect.x + 10, popupRect.y + 60, popupRect.width - 20, 30),
            _rebindTarget.Action == ModAction.Menu
                ? "Press ESC to cancel and keep the current Menu binding"
                : "Press ESC to clear the binding",
            GuiResources.PopupMessageStyle);

        if (ModMenuWidgets.DrawButton(new Rect(popupRect.x + popupWidth / 2 - 50, popupRect.y + popupHeight - 45, 100, 30), "Cancel", GuiResources.ButtonTexture, GuiResources.ButtonStyle))
        {
            _rebindTarget = null;
            return;
        }

        CaptureRebindKey();
    }

    private static void CaptureRebindKey()
    {
        BindingSlot slot = _rebindTarget.Slot(_rebindPrimarySlot);

        foreach (KeyCode key in AllKeyCodes)
        {
            if (key == KeyCode.None
                || (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6)
                || key >= KeyCode.JoystickButton0)
            {
                continue;
            }

            if (!Input.GetKeyDown(key)) continue;

            if (key == KeyCode.Escape)
            {
                if (_rebindTarget.Action == ModAction.Menu)
                {
                    NotificationController.Show("Menu binding unchanged");
                }
                else
                {
                    slot.Clear();
                    NotificationController.Show($"{_rebindTarget.DisplayName} binding cleared");
                }
            }
            else
            {
                slot.SetKey(key);
                NotificationController.Show($"{_rebindTarget.DisplayName} bound to {key}");
            }

            _rebindTarget = null;
            return;
        }

        if (!ReInput.isReady) return;

        ControllerPollingInfo info = ReInput.controllers.polling.PollAllControllersForFirstElementDown();
        if (!info.success || info.controllerType != ControllerType.Joystick) return;

        if (info.elementType == ControllerElementType.Button)
        {
            slot.SetJoystickButton(info.elementIdentifierId, info.elementIdentifierName);
        }
        else
        {
            slot.SetJoystickAxis(info.elementIdentifierId, info.axisPole == Pole.Positive, info.elementIdentifierName);
        }

        NotificationController.Show($"{_rebindTarget.DisplayName} bound to {slot.Label}");
        _rebindTarget = null;
    }

    private static IControls _menuUiControls;
    private static Controls.Mode _menuPreviousControlMode;

    private static bool CategoryUsesUiControlMode(MenuCategory category)
    {
        return category == MenuCategory.Checkpoints || category == MenuCategory.Practice;
    }

    private static void EnsureMenuUiControlMode()
    {
        if (!_showMenu || !CategoryUsesUiControlMode(_currentCategory)) return;

        IControls controls = PlayerContext.Controller?.InputControls;
        if (ReferenceEquals(controls, _menuUiControls)) return;

        ReleaseMenuUiControlMode(restore: true);
        if (controls == null) return;

        _menuUiControls = controls;
        _menuPreviousControlMode = controls.GetControlMode();
        if (_menuPreviousControlMode != Controls.Mode.UI)
        {
            controls.SetControlMode(Controls.Mode.UI);
        }
    }

    private static void ReleaseMenuUiControlMode(bool restore)
    {
        IControls controls = _menuUiControls;
        Controls.Mode previousMode = _menuPreviousControlMode;
        _menuUiControls = null;
        _menuPreviousControlMode = default;
        if (restore && controls != null && controls.GetControlMode() == Controls.Mode.UI)
        {
            controls.SetControlMode(previousMode);
        }
    }
}
