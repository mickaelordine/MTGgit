using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The tokens of the playtest table: the tokens the deck can make (from the card catalog), with their pictures.
public sealed partial class PlaytestViewModel
{
    private readonly Dictionary<string, string> _tokenImagePaths = new(StringComparer.OrdinalIgnoreCase);

    /// \brief Gets or sets how many tokens to create.
    [ObservableProperty]
    private int _tokenQuantity = 1;

    /// \brief Gets or sets the deck token to create.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateDeckTokenCommand))]
    private DeckToken? _selectedDeckToken;

    private bool CanCreateDeckToken() => SelectedDeckToken is not null;

    /// \brief Creates the chosen quantity of the selected deck token on the battlefield, with its type line and picture.
    [RelayCommand(CanExecute = nameof(CanCreateDeckToken))]
    private void CreateDeckToken()
    {
        if (SelectedDeckToken is not { } token)
        {
            return;
        }

        var info = new PlaytestCardInfo(token.Name, string.Empty, token.ScryfallId, token.TypeLine, 0, token.PowerToughness);
        Show(State.CreateToken(info, Math.Max(1, TokenQuantity)));
        ImagesLoaded = Task.WhenAll(ImagesLoaded, LoadTokenImageAsync(token));
    }

    /// \brief Finds the cached picture of a token, then shows it.
    private async Task LoadTokenImageAsync(DeckToken token)
    {
        if (_tokenImagePaths.ContainsKey(token.ScryfallId)
            || !Guid.TryParse(token.ScryfallId, out var scryfallId)
            || !Uri.TryCreate(token.ImageUri, UriKind.Absolute, out var imageUri))
        {
            return;
        }

        try
        {
            _tokenImagePaths[token.ScryfallId] = await _images.GetImagePathAsync(scryfallId, imageUri);
            OnPropertyChanged(string.Empty);
        }
        catch (Exception exception) when (PrintingImages.IsMissingPicture(exception))
        {
            // A token without a picture shows its name only.
        }
    }
}
