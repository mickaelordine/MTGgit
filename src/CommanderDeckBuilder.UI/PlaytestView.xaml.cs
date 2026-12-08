using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief The playtest table page. The code-behind only turns mouse and keyboard input (clicks, drags, drops, keys)
/// into PlaytestViewModel calls; where a card goes is decided by the game.
public partial class PlaytestView : UserControl
{
    private FrameworkElement? _pressed;
    private Point _pressPoint;
    private Point _pressOnTable;
    private Point _grabOffset;
    private UIElement? _moving;
    private PlaytestCardView? _movingCard;
    private UIElement[] _movingWith = [];
    private object? _pressedCounter;
    private Point? _selectFrom;
    private Point? _panFrom;
    private bool _panned;

    /// \brief Initializes the view; its data context is the PlaytestViewModel.
    public PlaytestView()
    {
        InitializeComponent();
        PreviewMouseMove += View_PreviewMouseMove;
        PreviewMouseLeftButtonUp += View_PreviewMouseLeftButtonUp;
        PreviewMouseRightButtonUp += View_PreviewMouseRightButtonUp;
        LostMouseCapture += (_, _) =>
        {
            CancelMove();
            EndSelection();
            _panFrom = null;
        };
    }

    private PlaytestViewModel? Table => DataContext as PlaytestViewModel;

    /// \brief Takes the keyboard focus so the shortcuts work as soon as the table opens.
    private void Table_Loaded(object sender, RoutedEventArgs e) => Focus();

