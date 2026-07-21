using BililiveRecorder.Core.Config;
using BililiveRecorder.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BililiveRecorder.WinUI.Controls;

public sealed partial class RoomSettingsDialog : ContentDialog
{
    private readonly RoomItemViewModel room;

    public RoomSettingsDialog(RoomItemViewModel room)
    {
        this.room = room;
        InitializeComponent();
        Title = $"{room.Name} · 单房设置";

        var config = room.Room.RoomConfig;
        AutoRecordToggle.IsOn = config.AutoRecord;
        RecordModeComboBox.SelectedIndex = (int)config.RecordMode;
        RecordingQualityTextBox.Text = config.HasRecordingQuality ? config.RecordingQuality ?? string.Empty : string.Empty;
        CuttingModeComboBox.SelectedIndex = (int)config.CuttingMode;
        CuttingNumberBox.Value = config.CuttingNumber;
        CuttingByTitleToggle.IsOn = config.CuttingByTitle;
        RecordDanmakuToggle.IsOn = config.RecordDanmaku;
        RecordDanmakuRawToggle.IsOn = config.RecordDanmakuRaw;
        SaveStreamCoverToggle.IsOn = config.SaveStreamCover;
    }

    private void ContentDialog_Opened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        UpdateScrollViewportHeight();
        if (XamlRoot is not null)
            XamlRoot.Changed += XamlRoot_Changed;
    }

    private void ContentDialog_Closed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        if (XamlRoot is not null)
            XamlRoot.Changed -= XamlRoot_Changed;
    }

    private void XamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args) => UpdateScrollViewportHeight();

    private void UpdateScrollViewportHeight()
    {
        if (XamlRoot is null)
            return;

        // Reserve room for the title, command bar, dialog padding and visible
        // space above and below the surface so WinUI does not enter its
        // edge-to-edge FullDialogSizing state at high display scaling.
        SettingsScrollViewer.MaxHeight = Math.Clamp(XamlRoot.Size.Height - 240d, 160d, 560d);
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var config = this.room.Room.RoomConfig;
        config.AutoRecord = AutoRecordToggle.IsOn;
        config.RecordMode = (RecordMode)Math.Clamp(RecordModeComboBox.SelectedIndex, 0, 1);

        var quality = RecordingQualityTextBox.Text.Trim();
        config.HasRecordingQuality = quality.Length > 0;
        if (quality.Length > 0)
            config.RecordingQuality = quality;

        config.CuttingMode = (CuttingMode)Math.Clamp(CuttingModeComboBox.SelectedIndex, 0, 2);
        config.CuttingNumber = double.IsNaN(CuttingNumberBox.Value)
            ? 0u
            : (uint)Math.Clamp(CuttingNumberBox.Value, 0d, uint.MaxValue);
        config.CuttingByTitle = CuttingByTitleToggle.IsOn;
        config.RecordDanmaku = RecordDanmakuToggle.IsOn;
        config.RecordDanmakuRaw = RecordDanmakuRawToggle.IsOn;
        config.SaveStreamCover = SaveStreamCoverToggle.IsOn;
        this.room.SaveConfig();
    }
}
