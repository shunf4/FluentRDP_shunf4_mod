namespace FluentRDP.Configuration.Enums;

/// <summary>
/// Specifies how the remote desktop is scaled locally in the client window.
/// </summary>
internal enum LocalScalingMode
{
    /// <summary>
    /// Local scaling is disabled. The remote desktop is displayed at its native size
    /// (or resized remotely when automatic resize is enabled).
    /// </summary>
    Off = 0,

    /// <summary>
    /// Scales the remote desktop locally to fit the window while preserving the
    /// aspect ratio (pillar/letterbox).
    /// </summary>
    Fit = 1,

    /// <summary>
    /// Scales the remote desktop locally to fill the window, ignoring the aspect ratio
    /// (the image may be stretched or squeezed).
    /// </summary>
    Stretch = 2
}
