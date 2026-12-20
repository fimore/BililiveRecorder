using BililiveRecorder.Core.Config;
using BililiveRecorder.Core.Config.V3;

namespace BililiveRecorder.WinUI.ViewModels;

internal sealed record RoomSettingsEdit(
    bool AutoRecord, RecordMode RecordMode, string Quality, CuttingMode CuttingMode,
    double CuttingNumber, bool CuttingByTitle, bool RecordDanmaku, bool RecordDanmakuRaw, bool SaveStreamCover)
{
    public static RoomSettingsEdit FromRoom(RoomConfig room) => new(
        room.AutoRecord, room.RecordMode, room.HasRecordingQuality ? room.RecordingQuality ?? string.Empty : string.Empty,
        room.CuttingMode, room.CuttingNumber, room.CuttingByTitle, room.RecordDanmaku, room.RecordDanmakuRaw, room.SaveStreamCover);

    public static RoomSettingsEdit FromGlobal(GlobalConfig global, bool autoRecord) => new(
        autoRecord, global.RecordMode, string.Empty, global.CuttingMode, global.CuttingNumber, global.CuttingByTitle,
        global.RecordDanmaku, global.RecordDanmakuRaw, global.SaveStreamCover);

    public bool HasValidCuttingNumber => RecordingLimits.IsPositiveInteger(CuttingNumber, uint.MaxValue);

    public bool TrySave(ConfigV3 config, RoomConfig room, RoomSettingsEdit baseline, bool reset) =>
        HasValidCuttingNumber && ConfigParser.TrySaveRoomChanges(config, room, target => Apply(target, baseline, reset));

    private void Apply(RoomConfig room, RoomSettingsEdit baseline, bool reset)
    {
        if (RecordMode != baseline.RecordMode) room.RecordMode = RecordMode;
        else if (reset) room.HasRecordMode = false;
        if (Quality != baseline.Quality || reset)
        {
            if (string.IsNullOrWhiteSpace(Quality)) room.HasRecordingQuality = false;
            else room.RecordingQuality = Quality.Trim();
        }
        if (CuttingMode != baseline.CuttingMode) room.CuttingMode = CuttingMode;
        else if (reset) room.HasCuttingMode = false;
        if (CuttingNumber != baseline.CuttingNumber) room.CuttingNumber = (uint)CuttingNumber;
        else if (reset) room.HasCuttingNumber = false;
        if (CuttingByTitle != baseline.CuttingByTitle) room.CuttingByTitle = CuttingByTitle;
        else if (reset) room.HasCuttingByTitle = false;
        if (RecordDanmaku != baseline.RecordDanmaku) room.RecordDanmaku = RecordDanmaku;
        else if (reset) room.HasRecordDanmaku = false;
        if (RecordDanmakuRaw != baseline.RecordDanmakuRaw) room.RecordDanmakuRaw = RecordDanmakuRaw;
        else if (reset) room.HasRecordDanmakuRaw = false;
        if (SaveStreamCover != baseline.SaveStreamCover) room.SaveStreamCover = SaveStreamCover;
        else if (reset) room.HasSaveStreamCover = false;
        if (AutoRecord != room.AutoRecord) room.AutoRecord = AutoRecord;
    }
}
