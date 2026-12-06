using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The "Create a new deck" dialog: the Commander (with its Partner/Background/Doctor's companion) and the deck name.
/// \details The Commanders are chosen only here: once the deck exists they cannot be changed.
public sealed partial class NewDeckViewModel : ObservableObject
{
    private bool _nameTypedByUser;
    private bool _suggestingName;

    /// \brief Creates the dialog.
    /// \param search The card search service (Commander search).
    /// \param time The clock driving the search-as-you-type pause.
    public NewDeckViewModel(ICardSearchService search, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(search);
        PrimaryCommander = new CommanderSlotViewModel(search, SelectPrimary, time);
        SecondaryCommander = new CommanderSlotViewModel(search, SelectSecondary, time, IsValidSecond);
    }

    /// \brief Gets the primary Commander slot.
    public CommanderSlotViewModel PrimaryCommander { get; }

    /// \brief Gets the second Commander slot (Partner, Background, Doctor's companion).
    public CommanderSlotViewModel SecondaryCommander { get; }

    /// \brief Gets the chosen primary Commander.
    public CardSearchResult? PrimaryCard { get; private set; }

    /// \brief Gets the chosen second Commander, if any.
    public CardSearchResult? SecondaryCard { get; private set; }

    /// \brief Gets whether the primary Commander allows a second one.
    public bool IsSecondCommanderAvailable => PrimaryCard is not null && CommanderPairing.AllowsSecondCommander(PrimaryCard);

    /// \brief Gets the identity name of the chosen Commanders ("Esper"...), empty before any choice.
    public string IdentityName => PrimaryCard is null
        ? string.Empty
        : ColorIdentityName.For(CommanderPairing.CreateDeck(PrimaryCard, SecondaryCard).EffectiveColorIdentity);

    /// \brief Gets or sets the deck name; it follows the Commanders until the user types one.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCreate))]
    private string _name = string.Empty;

    /// \brief Gets whether the deck can be created (a Commander and a name).
    public bool CanCreate => PrimaryCard is not null && !string.IsNullOrWhiteSpace(Name);

    partial void OnNameChanged(string value)
    {
        if (!_suggestingName)
        {
            _nameTypedByUser = true;
        }
    }

    [RelayCommand]
    private void RemoveSecondCommander()
    {
        SecondaryCard = null;
        SecondaryCommander.Clear();
        OnCommandersChanged();
    }

    private void SelectPrimary(CardSearchResult commander)
    {
        PrimaryCard = commander;
        if (SecondaryCard is not null && !IsValidSecond(SecondaryCard))
        {
            SecondaryCard = null;
            SecondaryCommander.Clear();
        }

        OnCommandersChanged();
    }

    private void SelectSecondary(CardSearchResult commander)
    {
        SecondaryCard = commander;
        OnCommandersChanged();
    }

    private bool IsValidSecond(CardSearchResult candidate) =>
        PrimaryCard is not null && CommanderPairing.SecondaryMechanic(PrimaryCard, candidate) is not null;

    private IEnumerable<CardSearchResult> Commanders() => new[] { PrimaryCard, SecondaryCard }.OfType<CardSearchResult>();

    private void OnCommandersChanged()
    {
        if (!_nameTypedByUser)
        {
            _suggestingName = true;
            Name = CommanderTitle.Join(Commanders().Select(card => card.Name));
            _suggestingName = false;
        }

        OnPropertyChanged(nameof(IsSecondCommanderAvailable));
        OnPropertyChanged(nameof(IdentityName));
        OnPropertyChanged(nameof(CanCreate));
    }
}
