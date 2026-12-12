using System.ComponentModel;
using System.Text;

namespace Ariadne.NET.Sync;

/// <summary>How <see cref="WindowsJobGitProcess"/> finds git and writes the command line that starts it.</summary>
/// <remarks>Plain string work with no Windows calls, so it is tested on every platform.</remarks>
internal static class WindowsGitCommandLine
{
    private const int ErrorFileNotFound = 2;

    /// <summary>
    /// The full path of <c>git.exe</c> or <c>git.com</c> in the first <paramref name="path"/> directory that holds one.
    /// Only absolute <c>PATH</c> entries are searched, never the working directory, so a file planted there cannot
    /// stand in for git.
    /// </summary>
    /// <exception cref="Win32Exception">No directory on <paramref name="path"/> holds git.</exception>
    internal static string ResolveGit(string path, Func<string, bool> fileExists)
    {
        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var unquoted = directory.Trim('"');
            if (!Path.IsPathFullyQualified(unquoted))
            {
                continue;
            }

            foreach (var name in (string[])["git.exe", "git.com"])
            {
                var candidate = Path.Combine(unquoted, name);
                if (fileExists(candidate))
                {
                    return candidate;
                }
            }
        }

        throw new Win32Exception(ErrorFileNotFound, "git was not found on PATH.");
    }

    /// <summary>
    /// The command line that starts <paramref name="git"/> with <paramref name="arguments"/>: each argument quoted by
    /// the rules the C runtime and <c>CommandLineToArgvW</c> parse, the rules <c>ProcessStartInfo.ArgumentList</c>
    /// uses, so git receives every argument unchanged.
    /// </summary>
    internal static string Build(string git, IReadOnlyList<string> arguments)
    {
        var line = new StringBuilder();
        line.Append('"').Append(git).Append('"');
        foreach (var argument in arguments)
        {
            line.Append(' ');
            AppendArgument(line, argument);
        }

        return line.ToString();
    }

    /// <summary>
    /// Appends <paramref name="argument"/>: quoted when it is empty or holds whitespace or a quote, a quote escaped with
    /// a backslash, and the backslashes before a quote, or before the closing quote, doubled.
    /// </summary>
    internal static void AppendArgument(StringBuilder line, string argument)
    {
        if (argument.Length > 0 && !argument.Any(c => char.IsWhiteSpace(c) || c == '"'))
        {
            line.Append(argument);
            return;
        }

        line.Append('"');
        var at = 0;
        while (at < argument.Length)
        {
            var backslashes = 0;
            while (at < argument.Length && argument[at] == '\\')
            {
                backslashes++;
                at++;
            }

            if (at == argument.Length)
            {
                line.Append('\\', backslashes * 2);
            }
            else if (argument[at] == '"')
            {
                line.Append('\\', (backslashes * 2) + 1).Append('"');
                at++;
            }
            else
            {
                line.Append('\\', backslashes).Append(argument[at]);
                at++;
            }
        }

        line.Append('"');
    }
}
