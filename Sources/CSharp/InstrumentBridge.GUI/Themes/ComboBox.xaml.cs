using System.Windows;

namespace InstrumentBridge.GUI.Themes
{
    public partial class ComboBoxTheme : ResourceDictionary
    {
        // The drop-down scrolls only by the user (wheel / scroll bar): an item never brings itself
        // into view, a half shown item hovered at the top / bottom edge scrolled the list on its own
        private void ComboItem_RequestBringIntoView(object sender, RequestBringIntoViewEventArgs e)
        {
            e.Handled = true;
        }
    }
}
