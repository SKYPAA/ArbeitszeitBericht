namespace ArbeitszeitBericht.Services
{
    public enum ToastType
    {
        Success,
        Info,
        Warning,
        Error
    }

    /// <summary>
    /// One toast. With an <see cref="Action"/> the card carries a button (<see cref="ActionText"/>), e.g.
    /// "Rückgängig" after a destructive action; the action is dropped when the toast closes or is replaced.
    /// </summary>
    public sealed record ToastRequest(string Message, ToastType Type, int DurationMs, string? ActionText = null, Action? Action = null);

    public static class ToastService
    {
        /// <summary>How long a toast with an action stays: long enough to notice it and reach for the button.</summary>
        public const int ActionDurationMs = 8000;

        public static event Action<ToastRequest>? OnShowToast;

        public static void Show(string message, ToastType type = ToastType.Info, int durationMs = 2800)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            OnShowToast?.Invoke(new ToastRequest(message, type, durationMs));
        }

        /// <summary>A toast with a button; pressing it runs <paramref name="action"/> once and closes the toast.</summary>
        public static void ShowWithAction(string message, ToastType type, string actionText, Action action, int durationMs = ActionDurationMs)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            OnShowToast?.Invoke(new ToastRequest(message, type, durationMs, actionText, action));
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
