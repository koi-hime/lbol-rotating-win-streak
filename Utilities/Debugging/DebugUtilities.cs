namespace EmotionalSurge.Utilities.Debugging
{
    public sealed partial class DebugUtilities
    {

        /// <summary>
        /// Do Logging if `EnableDevLogging` is on.<br/>
        /// Uses `BepInEx.Logging.LogLevel.Info` by default
        /// </summary>
        /// <param name="message">log message</param>
        /// <param name="level">log level</param>
        public static void DoLog(string message, BepInEx.Logging.LogLevel level = BepInEx.Logging.LogLevel.Info)
        {
            if (EnableDevLogging.Value)
            {
                log.Log(level, message);
            }
        }
    }
}
