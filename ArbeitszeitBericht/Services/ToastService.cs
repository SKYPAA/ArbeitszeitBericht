namespace ArbeitszeitBericht.Services
{
    public enum ToastType
    {
        Success,
        Info,
        Warning,
        Error
    }

    public static class ToastService
    {
        public static event Action<string, ToastType, int>? OnShowToast;

        public static void Show(string message, ToastType type = ToastType.Info, int durationMs = 2800)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            OnShowToast?.Invoke(message, type, durationMs);
        }

        public static void Success(string message, int durationMs = 2800)
        {
            Show(message, ToastType.Success, durationMs);
        }

        public static void Info(string message, int durationMs = 2800)
        {
            Show(message, ToastType.Info, durationMs);
        }

        public static void Warning(string message, int durationMs = 2800)
        {
            Show(message, ToastType.Warning, durationMs);
        }

        public static void Error(string message, int durationMs = 2800)
        {
            Show(message, ToastType.Error, durationMs);
        }
    }
}
