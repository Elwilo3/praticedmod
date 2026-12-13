using BepInEx.Configuration;
using UnityEngine;

namespace PracticeMod.UI;

internal sealed class MenuLayout
{
    private const float MaximumMargin = 20f;
    private const float MaximumPadding = 10f;

    public float MenuX { get; }
    public float CurrentY { get; set; }
    public float Width { get; }
    public float MaxHeight { get; }

    private float Margin => Mathf.Min(MaximumMargin, Width * 0.1f);
    private float Padding => Mathf.Min(MaximumPadding, Width * 0.05f);

    public float RemainingHeight => Mathf.Max(0f, MaxHeight - CurrentY);

    public MenuLayout(float menuX, float startY, float width, float maxHeight = 0f)
    {
        MenuX = menuX;
        CurrentY = startY;
        Width = Mathf.Max(1f, width);
        MaxHeight = maxHeight;
    }

    public void AddSpace(float space) => CurrentY += space;

    public Rect GetRect(float height)
    {
        Rect rect = new Rect(MenuX + Margin, CurrentY, Mathf.Max(1f, Width - (Margin * 2)), height);
        CurrentY += height + Padding;
        return rect;
    }

    public Rect GetElementRect(float height, float extraPadding = 0)
    {
        Rect rect = new Rect(
            MenuX + Margin + Padding,
            CurrentY,
            Mathf.Max(1f, Width - (Margin * 2) - (Padding * 2)),
            height);
        CurrentY += height + Padding + extraPadding;
        return rect;
    }
}

internal static class GuiResources
{
    private static bool _initialized;

    public static Texture2D WindowTexture { get; private set; }
    public static Texture2D HeaderTexture { get; private set; }
    public static Texture2D ButtonTexture { get; private set; }
    public static Texture2D ActiveTabTexture { get; private set; }
    public static Texture2D SelectedTexture { get; private set; }
    public static Texture2D SelectedNeutralTexture { get; private set; }
    public static Texture2D DeleteTexture { get; private set; }
    public static Texture2D ToggleOnTexture { get; private set; }
    public static Texture2D ToggleOffTexture { get; private set; }
    public static Texture2D DisabledToggleOnTexture { get; private set; }
    public static Texture2D DisabledToggleOffTexture { get; private set; }
    public static Texture2D TextFieldTexture { get; private set; }
    public static Texture2D ScrollbarTrackTexture { get; private set; }
    public static Texture2D ScrollbarThumbTexture { get; private set; }
    public static Texture2D ScrollbarThumbHoverTexture { get; private set; }

    public static GUIStyle HeaderStyle { get; private set; }
    public static GUIStyle LabelStyle { get; private set; }
    public static GUIStyle DisabledLabelStyle { get; private set; }
    public static GUIStyle ButtonStyle { get; private set; }
    public static GUIStyle CompactButtonStyle { get; private set; }
    public static GUIStyle TabStyle { get; private set; }
    public static GUIStyle DeleteButtonStyle { get; private set; }
    public static GUIStyle BreadcrumbSeparatorStyle { get; private set; }
    public static GUIStyle ListRowStyle { get; private set; }
    public static GUIStyle TextFieldStyle { get; private set; }
    public static GUIStyle PlaceholderStyle { get; private set; }
    public static GUIStyle TitleStyle { get; private set; }
    public static GUIStyle PopupMessageStyle { get; private set; }
    public static GUIStyle NotificationStyle { get; private set; }

