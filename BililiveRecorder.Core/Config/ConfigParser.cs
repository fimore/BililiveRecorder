using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Serilog;

#nullable enable
namespace BililiveRecorder.Core.Config
{
    public class ConfigParser
    {
        public const string CONFIG_FILE_NAME = "config.json";
        private static ILogger Logger => Log.ForContext<ConfigParser>();
        private static readonly JsonSerializerSettings settings = new JsonSerializerSettings()
        {
            DefaultValueHandling = DefaultValueHandling.Ignore,
            NullValueHandling = NullValueHandling.Ignore
        };

        public static V3.ConfigV3? LoadFromDirectory(string directory)
        {
            if (!Directory.Exists(directory))
            {
                Logger.Warning("目标文件夹不存在");
                return null;
            }

            var path = Path.Combine(directory, CONFIG_FILE_NAME);

            return LoadFromFile(path);
        }

        public static V3.ConfigV3? LoadFromFile(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    Logger.Information("初始化默认设置，因为配置文件不存在 {Path}", path);
                    return new V3.ConfigV3();
                }

                Logger.Debug("Loading config from {Path}", path);
                var json = File.ReadAllText(path, Encoding.UTF8);
                return LoadJson(json);

            }
            catch (Exception ex)
            {
                Logger.Error(ex, "从文件加载设置时出错");
                return null;
            }
        }

        public static V3.ConfigV3? LoadJson(string json)
        {
            try
            {
                var configBase = JsonConvert.DeserializeObject<ConfigBase>(json);
                switch (configBase)
                {
                    case V1.ConfigV1Wrapper v1:
                        {
                            Logger.Debug("读取到 config v1");
#pragma warning disable CS0612
                            var v1Data = JsonConvert.DeserializeObject<V1.ConfigV1>(v1.Data ?? string.Empty);
#pragma warning restore CS0612
                            if (v1Data is null)
                                return new V3.ConfigV3();

                            var newConfig = ConfigMapper.Map2To3(ConfigMapper.Map1To2(v1Data));
                            return Validate(newConfig);
                        }

#pragma warning disable CS0618 // Type or member is obsolete
                    case V2.ConfigV2 v2:
#pragma warning restore CS0618 // Type or member is obsolete
                        Logger.Debug("读取到 config v2");
                        return Validate(ConfigMapper.Map2To3(v2));

                    case V3.ConfigV3 v3:
                        Logger.Debug("读取到 config v3");
                        return Validate(v3);

                    default:
                        Logger.Error("读取到不支持的设置版本");
                        return null;
                }
            }
            catch (Exception ex)
            {
                // Json.NET exceptions can include the original value (including credentials).
                Logger.Error("解析设置时出错（{ErrorType}）", ex.GetType().Name);
                return null;
            }
        }

        private static V3.ConfigV3 Validate(V3.ConfigV3 config)
        {
            if (RecordingLimits.RecoverInvalidValues(config))
                Logger.Warning("已将无效的时间、弹幕缓冲或分段数值恢复为默认值或继承值");
            return config;
        }

        // Apply the same field changes first to a detached draft, then to the live room only
        // after the write succeeds. Changing AutoRecord on a live room can start a recording.
        public static bool TrySaveRoomChanges(V3.ConfigV3 config, V3.RoomConfig room, Action<V3.RoomConfig> apply)
        {
            lock (config.SaveLock)
            {
                var index = config.Rooms.IndexOf(room);
                if (index < 0)
                    return false;

                V3.RoomConfig draft;
                try
                {
                    // Copy all serialized overrides, including fields not present in the dialog.
                    var json = JsonConvert.SerializeObject(room, settings);
                    draft = JsonConvert.DeserializeObject<V3.RoomConfig>(json)!;
                }
                catch (JsonException ex)
                {
                    Logger.Error("无法创建房间配置草稿（{ErrorType}）", ex.GetType().Name);
                    config.LastSaveSucceeded = false;
                    return false;
                }
                apply(draft);
                config.LastSaveSucceeded = Save(config.WithRoomDraft(index, draft));
                if (config.LastSaveSucceeded)
                    apply(room);
                return config.LastSaveSucceeded;
            }
        }

        public static bool Save(V3.ConfigV3 config)
        {
            var directory = config.Global.WorkDirectory;

            if (config.DisableConfigSave)
            {
                Logger.Debug("Skipping write config because DisableConfigSave is true.");
                return true;
            }

            var json = SaveJson(config);
            if (json is null)
                return false;

            try
            {
                if (!Directory.Exists(directory))
                    return false;

                var filepath = Path.Combine(directory, CONFIG_FILE_NAME);

                if (config.ConfigPathOverride is not null)
                    filepath = config.ConfigPathOverride;

                WriteAllTextWithBackup(filepath, json);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "保存设置时出错（写入文件）");
                return false;
            }
        }

        public static string? SaveJson(V3.ConfigV3 config)
        {
            try
            {
                var json = JsonConvert.SerializeObject(config, Formatting.None, settings);
                return json;
            }
            catch (Exception ex)
            {
                Logger.Error("保存设置时出错（序列化，{ErrorType}）", ex.GetType().Name);
                return null;
            }
        }

        public static void WriteAllTextWithBackup(string path, string contents)
        {
            var tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var tempFile = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough);
            try
            {
                using (tempFile)
                {
                    var data = Encoding.UTF8.GetBytes(contents);
                    tempFile.Write(data, 0, data.Length);
                }

                if (File.Exists(path))
                    File.Replace(tempPath, path, Path.ChangeExtension(path, "backup" + Path.GetExtension(path)));
                else
                    File.Move(tempPath, path);
            }
            catch
            {
                try { File.Delete(tempPath); }
                catch (Exception ex) { Logger.Warning(ex, "无法清理临时设置文件"); }
                throw;
            }
        }
    }
}
