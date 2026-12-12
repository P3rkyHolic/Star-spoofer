using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Threading;

namespace SteamCleaner.Services
{
    public enum LogLevel
    {
        Info,
        Deleted,
        Error,
        Warning
    }

    public class Logger
    {
        private readonly StringBuilder _logBuffer = new StringBuilder();
        private readonly string _logFilePath;
        private readonly Dispatcher _dispatcher;

        public event Action<string, LogLevel> OnLogMessage;

        public Logger()
        {
            _dispatcher = Dispatcher.CurrentDispatcher;
            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            _logFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"CleanLog_{timestamp}.txt");
        }

        public void Log(string message, LogLevel level = LogLevel.Info)
        {
            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            string prefix = level switch
            {
                LogLevel.Info => "[INFO]",
                LogLevel.Deleted => "[DELETED]",
                LogLevel.Error => "[ERROR]",
                LogLevel.Warning => "[WARNING]",
                _ => "[INFO]"
            };

            string fullMessage = $"[{timestamp}] {prefix} {message}";

            _logBuffer.AppendLine(fullMessage);

            _dispatcher.BeginInvoke(() =>
            {
                OnLogMessage?.Invoke(fullMessage, level);
            });

            Task.Run(() => WriteToFile(fullMessage));
        }

        public void LogInfo(string message) => Log(message, LogLevel.Info);
        public void LogDeleted(string message) => Log(message, LogLevel.Deleted);
        public void LogError(string message) => Log(message, LogLevel.Error);
        public void LogWarning(string message) => Log(message, LogLevel.Warning);

        public void LogException(Exception ex, string context = "")
        {
            string message = string.IsNullOrEmpty(context)
                ? $"Exception: {ex.Message}"
                : $"{context} - Exception: {ex.Message}";
            LogError(message);
        }

        private void WriteToFile(string message)
        {
            try
            {
                File.AppendAllText(_logFilePath, message + Environment.NewLine);
            }
            catch { }
        }

        public string GetLogFilePath() => _logFilePath;

        public static Brush GetLogColor(LogLevel level)
        {
            return level switch
            {
                LogLevel.Info => Brushes.White,
                LogLevel.Deleted => Brushes.LightGreen,
                LogLevel.Error => Brushes.Red,
                LogLevel.Warning => Brushes.Yellow,
                _ => Brushes.White
            };
        }
    }
}