    public static void EnsureInitialized()
    {
        if (_initialized) return;
        // I love hardcoding heehehe
        WindowTexture = Solid(new Color(0.1f, 0.1f, 0.1f, 0.95f));
        Color blue = new Color(0.3f, 0.5f, 0.8f, 1f);
        Color neutral = new Color(0.5f, 0.5f, 0.5f, 1f);
        const float selectionLightening = 0.22f;
        ButtonTexture = Solid(blue);
        ActiveTabTexture = Solid(Color.Lerp(blue, Color.white, selectionLightening));
        TextFieldTexture = Solid(new Color(0.15f, 0.15f, 0.15f, 1f));
        HeaderTexture = Solid(new Color(0.05f, 0.05f, 0.05f, 0.7f));
        SelectedTexture = Solid(Color.Lerp(blue, Color.white, selectionLightening));
        SelectedNeutralTexture = Solid(Color.Lerp(neutral, Color.white, selectionLightening));
        ToggleOnTexture = Solid(new Color(0.3f, 0.7f, 0.4f, 1f));
        ToggleOffTexture = Solid(neutral);
        DisabledToggleOnTexture = Solid(new Color(0.34f, 0.38f, 0.35f, 1f));
        DisabledToggleOffTexture = Solid(new Color(0.3f, 0.3f, 0.3f, 1f));
        DeleteTexture = Solid(new Color(0.8f, 0.2f, 0.2f, 1f));
        ScrollbarTrackTexture = Solid(new Color(0.07f, 0.07f, 0.07f, 0.9f));
        ScrollbarThumbTexture = Solid(new Color(0.3f, 0.5f, 0.8f, 0.9f));
        ScrollbarThumbHoverTexture = Solid(new Color(0.4f, 0.6f, 0.9f, 1f));

        HeaderStyle = TextStyle(14, FontStyle.Bold, TextAnchor.MiddleLeft, new RectOffset(10, 10, 5, 5));
        HeaderStyle.clipping = TextClipping.Clip;
        LabelStyle = TextStyle(12, FontStyle.Normal, TextAnchor.MiddleLeft, new RectOffset(0, 0, 0, 0));
        DisabledLabelStyle = TextStyle(12, FontStyle.Normal, TextAnchor.MiddleLeft, new RectOffset(0, 0, 0, 0), new Color(0.5f, 0.5f, 0.5f));
        ButtonStyle = TextStyle(12, FontStyle.Normal, TextAnchor.MiddleCenter, new RectOffset(10, 10, 5, 5));
        CompactButtonStyle = TextStyle(12, FontStyle.Normal, TextAnchor.MiddleCenter, new RectOffset(2, 2, 0, 0));
        CompactButtonStyle.clipping = TextClipping.Clip;
        TabStyle = TextStyle(12, FontStyle.Normal, TextAnchor.MiddleCenter, new RectOffset(2, 2, 5, 5));
        TabStyle.clipping = TextClipping.Clip;
        DeleteButtonStyle = TextStyle(15, FontStyle.Normal, TextAnchor.MiddleCenter, new RectOffset(0, 0, 0, 0));
        BreadcrumbSeparatorStyle = TextStyle(12, FontStyle.Normal, TextAnchor.MiddleCenter, new RectOffset(0, 0, 0, 0));
        ListRowStyle = TextStyle(12, FontStyle.Normal, TextAnchor.MiddleLeft, new RectOffset(0, 0, 0, 0));
        ListRowStyle.clipping = TextClipping.Clip;
        TextFieldStyle = TextStyle(12, FontStyle.Normal, TextAnchor.MiddleLeft, new RectOffset(8, 8, 4, 4));
        PlaceholderStyle = TextStyle(12, FontStyle.Normal, TextAnchor.MiddleLeft, new RectOffset(8, 8, 4, 4), new Color(0.7f, 0.7f, 0.7f));
        TitleStyle = TextStyle(16, FontStyle.Bold, TextAnchor.UpperCenter, new RectOffset(0, 0, 0, 0));
        PopupMessageStyle = TextStyle(14, FontStyle.Normal, TextAnchor.MiddleCenter, new RectOffset(0, 0, 0, 0));
        PopupMessageStyle.wordWrap = true;
        NotificationStyle = TextStyle(16, FontStyle.Bold, TextAnchor.MiddleCenter, new RectOffset(6, 6, 0, 0));
        NotificationStyle.wordWrap = true;

        _initialized = true;
    }

    private static GUIStyle TextStyle(int fontSize, FontStyle fontStyle, TextAnchor alignment, RectOffset padding, Color? textColor = null)
    {
        return new GUIStyle
        {
            fontSize = fontSize,
            fontStyle = fontStyle,
            alignment = alignment,
            padding = padding,
            normal = { textColor = textColor ?? Color.white },
        };
    }

