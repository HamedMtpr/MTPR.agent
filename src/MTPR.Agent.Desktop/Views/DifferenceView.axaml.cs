using Avalonia;
using Avalonia.Controls;
using MTPR.Agent.Presentation.Formatting;

namespace MTPR.Agent.Desktop.Views;

/// <summary>
/// The view of a difference: its lines with their numbers before and after the change, the new and the old ones in a colour and with a sign.
/// </summary>
public sealed partial class DifferenceView : UserControl
{
    /// <summary>
    /// The property of <see cref="Lines"/>.
    /// </summary>
    public static readonly StyledProperty<IReadOnlyList<DifferenceLine>?> LinesProperty =
        AvaloniaProperty.Register<DifferenceView, IReadOnlyList<DifferenceLine>?>(nameof(Lines));

    /// <summary>
    /// Initializes the view.
    /// </summary>
    public DifferenceView() => InitializeComponent();

    /// <summary>
    /// Gets or sets the lines of the difference.
    /// </summary>
    public IReadOnlyList<DifferenceLine>? Lines
    {
        get => GetValue(LinesProperty);
        set => SetValue(LinesProperty, value);
    }
}
