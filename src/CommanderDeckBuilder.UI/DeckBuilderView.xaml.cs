using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief The deck builder page (header, search, preview, zones).
public partial class DeckBuilderView : UserControl
{
    private Point? _dragStart;

    /// \brief Initializes the view; its data context is the MainWindowViewModel (builder).
    public DeckBuilderView()
    {
        InitializeComponent();
    }

    private MainWindowViewModel Builder => (MainWindowViewModel)DataContext;

    /// \brief Forwards hovering a search result to the preview panel (WPF has no command for MouseEnter).
    private void SearchResult_MouseEnter(object sender, MouseEventArgs e) =>
        Builder.Preview.ShowSearchResultCommand.Execute(((FrameworkElement)sender).DataContext);

    /// \brief Forwards hovering a deck entry to the builder (the preview, unless Add Tag is open).
    private void DeckEntry_MouseEnter(object sender, MouseEventArgs e) =>
        Builder.HoverEntryCommand.Execute(((FrameworkElement)sender).DataContext);

    /// \brief Remembers where a possible drag of a card row starts.
    private void DeckEntry_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) => _dragStart = e.GetPosition(this);

    /// \brief With tag grouping on, dragging a card row far enough starts a drag-and-drop of its entry.
    private void DeckEntry_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragStart is not { } start || !Builder.Zones.TagsEnabled)
        {
            return;
        }

        var moved = e.GetPosition(this) - start;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        _dragStart = null;
        if (((FrameworkElement)sender).DataContext is DeckCardEntry entry)
        {
            DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(typeof(DeckCardEntry), entry), DragDropEffects.Copy);
        }
    }

    /// \brief While a card is dragged, its position in the card area scrolls it (top: up, bottom: down, middle: still).
    /// \details Nothing is accepted here by default; a tag group under the mouse decides in Group_DragOver.
    private void CardArea_PreviewDragOver(object sender, DragEventArgs e)
    {
        var area = (ScrollViewer)sender;
        e.Effects = DragDropEffects.None;
        var step = DragAutoScroll.StepFor(e.GetPosition(area).Y, area.ActualHeight);
        if (step != 0)
        {
            area.ScrollToVerticalOffset(area.VerticalOffset + step);
        }
    }

    /// \brief A tag group accepts a card that does not have its tag yet, and lights up while the card is over it.
    private void Group_DragOver(object sender, DragEventArgs e)
    {
        var accepts = Builder.Zones.CanTagByDrop(e.Data.GetData(typeof(DeckCardEntry)) as DeckCardEntry, GroupOf(sender));
        e.Effects = accepts ? DragDropEffects.Copy : DragDropEffects.None;
        ((Border)sender).Background = accepts ? (Brush)FindResource("SurfaceHoverBrush") : Brushes.Transparent;
        e.Handled = true;
    }

    private void Group_DragLeave(object sender, DragEventArgs e) => ((Border)sender).Background = Brushes.Transparent;

    /// \brief Dropping a card on a tag group gives it the tag.
    private void Group_Drop(object sender, DragEventArgs e)
    {
        ((Border)sender).Background = Brushes.Transparent;
        Builder.Zones.TagByDrop(e.Data.GetData(typeof(DeckCardEntry)) as DeckCardEntry, GroupOf(sender));
        e.Handled = true;
    }

    private static DeckViewGroup? GroupOf(object sender) => ((FrameworkElement)sender).DataContext as DeckViewGroup;
}