    private static Texture2D Solid(Color color)
    {
        // HACK: 4x4, no mipmaps. Check D3D12 before making this 1x1 again.
        const int size = 4;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };

        Color32 pixel = color;
        Color32[] pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = pixel;
        }

        texture.SetPixels32(pixels);
        texture.Apply(updateMipmaps: false);
        return texture;
    }
}

internal static class ModMenuWidgets
{
    public const float RowHeight = 30f;

    public const float ButtonHeight = 40f;

    public const float ScrollbarGutter = 16f;
    public const float ToggleButtonWidth = 58f;

    private const float ScrollbarWidth = 12f;
    private const float MinimumScrollbarThumbHeight = 28f;
    private const float MaximumControlInset = 30f;
    private static int _activeScrollbarControlId;
    private static float _scrollbarDragOffset;

    public static void DrawBox(Rect rect, Texture2D texture)
    {
        if (texture != null)
        {
            GUI.DrawTexture(rect, texture);
        }
    }

    public static bool DrawButton(Rect rect, string text, Texture2D texture, GUIStyle textStyle)
    {
        DrawBox(rect, texture);
        return GUI.Button(rect, text, textStyle);
    }

    public static string DrawTextField(Rect rect, string value, Texture2D texture, GUIStyle textStyle)
    {
        DrawBox(rect, texture);
        return GUI.TextField(rect, value, textStyle);
    }

    public static void SectionHeader(MenuLayout layout, string title)
    {
        Rect boxRect = layout.GetRect(RowHeight);
        DrawBox(boxRect, GuiResources.HeaderTexture);
        float inset = Mathf.Min(10f, boxRect.width * 0.1f);
        GUI.Label(
            new Rect(boxRect.x + inset, boxRect.y, Mathf.Max(1f, boxRect.width - inset * 2f), boxRect.height),
            title,
            GuiResources.HeaderStyle);
        layout.AddSpace(5);
    }

    public static bool ActionButton(MenuLayout layout, string text)
    {
        return DrawButton(layout.GetRect(ButtonHeight), text, GuiResources.ButtonTexture, GuiResources.ButtonStyle);
    }

    public static bool ToggleRow(MenuLayout layout, string label, bool value, bool interactive = true)
    {
        if (layout.Width < 160f)
        {
            GUI.Label(
                layout.GetElementRect(38f),
                label,
                interactive ? GuiResources.PopupMessageStyle : GuiResources.DisabledLabelStyle);
            Rect buttonRect = layout.GetElementRect(26f);
            Texture2D buttonTexture = interactive
                ? (value ? GuiResources.ToggleOnTexture : GuiResources.ToggleOffTexture)
                : (value ? GuiResources.DisabledToggleOnTexture : GuiResources.DisabledToggleOffTexture);
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && interactive;
            if (DrawButton(
                buttonRect,
                value ? "On" : "Off",
                buttonTexture,
                GuiResources.ButtonStyle))
            {
                value = !value;
            }
            GUI.enabled = previousEnabled;
            layout.AddSpace(5f);
            return value;
        }

        Rect rowRect = GetControlRow(layout, RowHeight);
        Rect toggleRect = GetToggleRect(rowRect);
        GUIStyle labelStyle = interactive ? GuiResources.LabelStyle : GuiResources.DisabledLabelStyle;
        GUI.Label(
            new Rect(rowRect.x, rowRect.y, Mathf.Max(1f, toggleRect.x - rowRect.x - 5f), rowRect.height),
            label,
            labelStyle);

        Texture2D texture = interactive
            ? (value ? GuiResources.ToggleOnTexture : GuiResources.ToggleOffTexture)
            : (value ? GuiResources.DisabledToggleOnTexture : GuiResources.DisabledToggleOffTexture);
        bool result = value;
        bool wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && interactive;
        if (DrawButton(toggleRect, "", texture, GuiResources.ButtonStyle))
        {
            result = !value;
        }
        GUI.enabled = wasEnabled;

        layout.CurrentY += RowHeight;
        return result;
    }

