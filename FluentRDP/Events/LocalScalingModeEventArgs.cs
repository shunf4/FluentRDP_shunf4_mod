using FluentRDP.Configuration.Enums;

namespace FluentRDP.Events;

/// <summary>
/// Provides data for local scaling mode change events.
/// </summary>
internal class LocalScalingModeEventArgs : System.EventArgs
{
    /// <summary>
    /// Gets the selected local scaling mode.
    /// </summary>
    public LocalScalingMode Mode { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="LocalScalingModeEventArgs"/> class.
    /// </summary>
    /// <param name="mode">The selected local scaling mode.</param>
    public LocalScalingModeEventArgs(LocalScalingMode mode)
    {
        Mode = mode;
    }
}
