using System;
using System.Diagnostics;
using Serilog;

namespace ArbeitszeitBericht.Helpers
{
    public static class TfsLinkHelper
    {
        public const string BaseUrl = "https://support.ngroup.info/Root/Teams/_workitems?id=";

        public static void OpenTfsUrl(int? tfsId)
        {
            if (!tfsId.HasValue || tfsId.Value <= 0)
            {
                return;
            }

            string pattern = Properties.Settings.Default.TfsUrlPattern;
            if (string.IsNullOrWhiteSpace(pattern))
            {
                pattern = "https://support.ngroup.info/Root/Teams/_workitems?id={id}";
            }

            string url = pattern.Contains("{id}") ? pattern.Replace("{id}", tfsId.Value.ToString()) : $"{pattern}{tfsId.Value}";
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
                Log.Information("TFS Workitem im Browser geöffnet: {Url}", url);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Fehler beim Öffnen des TFS-Links: {Url}", url);
            }
        }
    }
}
