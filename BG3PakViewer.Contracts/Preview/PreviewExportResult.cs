namespace BG3PakViewer.Contracts.Preview;

/// <summary>
///     The outcome of writing one file of a preview export.
/// </summary>
/// <param name="Name">The name of the file that was attempted.</param>
/// <param name="Success">Whether the file was written completely.</param>
/// <param name="Reason">Why the file could not be written, or <see langword="null" /> when it was.</param>
public sealed record PreviewExportResult(string Name, bool Success, string? Reason);
