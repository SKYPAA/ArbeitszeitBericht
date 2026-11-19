using ArbeitszeitBericht.Views;

namespace ArbeitszeitBericht.Tests;

/// <summary>An <see cref="IEdgeTrackerHost"/> without a database or editor, for constructing the tracker window in tests.</summary>
internal sealed class NoEdgeTrackerHost : IEdgeTrackerHost
{
    public string DatabasePath => string.Empty;
    public TextEditorControl? FindEditor(DateTime date) => null;
    public void OpenEditorFromTracker(DateTime date) { }
    public void OnTrackerSavedDay(DateTime date) { }
}
