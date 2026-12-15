using Ariadne.NET.Abstractions;

using ZeroAlloc.Results;

namespace Ariadne.NET;

/// <summary>
/// Reads the text of a YAML file so that every loader reports a missing or unreadable file the same way. The pack
/// reader and the imports reader parse the text themselves, by walking YamlDotNet's representation model.
/// </summary>
internal static class YamlDocument
{
    /// <summary>The subject that starts the messages about the file at <paramref name="filePath"/>.</summary>
    /// <param name="filePath">The file the document is read from.</param>
    /// <param name="fileKind">What the file holds, such as <c>Rule pack</c> or <c>Imports</c>.</param>
    internal static string FileSubject(string filePath, string fileKind) => $"{fileKind} file '{filePath}'";

    /// <summary>
    /// Reads the text of the file at <paramref name="filePath"/>. A missing file is NotFound; one that cannot be read
    /// is Unavailable. Both messages start with the <see cref="FileSubject"/>.
    /// </summary>
    internal static Result<string, AriadneError> ReadText(string filePath, string fileKind)
    {
        var subject = FileSubject(filePath, fileKind);

        try
        {
            return Result<string, AriadneError>.Success(File.ReadAllText(filePath));
        }
        catch (FileNotFoundException)
        {
            return NotFound(subject, filePath);
        }
        catch (DirectoryNotFoundException)
        {
            return NotFound(subject, filePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // On Linux a path that names a directory, or a file without read permission, lands here.
            return Result<string, AriadneError>.Failure(new AriadneError(
                AriadneErrorCode.Unavailable,
                $"{subject} could not be read.",
                ex.Message));
        }
    }

    private static Result<string, AriadneError> NotFound(string subject, string filePath) =>
        Result<string, AriadneError>.Failure(new AriadneError(AriadneErrorCode.NotFound, $"{subject} not found.", filePath));
}
