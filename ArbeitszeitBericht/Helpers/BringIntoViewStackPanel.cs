using System.Windows.Controls;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>
    /// Plain ItemsControl has no ScrollIntoView (that only exists on Selector-derived
    /// controls like ListBox), and VirtualizingStackPanel's own BringIndexIntoView is
    /// protected, so there is no public, non-reflection way to force a virtualized row's
    /// container to be realized before looking it up in the visual tree. This subclass just
    /// republishes that protected method as public so TextEditorControl can call it directly
    /// (see TimelineItemsControl's ItemsPanel in TextEditorControl.xaml).
    /// </summary>
    public class BringIntoViewStackPanel : VirtualizingStackPanel
    {
        public void BringIndexIntoViewPublic(int index)
        {
            BringIndexIntoView(index);
        }
    }
}
