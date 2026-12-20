using BililiveRecorder.Core.Config;
using BililiveRecorder.Core.Config.V3;
using BililiveRecorder.Core.Templating;
using BililiveRecorder.WinUI.Controls;
using BililiveRecorder.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Newtonsoft.Json.Linq;

namespace BililiveRecorder.WinUI.Pages;

public sealed partial class SettingsPage : Page
{
    private bool isSynchronizing;

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += SettingsPage_Loaded;
    }

    private RecorderSession Session => App.Current.Services.Session;

    private void SettingsPage_Loaded(object sender, RoutedEventArgs e)
    {
        DataContext = Session;
        UnavailableInfoBar.IsOpen = Session.GlobalConfig is null;
        IsEnabled = Session.GlobalConfig is not null;
        SyncSelections();
    }

    private void SyncSelections()
    {
        if (Session.GlobalConfig is null)
            return;

        isSynchronizing = true;
        RecordModeBox.SelectedIndex = Session.GlobalConfig.RecordMode == RecordMode.RawData ? 1 : 0;
        CuttingModeBox.SelectedIndex = (int)Session.GlobalConfig.CuttingMode;
        isSynchronizing = false;
    }

    private void RecordModeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!isSynchronizing && Session.GlobalConfig is not null && RecordModeBox.SelectedItem is ComboBoxItem item)
            Session.GlobalConfig.RecordMode = item.Tag as string == "RawData" ? RecordMode.RawData : RecordMode.Standard;
    }

    private void CuttingModeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!isSynchronizing && Session.GlobalConfig is not null && CuttingModeBox.SelectedItem is ComboBoxItem item
            && Enum.TryParse<CuttingMode>(item.Tag as string, out var mode))
            Session.GlobalConfig.CuttingMode = mode;
    }

#pragma warning disable VSTHRD100 // Event handlers are required to be async void.
    private async void TestFileNameTemplateButton_Click(object sender, RoutedEventArgs e)
#pragma warning restore VSTHRD100
    {
        if (Session.GlobalConfig is null)
            return;

        TestFileNameTemplateButton.IsEnabled = false;
        FileNameTestInfoBar.IsOpen = false;

        try
        {
            var previewConfig = new GlobalConfig
            {
                WorkDirectory = Session.WorkDirectory,
                FileNameRecordTemplate = FileNameTemplateTextBox.Text,
            };
            var context = CreateFileNameTestContext(out var contextDescription);
            var output = await Task.Run(() => new FileNameGenerator(previewConfig, null).CreateFilePath(context));

            FileNameTestOutputTextBox.Text = output.RelativePath;
            switch (output.Status)
            {
                case FileNameTemplateStatus.Success:
                    FileNameTestInfoBar.Severity = InfoBarSeverity.Success;
                    FileNameTestInfoBar.Title = "模板有效";
                    FileNameTestInfoBar.Message = $"已使用{contextDescription}生成预览；没有创建实际文件。";
                    break;
                case FileNameTemplateStatus.TemplateError:
                    FileNameTestInfoBar.Severity = InfoBarSeverity.Error;
                    FileNameTestInfoBar.Title = "模板格式有误";
                    FileNameTestInfoBar.Message = $"{output.ErrorMessage}；下方显示回退到默认模板后的文件名。";
                    break;
                case FileNameTemplateStatus.OutOfRange:
                    FileNameTestInfoBar.Severity = InfoBarSeverity.Warning;
                    FileNameTestInfoBar.Title = "输出位置超出工作目录";
                    FileNameTestInfoBar.Message = $"{output.ErrorMessage}；下方显示实际采用的回退文件名。";
                    break;
                case FileNameTemplateStatus.FileConflict:
                    FileNameTestInfoBar.Severity = InfoBarSeverity.Warning;
                    FileNameTestInfoBar.Title = "文件名已存在";
                    FileNameTestInfoBar.Message = $"{output.ErrorMessage}；下方显示实际采用的回退文件名。";
                    break;
            }

            FileNameTestInfoBar.IsOpen = true;
        }
        catch (Exception ex)
        {
            App.Current.Services.Logger.Error(ex, "Testing the recording file name template failed");
            FileNameTestInfoBar.Severity = InfoBarSeverity.Error;
            FileNameTestInfoBar.Title = "无法测试模板";
            FileNameTestInfoBar.Message = ex.Message;
            FileNameTestOutputTextBox.Text = string.Empty;
            FileNameTestInfoBar.IsOpen = true;
        }
        finally
        {
            TestFileNameTemplateButton.IsEnabled = Session.GlobalConfig is not null;
        }
    }

    private FileNameTemplateContext CreateFileNameTestContext(out string contextDescription)
    {
        var room = Session.Recorder?.Rooms.FirstOrDefault();
        if (room is null)
        {
            contextDescription = "示例房间数据";
            return CreateFileNameTestContext(
                roomId: 23058,
                shortId: 3,
                uid: 11153765,
                name: "3号直播间",
                title: "mikufans音悦台",
                areaParent: "电台",
                areaChild: "唱见电台",
                json: null);
        }

        contextDescription = $"房间 {room.RoomConfig.RoomId}（{room.Name}）的数据";
        return CreateFileNameTestContext(
            room.RoomConfig.RoomId,
            room.ShortId,
            room.Uid,
            room.Name,
            room.Title,
            room.AreaNameParent,
            room.AreaNameChild,
            room.RawBilibiliApiJsonData);
    }

    private static FileNameTemplateContext CreateFileNameTestContext(
        int roomId,
        int shortId,
        long uid,
        string name,
        string title,
        string areaParent,
        string areaChild,
        JObject? json)
    {
        json ??= JObject.FromObject(new
        {
            room_info = new
            {
                uid,
                room_id = roomId,
                short_id = shortId,
                title,
                area_name = areaChild,
                parent_area_name = areaParent,
            },
            anchor_info = new { base_info = new { uname = name } },
        });

        return new FileNameTemplateContext
        {
            RoomId = roomId,
            ShortId = shortId,
            Uid = uid,
            Name = SanitizeFileNameToken(name),
            Title = SanitizeFileNameToken(title),
            AreaParent = SanitizeFileNameToken(areaParent),
            AreaChild = SanitizeFileNameToken(areaChild),
            PartIndex = 1,
            Qn = 10000,
            Json = json,
        };
    }

    private static string SanitizeFileNameToken(string value)
    {
        foreach (var character in Path.GetInvalidFileNameChars())
            value = value.Replace(character, '_');
        return value;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!CuttingNumberBox.ValidatePositiveInteger())
        {
            SaveHintText.Text = "未保存，请检查分段数值。";
            return;
        }
        Session.Save();
        SaveHintText.Text = Session.StatusMessage;
    }
}
