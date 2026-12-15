using System.Collections;
using System.Windows;
using System.Windows.Controls;

namespace CommanderDeckBuilder.UI;

/// \brief The exact numbers of a mana chart: one row per color, one column per label.
public partial class ManaCurveTable : UserControl
{
    /// \brief Identifies the Labels property.
    public static readonly DependencyProperty LabelsProperty = DependencyProperty.Register(nameof(Labels), typeof(IEnumerable), typeof(ManaCurveTable));

    /// \brief Identifies the Series property.
    public static readonly DependencyProperty SeriesProperty = DependencyProperty.Register(nameof(Series), typeof(IEnumerable), typeof(ManaCurveTable));

    /// \brief Creates the table.
    public ManaCurveTable() => InitializeComponent();

    /// \brief Gets or sets the column labels.
    public IEnumerable? Labels
    {
        get => (IEnumerable?)GetValue(LabelsProperty);
        set => SetValue(LabelsProperty, value);
    }

    /// \brief Gets or sets the rows (ManaCurveSeries items).
    public IEnumerable? Series
    {
        get => (IEnumerable?)GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }
}