    public static float LabeledSlider(
        MenuLayout layout,
        string label,
        float value,
        float min,
        float max,
        string format = "F1",
        string suffix = "")
    {
        Rect rowRect = GetControlRow(layout, RowHeight);
        Rect valueRect = GetToggleRect(rowRect);
        float gap = Mathf.Min(10f, rowRect.width * 0.05f);
        float availableBeforeValue = Mathf.Max(1f, valueRect.x - gap - rowRect.x);
        float labelWidth = Mathf.Min(125f, availableBeforeValue * 0.55f);
        GUI.Label(
            new Rect(rowRect.x, rowRect.y, labelWidth, rowRect.height),
            label,
            GuiResources.LabelStyle);
        Rect sliderRect = CenteredSliderRect(
            rowRect,
            rowRect.x + labelWidth,
            Mathf.Max(1f, valueRect.x - gap - (rowRect.x + labelWidth)));
        float result = GUI.HorizontalSlider(sliderRect, value, min, max);
        GUI.Label(
            valueRect,
            result.ToString(format) + suffix,
            GuiResources.ButtonStyle);
        layout.CurrentY += RowHeight + 5f;
        return result;
    }

    public static void ToggleWithSlider(
        MenuLayout layout,
        string label,
        ConfigEntry<bool> enabled,
        ConfigEntry<float> value,
        float min,
        float max,
        string format = "F1",
        bool interactive = true)
    {
        enabled.Value = ToggleWithSlider(
            layout, label, enabled.Value, value, min, max, format, interactive);
    }

    public static bool ToggleWithSlider(
        MenuLayout layout,
        string label,
        bool enabled,
        ConfigEntry<float> value,
        float min,
        float max,
        string format = "F1",
        bool interactive = true)
    {
        const float controlGap = 10f;

        if (layout.Width < 180f)
        {
            GUI.Label(
                layout.GetElementRect(38f),
                label,
                interactive ? GuiResources.PopupMessageStyle : GuiResources.DisabledLabelStyle);
            bool previousEnabled = GUI.enabled;
            if (enabled)
            {
                GUI.enabled = previousEnabled && interactive;
                value.Value = GUI.HorizontalSlider(
                    layout.GetElementRect(24f),
                    value.Value,
                    min,
                    max);
            }

            Texture2D texture = interactive
                ? (enabled ? GuiResources.ToggleOnTexture : GuiResources.ToggleOffTexture)
                : (enabled ? GuiResources.DisabledToggleOnTexture : GuiResources.DisabledToggleOffTexture);
            GUI.enabled = previousEnabled && interactive;
            string text = enabled ? value.Value.ToString(format) : "Off";
            if (DrawButton(
                layout.GetElementRect(26f),
                text,
                texture,
                GuiResources.ButtonStyle))
            {
                enabled = !enabled;
            }
            GUI.enabled = previousEnabled;
            layout.AddSpace(5f);
            return enabled;
        }

        float rowY = layout.CurrentY;
        Rect rowRect = GetControlRow(layout, RowHeight);
        Rect toggleRect = GetToggleRect(rowRect);
        float gap = Mathf.Min(controlGap, rowRect.width * 0.05f);
        float availableBeforeToggle = Mathf.Max(1f, toggleRect.x - gap - rowRect.x);
        float labelWidth = Mathf.Min(125f, availableBeforeToggle * 0.55f);

        GUI.Label(
            new Rect(rowRect.x, rowY, labelWidth, RowHeight),
            label,
            interactive ? GuiResources.LabelStyle : GuiResources.DisabledLabelStyle);

        if (enabled)
        {
            Rect sliderRect = CenteredSliderRect(
                rowRect,
                rowRect.x + labelWidth,
                Mathf.Max(1f, toggleRect.x - gap - (rowRect.x + labelWidth)));
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && interactive;
            value.Value = GUI.HorizontalSlider(sliderRect, value.Value, min, max);
            GUI.enabled = wasEnabled;
        }

        Texture2D toggleTexture = interactive
            ? (enabled ? GuiResources.ToggleOnTexture : GuiResources.ToggleOffTexture)
            : (enabled ? GuiResources.DisabledToggleOnTexture : GuiResources.DisabledToggleOffTexture);
        bool previousGuiEnabled = GUI.enabled;
        GUI.enabled = previousGuiEnabled && interactive;
        string toggleText = enabled ? value.Value.ToString(format) : "";
        if (DrawButton(toggleRect, toggleText, toggleTexture, GuiResources.ButtonStyle))
        {
            enabled = !enabled;
        }
        GUI.enabled = previousGuiEnabled;

        layout.CurrentY += RowHeight + 5f;
        return enabled;
    }

