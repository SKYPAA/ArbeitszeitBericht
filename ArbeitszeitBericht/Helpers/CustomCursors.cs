using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Serilog;

namespace ArbeitszeitBericht.Helpers
{
    public static class CustomCursors
    {
        public static Cursor Grab { get; }
        public static Cursor Grabbing { get; }

        static CustomCursors()
        {
            Grab = LoadCursor("grab.cur") ?? Cursors.Hand;
            Grabbing = LoadCursor("grabbing.cur") ?? Cursors.Hand;
        }

        private static Cursor? LoadCursor(string filename)
        {
            // 1. Try Pack URI from WPF Embedded Resource
            try
            {
                var uri = new Uri($"pack://application:,,,/Resources/{filename}", UriKind.Absolute);
                var streamInfo = Application.GetResourceStream(uri);
                if (streamInfo?.Stream != null)
                {
                    return new Cursor(streamInfo.Stream);
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Resource cursor '{filename}' konnte nicht aus Pack-URI geladen werden: {ex.Message}");
            }

            // 2. Try direct file load from current directory / Resources directory fallback
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", filename);
                if (File.Exists(path))
                {
                    return new Cursor(path);
                }

                path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, filename);
                if (File.Exists(path))
                {
                    return new Cursor(path);
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Cursor-Datei '{filename}' konnte nicht vom Dateisystem geladen werden: {ex.Message}");
            }

            return null;
        }
    }
}
