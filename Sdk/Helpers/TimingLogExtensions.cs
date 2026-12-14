namespace Skyline.DataMiner.Sdk.Helpers
{
    using System;
    using System.Diagnostics;

    using Skyline.DataMiner.CICD.Loggers;

    internal static class TimingLogExtensions
    {
        /// <summary>
        /// Reports how long a packaging step took. Only visible when debug logging is enabled (SkylineDataMinerSdkDebug=true).
        /// </summary>
        public static void ReportTiming(this ILogCollector logger, string step, Stopwatch stopwatch, string details = null)
        {
            logger?.ReportDebug($"Timing|{step} took {stopwatch.ElapsedMilliseconds} ms" + (details == null ? String.Empty : $" ({details})"));
        }
    }
}