    public static PlayerBallDisplayMode PlayerBallDisplayRow(
        MenuLayout layout,
        string label,
        PlayerBallDisplayMode selected)
    {
        string[] labels = { "Ball", "Both", "Player" };
        if (layout.Width < 180f)
        {
            return (PlayerBallDisplayMode)SegmentedChoiceRow(
                layout,
                label,
                labels,
                (int)selected);
        }

        const float controlGap = 10f;
        Rect rowRect = GetControlRow(layout, RowHeight);
        Rect toggleRect = GetToggleRect(rowRect);
        float gap = Mathf.Min(controlGap, rowRect.width * 0.05f);
        float availableBeforeToggle = Mathf.Max(1f, toggleRect.x - gap - rowRect.x);
        float labelWidth = Mathf.Min(125f, availableBeforeToggle * 0.55f);
        const float segmentGap = 5f;
        float choicesWidth = ToggleButtonWidth * labels.Length
            + segmentGap * (labels.Length - 1);
        if (rowRect.width - labelWidth - gap < choicesWidth)
        {
            return (PlayerBallDisplayMode)SegmentedChoiceRow(
                layout,
                label,
                labels,
                (int)selected);
        }
        GUI.Label(
            new Rect(rowRect.x, rowRect.y, labelWidth, rowRect.height),
            label,
            GuiResources.LabelStyle);

        Rect choices = new Rect(
            rowRect.xMax - choicesWidth,
            rowRect.y + 2f,
            choicesWidth,
            26f);
        selected = (PlayerBallDisplayMode)DrawThreeSegmentButtons(
            choices,
            labels,
            (int)selected);
        layout.CurrentY += RowHeight + 5f;
        return selected;
    }

    public static int SegmentedChoiceRow(
        MenuLayout layout,
        string label,
        string[] labels,
        int selected)
    {
        if (labels == null || labels.Length != 3) return selected;

        float widestButton = 0f;
        for (int index = 0; index < labels.Length; index++)
        {
            widestButton = Mathf.Max(
                widestButton,
                GuiResources.ButtonStyle.CalcSize(new GUIContent(labels[index])).x);
        }

        Rect inlineRow = GetControlRow(layout, RowHeight);
        float desiredLabelWidth = GuiResources.LabelStyle.CalcSize(new GUIContent(label)).x + 8f;
        float labelWidth = Mathf.Min(160f, inlineRow.width * 0.42f);
        float desiredGap = 5f;
        bool drawInline = layout.Width >= 180f
            && desiredLabelWidth <= labelWidth
            && widestButton * labels.Length + desiredGap * (labels.Length - 1)
                <= inlineRow.width - labelWidth;
        if (!drawInline)
        {
            GUI.Label(layout.GetElementRect(26f), label, GuiResources.LabelStyle);
            Rect choices = layout.GetElementRect(RowHeight);
            selected = DrawThreeSegmentButtons(choices, labels, selected);
            layout.AddSpace(5f);
            return selected;
        }

        float rowY = layout.CurrentY;
        Rect rowRect = inlineRow;
        GUI.Label(
            new Rect(rowRect.x, rowY, labelWidth, RowHeight),
            label,
            GuiResources.LabelStyle);

        float buttonsX = rowRect.x + labelWidth;
        selected = DrawThreeSegmentButtons(
            new Rect(buttonsX, rowY, Mathf.Max(1f, rowRect.xMax - buttonsX), RowHeight),
            labels,
            selected);

        layout.CurrentY += RowHeight + 5f;
        return selected;
    }

