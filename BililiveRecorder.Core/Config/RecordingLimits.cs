using BililiveRecorder.Core.Config.V3;

namespace BililiveRecorder.Core.Config
{
    public static class RecordingLimits
    {
        // Timer, HttpClient.Timeout and Task.Delay take at most Int32.MaxValue milliseconds.
        public const uint MaxMilliseconds = int.MaxValue;
        public const uint MaxSeconds = MaxMilliseconds / 1000;

        public static bool IsPositiveInteger(double value, double maximum) =>
            value >= 1 && value <= maximum && value == System.Math.Truncate(value);

        // Clear only invalid overrides. Global fields fall back to defaults; room fields
        // inherit the global value when the recorder attaches them to their parent.
        internal static bool RecoverInvalidValues(ConfigV3 config)
        {
            var global = config.Global;
            var recovered = false;
            void Check(uint value, uint maximum, System.Action reset)
            {
                if (value > 0 && value <= maximum)
                    return;
                reset();
                recovered = true;
            }

            Check(global.TimingCheckInterval, MaxSeconds, () => global.HasTimingCheckInterval = false);
            Check(global.TimingStreamRetryNoQn, MaxSeconds, () => global.HasTimingStreamRetryNoQn = false);
            Check(global.TimingApiTimeout, MaxMilliseconds, () => global.HasTimingApiTimeout = false);
            Check(global.TimingStreamConnect, MaxMilliseconds, () => global.HasTimingStreamConnect = false);
            Check(global.TimingStreamRetry, MaxMilliseconds, () => global.HasTimingStreamRetry = false);
            Check(global.TimingDanmakuRetry, MaxMilliseconds, () => global.HasTimingDanmakuRetry = false);
            Check(global.TimingWatchdogTimeout, MaxMilliseconds, () => global.HasTimingWatchdogTimeout = false);
            Check(global.RecordDanmakuFlushInterval, int.MaxValue, () => global.HasRecordDanmakuFlushInterval = false);
            Check(global.CuttingNumber, uint.MaxValue, () => global.HasCuttingNumber = false);
            foreach (var room in config.Rooms)
            {
                if (room is not null && room.HasCuttingNumber && room.CuttingNumber == 0)
                {
                    room.HasCuttingNumber = false;
                    recovered = true;
                }
            }
            return recovered;
        }
    }
}
