using Serilog;
using Serilog.Core;
using Serilog.Events;
using System.Diagnostics;

namespace ArbeitszeitBericht.Services
{
  public class LoggingService
  {
    private static readonly string logDirectoryPath = Path.Combine(AppContext.BaseDirectory, "Logs");
    private static readonly string logFilePath = Path.Combine(logDirectoryPath, $"log.txt");

    public static string GetCurrentLogPath()
    {
      return logFilePath;
    }

    public static void InitializeLogger(Action<string>? writeToControl = null)
    {
      Directory.CreateDirectory(logDirectoryPath);
      LoggerConfiguration loggerConfig;

      if (Debugger.IsAttached)
      {
        loggerConfig = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(logFilePath,
                          rollingInterval: RollingInterval.Day,
                          outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}");
      }
      else
      {
        loggerConfig = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(logFilePath,
                          rollingInterval: RollingInterval.Day,
                          outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {Message:lj}{NewLine}{Exception}");
      }

      if (writeToControl != null)
      {
        loggerConfig = loggerConfig.WriteTo.Sink(new ControlSink(writeToControl));
      }

      Log.Logger = loggerConfig.CreateLogger();
    }
  }

  /// <summary>
  /// Sink that passes on the logged events into a WinForms control. Pass one into the constructor during initialization of the logger,
  /// and it will mirror the log events to the control (such as a textbox).
  /// </summary>
  public class ControlSink(Action<string> writeAction) : ILogEventSink
  {
    public void Emit(LogEvent logEvent)
    {
      var message = $"{DateTime.Now:HH:mm:ss} [{logEvent.Level}] {logEvent.RenderMessage()}{Environment.NewLine}";
      writeAction?.Invoke(message);
    }
  }
}