    private static int DrawThreeSegmentButtons(Rect row, string[] labels, int selected)
    {
        float gap = row.width >= 100f ? 5f : row.width * 0.025f;
        float width = Mathf.Max(1f, (row.width - gap * 2f) / 3f);
        for (int index = 0; index < labels.Length; index++)
        {
            Rect button = new Rect(
                row.x + index * (width + gap),
                row.y,
                width,
                row.height);
            Texture2D texture = selected == index
                ? GuiResources.ToggleOnTexture
                : GuiResources.ToggleOffTexture;
            if (DrawButton(button, labels[index], texture, GuiResources.ButtonStyle))
            {
                selected = index;
            }
        }
        return selected;
    }

    private static Rect CenteredSliderRect(Rect row, float x, float width)
    {
        GUIStyle track = GUI.skin?.horizontalSlider;
        GUIStyle thumb = GUI.skin?.horizontalSliderThumb;
        float trackHeight = SliderStyleHeight(track, width);
        float thumbHeight = SliderStyleHeight(thumb, width);
        float height = Mathf.Max(trackHeight, thumbHeight);
        if (height <= 0f)
        {
            height = 12f;
        }
        return new Rect(x, row.center.y - height * 0.5f, width, height);
    }

    private static float SliderStyleHeight(GUIStyle style, float width)
    {
        if (style == null) return 0f;
        float height = style.fixedHeight > 0f
            ? style.fixedHeight
            : style.CalcHeight(GUIContent.none, width);
        Texture2D background = style.normal.background;
        if (background != null)
        {
            height = Mathf.Max(height, background.height);
        }
        height = Mathf.Max(height, style.padding.vertical);
        return float.IsNaN(height) || float.IsInfinity(height) ? 0f : height;
    }

    public static float StyledScrollContentWidth(Rect viewRect, float contentHeight)
    {
        return Mathf.Max(1f, viewRect.width - (contentHeight > viewRect.height ? ScrollbarGutter : 0f));
    }

    private static Rect GetControlRow(MenuLayout layout, float height)
    {
        float inset = Mathf.Min(MaximumControlInset, layout.Width * 0.15f);
        return new Rect(
            layout.MenuX + inset,
            layout.CurrentY,
            Mathf.Max(1f, layout.Width - inset * 2f),
            height);
    }

    private static Rect GetToggleRect(Rect rowRect)
    {
        float width = Mathf.Min(ToggleButtonWidth, Mathf.Max(1f, rowRect.width * 0.35f));
        return new Rect(rowRect.xMax - width, rowRect.y + 2f, width, 26f);
    }

    public static Vector2 BeginStyledScrollView(Rect viewRect, Vector2 scroll, Rect contentRect)
    {
        return GUI.BeginScrollView(
            viewRect,
            scroll,
            contentRect,
            alwaysShowHorizontal: false,
            alwaysShowVertical: false,
            GUIStyle.none,
            GUIStyle.none);
    }