    /// \brief Runs the shortcut of a key (D, N, U, S, Ctrl+Z), unless the user is typing in a text box.
    private void Table_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox || Table?.CommandForKey(e.Key, Keyboard.Modifiers) is not { } command || !command.CanExecute(null))
        {
            return;
        }

        command.Execute(null);
        e.Handled = true;
    }

    /// \brief Forwards hovering a card to the enlarged preview (not while a card is being moved over the others).
    private void Card_MouseEnter(object sender, MouseEventArgs e)
    {
        if (_moving is null)
        {
            Table?.HoverCommand.Execute(((FrameworkElement)sender).DataContext);
        }
    }

    /// \brief Remembers the pressed card: where the press happened and where the card was grabbed.
    private void Card_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _pressed = (FrameworkElement)sender;
        _pressPoint = e.GetPosition(this);
        _pressOnTable = e.GetPosition(BattlefieldTable);
        _grabOffset = e.GetPosition(_pressed);
    }

    /// \brief Releasing the mouse on the pressed card, without a drag, is a click on it.
    private void Card_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_moving is null && ReferenceEquals(sender, _pressed))
        {
            Table?.ClickCommand.Execute(_pressed.DataContext);
        }

        _pressed = null;
    }

    /// \brief Dragging the pressed card far enough starts a move: a battlefield card follows the mouse live, any other
    /// card starts a drag-and-drop onto a zone.
    private void Card_MouseMove(object sender, MouseEventArgs e)
    {
        if (_moving is not null || e.LeftButton != MouseButtonState.Pressed || !ReferenceEquals(sender, _pressed) || Table is { IsChoosingHand: true })
        {
            return;
        }

        var distance = e.GetPosition(this) - _pressPoint;
        if (!IsDrag(distance))
        {
            return;
        }

        var element = _pressed;
        _pressed = null;
        if (element.DataContext is not PlaytestCardView card)
        {
            return;
        }

        if (card.Card.Position is not null)
        {
            StartMove(element, card);
        }
        else
        {
            DragDrop.DoDragDrop(element, new DataObject(typeof(PlaytestCardView), card), DragDropEffects.Move);
        }
    }

    /// \brief Starts moving a battlefield card live: its item is drawn above the others and lets the mouse see what is
    /// under it, while the view holds the mouse until the card is let go. A selected card takes the rest of the
    /// selection with it.
    private void StartMove(FrameworkElement element, PlaytestCardView card)
    {
        if (BattlefieldTable.ContainerFromElement(element) is not UIElement container)
        {
            return;
        }

        _moving = container;
        _movingCard = card;
        _movingWith = card.IsSelected
            ? BattlefieldTable.Items.OfType<PlaytestCardView>()
                .Where(other => other.IsSelected && other.Card.InstanceId != card.Card.InstanceId)
                .Select(other => BattlefieldTable.ItemContainerGenerator.ContainerFromItem(other))
                .OfType<UIElement>().ToArray()
            : [];
        foreach (var moving in _movingWith.Append(container))
        {
            moving.IsHitTestVisible = false;
            Panel.SetZIndex(moving, int.MaxValue);
        }

        CaptureMouse();
    }

    /// \brief While a card is moved, it follows the mouse (measured in table units, so it stays under the pointer at any zoom).
    private void View_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_panFrom is { } panFrom)
        {
            Pan(panFrom, e);
        }
        else if (_selectFrom is { } from)
        {
            var to = e.GetPosition(BattlefieldTable);
            Canvas.SetLeft(SelectionBox, Math.Min(from.X, to.X));
            Canvas.SetTop(SelectionBox, Math.Min(from.Y, to.Y));
            SelectionBox.Width = Math.Abs(to.X - from.X);
            SelectionBox.Height = Math.Abs(to.Y - from.Y);
            SelectionBox.Visibility = Visibility.Visible;
        }
        else if (_moving is not null)
        {
            var moved = e.GetPosition(BattlefieldTable) - _pressOnTable;
            foreach (var moving in _movingWith.Append(_moving))
            {
                moving.RenderTransform = new TranslateTransform(moved.X, moved.Y);
            }
        }
    }

    /// \brief Letting a moved card go: on the battlefield it stays there, on another zone it moves there, elsewhere
    /// (top bar, gaps) the move is cancelled.
    private void View_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_selectFrom is { } from)
        {
            var to = e.GetPosition(BattlefieldTable);
            var dragged = IsDrag(to - from);
            EndSelection();
            e.Handled = true;
            if (dragged)
            {
                Table?.SelectArea(from.X, from.Y, to.X, to.Y);
            }
            else
            {
                Table?.ClearSelection();
            }

            return;
        }

        if (_moving is null || _movingCard is not { } card)
        {
            return;
        }

        var zone = ZoneUnder(e.GetPosition(this));
        var moved = e.GetPosition(BattlefieldTable) - _pressOnTable;
        CancelMove();
        e.Handled = true;
        if (zone == PlaytestZone.Battlefield)
        {
            Table?.DropOnBattlefield(card.Card.InstanceId, card.X + moved.X, card.Y + moved.Y);
        }
        else if (zone is { } other)
        {
            Table?.Drop(card.Card.InstanceId, other);
        }
    }

    /// \brief Ctrl+wheel on the battlefield zooms in or out around the mouse (the wheel alone does nothing there).
    private void Battlefield_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control)
        {
            return;
        }

        var point = e.GetPosition(ZoomedTable);
        Table?.ZoomAt(point.X, point.Y, e.Delta);
        e.Handled = true;
    }

    /// \brief A right-button press on the battlefield may start panning the zoomed table (a drag) or be a click that
    /// opens a card's menu; the move decides.
    private void Battlefield_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        _panFrom = e.GetPosition(TableSpace);
        _panned = false;
    }

    /// \brief While the right button is held and the mouse has moved far enough, the zoomed table follows the mouse.
    private void Pan(Point from, MouseEventArgs e)
    {
        if (e.RightButton != MouseButtonState.Pressed)
        {
            _panFrom = null;
            return;
        }

        var to = e.GetPosition(TableSpace);
        var moved = to - from;
        if (!_panned && !IsDrag(moved))
        {
            return;
        }

        if (!_panned)
        {
            _panned = true;
            CaptureMouse();
        }

        Table?.PanBy(moved.X, moved.Y);
        _panFrom = to;
    }

    /// \brief Releasing the right button ends a pan; after a pan it opens no menu.
    private void View_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        _panFrom = null;
        if (_panned)
        {
            e.Handled = true;
            if (IsMouseCaptured)
            {
                ReleaseMouseCapture();
            }
        }
    }

    /// \brief A move at least the system drag distance away is a drag; anything shorter is a click.
    private static bool IsDrag(Vector moved) =>
        Math.Abs(moved.X) >= SystemParameters.MinimumHorizontalDragDistance
        || Math.Abs(moved.Y) >= SystemParameters.MinimumVerticalDragDistance;

    /// \brief A right-button drag that panned the table opens no card menu. The handled right-button release should
    /// already prevent the menu; this is kept as a safety net until a manual check on Windows confirms it.
    private void Battlefield_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (_panned)
        {
            _panned = false;
            e.Handled = true;
        }
    }

    /// \brief A press on an empty part of the battlefield (the table's own canvas) starts a selection rectangle.
    private void Battlefield_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not Canvas || _moving is not null || Table is null or { IsChoosingHand: true })
        {
            return;
        }

        _selectFrom = e.GetPosition(BattlefieldTable);
        Focus();
        CaptureMouse();
        e.Handled = true;
    }

    /// \brief Stops drawing the selection rectangle.
    private void EndSelection()
    {
        if (_selectFrom is null)
        {
            return;
        }

        _selectFrom = null;
        SelectionBox.Visibility = Visibility.Collapsed;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }
    }

    /// \brief Puts a moved card back as it was (also when the mouse is taken away, e.g. by Alt+Tab or a menu).
    private void CancelMove()
    {
        if (_moving is not { } moving)
        {
            return;
        }

        foreach (var card in _movingWith.Append(moving))
        {
            card.RenderTransform = Transform.Identity;
            card.IsHitTestVisible = true;
            card.ClearValue(Panel.ZIndexProperty);
        }

        _moving = null;
        _movingCard = null;
        _movingWith = [];
        _pressed = null;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }
    }

    /// \brief Remembers the pressed counter badge (badges are not part of the card, so they never tap or drag it).
    private void Counter_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _pressedCounter = sender;
        e.Handled = true;
    }

    /// \brief Left click on a counter badge (press and release on it) adds one counter.
    private void Counter_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (ReferenceEquals(sender, _pressedCounter))
        {
            Table?.IncreaseCounterCommand.Execute(((FrameworkElement)sender).DataContext);
        }

        _pressedCounter = null;
        e.Handled = true;
    }

    /// \brief Right click on a counter badge removes one counter (instead of opening the card's menu).
    private void Counter_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        Table?.DecreaseCounterCommand.Execute(((FrameworkElement)sender).DataContext);
        e.Handled = true;
    }

    /// \brief Right click on the library opens its panel (N, Draw N, Look at N, Mill N, Scry N).
    private void Library_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        Table?.OpenLibraryPanelCommand.Execute(null);
        e.Handled = true;
    }

    /// \brief When the library panel closes, the table takes the keyboard back (the shortcuts keep working).
    private void LibraryPanel_Closed(object? sender, EventArgs e) => Focus();

    /// \brief Finds the zone under a point of the view: the nearest element around it whose Tag names a zone.
    private PlaytestZone? ZoneUnder(Point point)
    {
        for (var element = InputHitTest(point) as DependencyObject; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            if (element is FrameworkElement { AllowDrop: true, Tag: string tag } && Enum.TryParse<PlaytestZone>(tag, out var zone))
            {
                return zone;
            }
        }

        return null;
    }

    /// \brief A card dropped on the battlefield lands where it was let go (its grabbed point under the mouse).
    private void Battlefield_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(typeof(PlaytestCardView)) is PlaytestCardView card)
        {
            var point = e.GetPosition(BattlefieldTable);
            Table?.DropOnBattlefield(card.Card.InstanceId, point.X - _grabOffset.X, point.Y - _grabOffset.Y);
            e.Handled = true;
        }
    }

    /// \brief A card dropped on a zone (its Tag names the zone) moves there.
    private void Zone_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(typeof(PlaytestCardView)) is PlaytestCardView card
            && Enum.TryParse<PlaytestZone>((string)((FrameworkElement)sender).Tag, out var zone))
        {
            Table?.Drop(card.Card.InstanceId, zone);
            e.Handled = true;
        }
    }
}
