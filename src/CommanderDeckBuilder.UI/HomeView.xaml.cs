using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The Home page: the deck library.
public partial class HomeView : UserControl
{
    private Point? _dragStart;

    /// \brief Initializes the view; its data context is the HomeViewModel.
    public HomeView()
    {
        InitializeComponent();
    }

    private HomeViewModel Home => (HomeViewModel)DataContext;

    /// \brief Remembers where a possible drag of a deck row starts.
    private void DeckRow_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) => _dragStart = e.GetPosition(this);

    /// \brief Dragging a deck row far enough starts a drag-and-drop of the deck (a plain click still opens it).
    private void DeckRow_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragStart is not { } start)
        {
            return;
        }

        var moved = e.GetPosition(this) - start;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        _dragStart = null;
        if (((FrameworkElement)sender).DataContext is DeckListItem deck)
        {
            DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(typeof(DeckListItem), deck), DragDropEffects.Move);
        }
    }

    /// \brief A folder row or breadcrumb step accepts a deck from another folder, and lights up while it is over it.
    private void Folder_DragOver(object sender, DragEventArgs e)
    {
        var accepts = Home.CanDropDeck(DeckOf(e), FolderOf(sender));
        e.Effects = accepts ? DragDropEffects.Move : DragDropEffects.None;
        ((Control)sender).Opacity = accepts ? 0.6 : 1;
        e.Handled = true;
    }

    private void Folder_DragLeave(object sender, DragEventArgs e) => ((Control)sender).Opacity = 1;

    /// \brief Dropping a deck on a folder moves it there.
    private async void Folder_Drop(object sender, DragEventArgs e)
    {
        ((Control)sender).Opacity = 1;
        e.Handled = true;
        await Home.DropDeckAsync(DeckOf(e), FolderOf(sender));
    }

    private static DeckListItem? DeckOf(DragEventArgs e) => e.Data.GetData(typeof(DeckListItem)) as DeckListItem;

    private static FolderListItem? FolderOf(object sender) => ((FrameworkElement)sender).DataContext as FolderListItem;
}