    public static Vector2 EndStyledScrollView(
        Rect viewRect,
        float contentHeight,
        Vector2 scroll,
        int controlHash)
    {
        GUI.EndScrollView();

        int controlId = GUIUtility.GetControlID(controlHash, FocusType.Passive, viewRect);
        float maximumScroll = Mathf.Max(0f, contentHeight - viewRect.height);
        scroll.x = 0f;
        scroll.y = Mathf.Clamp(scroll.y, 0f, maximumScroll);

        if (maximumScroll <= 0f)
        {
            // Scrollbar went away while we had the mouse.
            if (GUIUtility.hotControl == controlId)
            {
                GUIUtility.hotControl = 0;
            }
            if (_activeScrollbarControlId == controlId)
            {
                _activeScrollbarControlId = 0;
                _scrollbarDragOffset = 0f;
            }
            return scroll;
        }

        Rect trackRect = new Rect(
            viewRect.xMax - ScrollbarWidth,
            viewRect.y,
            ScrollbarWidth,
            viewRect.height);

        float visibleRatio = Mathf.Clamp01(viewRect.height / contentHeight);
        float thumbHeight = Mathf.Min(
            trackRect.height,
            Mathf.Max(MinimumScrollbarThumbHeight, trackRect.height * visibleRatio));
        float thumbTravel = Mathf.Max(1f, trackRect.height - thumbHeight);
        float thumbY = trackRect.y + (scroll.y / maximumScroll) * thumbTravel;
        Rect thumbRect = new Rect(trackRect.x, thumbY, trackRect.width, thumbHeight);

        Event current = Event.current;
        switch (current.GetTypeForControl(controlId))
        {
            case EventType.MouseDown:
                if (current.button == 0 && trackRect.Contains(current.mousePosition))
                {
                    GUIUtility.hotControl = controlId;
                    _activeScrollbarControlId = controlId;
                    _scrollbarDragOffset = thumbRect.Contains(current.mousePosition)
                        ? current.mousePosition.y - thumbRect.y
                        : thumbHeight * 0.5f;
                    SetScrollFromMouse(
                        ref scroll,
                        current.mousePosition.y,
                        trackRect,
                        thumbTravel,
                        maximumScroll);
                    current.Use();
                }
                break;

            case EventType.MouseDrag:
                if (GUIUtility.hotControl == controlId)
                {
                    SetScrollFromMouse(
                        ref scroll,
                        current.mousePosition.y,
                        trackRect,
                        thumbTravel,
                        maximumScroll);
                    current.Use();
                }
                break;

            case EventType.MouseUp:
                if (GUIUtility.hotControl == controlId)
                {
                    GUIUtility.hotControl = 0;
                    _activeScrollbarControlId = 0;
                    _scrollbarDragOffset = 0f;
                    current.Use();
                }
                break;
        }

        thumbRect.y = trackRect.y + (scroll.y / maximumScroll) * thumbTravel;
        bool highlighted = GUIUtility.hotControl == controlId || thumbRect.Contains(current.mousePosition);
        DrawBox(trackRect, GuiResources.ScrollbarTrackTexture);
        DrawBox(
            thumbRect,
            highlighted ? GuiResources.ScrollbarThumbHoverTexture : GuiResources.ScrollbarThumbTexture);
        return scroll;
    }

    public static void ReleaseStyledScrollbar()
    {
        if (_activeScrollbarControlId != 0
            && GUIUtility.hotControl == _activeScrollbarControlId)
        {
            GUIUtility.hotControl = 0;
        }

        _activeScrollbarControlId = 0;
        _scrollbarDragOffset = 0f;
    }

    private static void SetScrollFromMouse(
        ref Vector2 scroll,
        float mouseY,
        Rect trackRect,
        float thumbTravel,
        float maximumScroll)
    {
        float thumbPosition = Mathf.Clamp(
            mouseY - trackRect.y - _scrollbarDragOffset,
            0f,
            thumbTravel);
        scroll.y = (thumbPosition / thumbTravel) * maximumScroll;
    }
}

internal static class NotificationController
{
    private const float DisplaySeconds = 2f;
    private const float Width = 260f;
    private const float Height = 48f;

    private static string _text = "";
    private static float _expiresAtUnscaledTime;

    public static void Show(string text)
    {
        _text = text;
        _expiresAtUnscaledTime = Time.unscaledTime + DisplaySeconds;
    }

    public static void Draw()
    {
        if (Time.unscaledTime >= _expiresAtUnscaledTime) return;

        Rect rect = new Rect((Screen.width - Width) / 2, 20f, Width, Height);
        ModMenuWidgets.DrawBox(rect, GuiResources.WindowTexture);
        if (GuiResources.NotificationStyle != null)
        {
            GUI.Label(rect, _text, GuiResources.NotificationStyle);
        }
    }
}
