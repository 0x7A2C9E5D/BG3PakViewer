namespace BG3PakViewer.Contracts.Preview;

/// <summary>
///     A single file of a preview export together with the name it is written to.
/// </summary>
/// <param name="FileName">The name of the file, including its extension.</param>
/// <param name="OpenAsync">Opens the content of the file to be written.</param>
public sealed record PreviewExportFile(string FileName, Func<Task<Stream>> OpenAsync);
