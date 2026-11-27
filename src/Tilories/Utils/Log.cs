using System;
using System.IO;

namespace Tilories.Utils
{
    public static class Log
    {
        private const string LogFileName = "Tilories.error.log";
        private const int LogFileSize = 1024 * 1024 * 10;
        private static string _logFile = LogFileName;

        public static void Append(string message)
        {
            File.AppendAllText(_logFile, $"[{DateTime.Now}]Error: {message}\n");

            var file = new FileInfo(_logFile);
            if (file.Length > LogFileSize)
            {
                try
                {
                    file.MoveTo($"{_logFile}-{DateTime.Now:yyyyMMdd}");
                }
                catch (Exception)
                {
                    // ignored
                }
            }
        }

        public static void Debug(string message)
        {
            try
            {
                File.AppendAllText(_logFile, $"[{DateTime.Now}]Debug: {message}\n");
            }
            catch (Exception)
            {
                // ignored
            }
        }

        public static void SetLogPath(string logPath)
        {
            _logFile = Path.Combine(logPath, LogFileName);
        }
    }
}
