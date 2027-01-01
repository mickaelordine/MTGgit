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

    /// \brief The page takes the keyboard focus, so Ctrl+F and F3 work before anything was clicked.
    private void Builder_Loaded(object sender, RoutedEventArgs e)
    {
        if (!IsKeyboardFocusWithin)
        {
            Focus();
        }
    }

    /// \brief Follows Find in deck of the new builder: focus the find box, scroll to the current match.
    private void Builder_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is MainWindowViewModel old)
        {
            old.Find.FocusRequested -= Find_FocusRequested;
            old.Find.PropertyChanged -= Find_PropertyChanged;
        }

        if (e.NewValue is MainWindowViewModel builder)
        {
            builder.Find.FocusRequested += Find_FocusRequested;
            builder.Find.PropertyChanged += Find_PropertyChanged;
        }
    }

    /// \brief Ctrl+F: the find box takes the focus with its text selected (after the bar has become visible).
    private void Find_FocusRequested(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() =>
        {
            FindBox.Focus();
            FindBox.SelectAll();
        }, System.Windows.Threading.DispatcherPriority.Input);

    /// \brief The current match is scrolled into view; closing the bar gives the focus back to the page.
    private void Find_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        var find = (DeckFindViewModel)sender!;
        if (e.PropertyName == nameof(DeckFindViewModel.CurrentEntry) && find.CurrentEntry is { } entry)
        {
            // After the layout, so that rows of a group rebuilt by the same change exist.
            Dispatcher.BeginInvoke(() => RowOf(this, entry)?.BringIntoView(), System.Windows.Threading.DispatcherPriority.Loaded);
        }
        else if (e.PropertyName == nameof(DeckFindViewModel.IsOpen) && !find.IsOpen && FindBox.IsKeyboardFocusWithin)
        {
            Focus();
        }
    }

    /// \brief Finds the row (DeckEntryTemplate root) showing a deck entry.
    private static FrameworkElement? RowOf(DependencyObject parent, DeckCardEntry entry)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is Border { Tag: MainWindowViewModel } row && ReferenceEquals(row.DataContext, entry))
            {
                return row;
            }

            if (RowOf(child, entry) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// \brief Forwards hovering a search result to the preview panel (WPF has no command for MouseEnter).
    private void SearchResult_MouseEnter(object sender, MouseEventArgs e) =>
        Builder.HoverSearchResultCommand.Execute(((FrameworkElement)sender).DataContext);

    /// \brief Shows a hovered similar card in the preview.
    private void SimilarCard_MouseEnter(object sender, MouseEventArgs e) =>
        Builder.HoverSearchResultCommand.Execute((((FrameworkElement)sender).DataContext as SimilarCardRow)?.Card);

    /// \brief A click on a card row locks the preview on that card.
    private void DeckEntry_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) =>
        Builder.LockEntryCommand.Execute(((FrameworkElement)sender).DataContext);

    /// \brief Any click on the page unlocks the preview, except on a card row (it locks that card), on the flip button
    ///        (it turns the locked card over) and on Find similar and ScryLens (they need the locked card).
    private void Builder_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is MainWindowViewModel { LockedEntry: not null } builder
            && !IsWithin(e.OriginalSource as DependencyObject, element => ReferenceEquals(element, FlipButton) || ReferenceEquals(element, FindSimilarButton) || ReferenceEquals(element, ScryLensButton) || element is Border { Tag: MainWindowViewModel, DataContext: DeckCardEntry }))
        {
            builder.UnlockPreviewCommand.Execute(null);
        }
    }

    /// \brief Gets whether an element or one of its parents (visual, else logical, e.g. a Run in a TextBlock) matches.
    private static bool IsWithin(DependencyObject? element, Func<DependencyObject, bool> match)
    {
        for (var current = element; current is not null;
             current = current is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current))
        {
            if (match(current))
            {
                return true;
            }
        }

        return false;
    }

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
