using ArbeitszeitBericht.Globals;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using System;
using System.IO;
using System.Diagnostics;

namespace ArbeitszeitBericht.Services
{
  public class LoggingService
  {
    private static readonly string logDirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                                                   Path.Combine(Const.ApplicationName, "logs"));
    private static readonly string logFilePath = Path.Combine(logDirectoryPath, $"log.txt");

    public static string GetCurrentLogPath()
    {
      return logFilePath;
    }

    public static void InitializeLogger(Action<string, LogEventLevel, string>? writeToControl = null)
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
  public class ControlSink(Action<string, LogEventLevel, string> writeAction) : ILogEventSink
  {
    private readonly Action<string, LogEventLevel, string> writeAction = writeAction;

    public void Emit(LogEvent logEvent)
    {
      var timestamp = DateTime.Now.ToString("HH:mm:ss");
      var level = logEvent.Level;
      var message = logEvent.RenderMessage();

      this.writeAction?.Invoke(timestamp, level, message);
    }
  }
}
