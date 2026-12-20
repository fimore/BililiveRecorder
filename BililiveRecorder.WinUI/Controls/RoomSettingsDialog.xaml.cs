using BililiveRecorder.Core.Config;
using BililiveRecorder.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BililiveRecorder.WinUI.Controls;

public sealed partial class RoomSettingsDialog : ContentDialog
{
    private readonly RoomItemViewModel room;
    private RoomSettingsEdit baseline;
    private bool reset;

    public RoomSettingsDialog(RoomItemViewModel room)
    {
        this.room = room;
        InitializeComponent();
        Title = $"{room.Name} · 单房设置";

        this.baseline = RoomSettingsEdit.FromRoom(room.Room.RoomConfig);
        ShowValues();
    }

    private void RestoreDefaults_Click(object sender, RoutedEventArgs e)
    {
        this.reset = true;
        this.baseline = RoomSettingsEdit.FromGlobal(this.room.Config.Global, AutoRecordToggle.IsOn);
        ShowValues();
    }

    private void ShowValues()
    {
        SaveErrorBar.IsOpen = false;
        AutoRecordToggle.IsOn = this.baseline.AutoRecord;
        RecordModeComboBox.SelectedIndex = (int)this.baseline.RecordMode;
        RecordingQualityTextBox.Text = this.baseline.Quality;
        CuttingModeComboBox.SelectedIndex = (int)this.baseline.CuttingMode;
        CuttingNumberBox.Value = this.baseline.CuttingNumber;
        CuttingByTitleToggle.IsOn = this.baseline.CuttingByTitle;
        RecordDanmakuToggle.IsOn = this.baseline.RecordDanmaku;
        RecordDanmakuRawToggle.IsOn = this.baseline.RecordDanmakuRaw;
        SaveStreamCoverToggle.IsOn = this.baseline.SaveStreamCover;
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
        var edit = new RoomSettingsEdit(AutoRecordToggle.IsOn, (RecordMode)RecordModeComboBox.SelectedIndex,
            RecordingQualityTextBox.Text, (CuttingMode)CuttingModeComboBox.SelectedIndex, CuttingNumberBox.Value,
            CuttingByTitleToggle.IsOn, RecordDanmakuToggle.IsOn, RecordDanmakuRawToggle.IsOn, SaveStreamCoverToggle.IsOn);
        if (edit.TrySave(this.room.Config, this.room.Room.RoomConfig, this.baseline, this.reset))
            return;

        args.Cancel = true;
        SaveErrorBar.Message = edit.HasValidCuttingNumber ? Services.RecorderSession.SaveError : "分段数值必须是正整数。";
        SaveErrorBar.IsOpen = true;
        SettingsScrollViewer.ChangeView(null, 0, null);
    }
}
