using System.ComponentModel;
using Ariadne.NET.Sync;
using FluentAssertions;

namespace Ariadne.NET.Tests.Sync;

/// <summary>How git is found and quoted on Windows; plain string work, so it runs on every platform.</summary>
public sealed class WindowsGitCommandLineTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "ariadne-path"));

    [Theory]
    [InlineData("ls-remote", "ls-remote")]
    [InlineData("", "\"\"")]
    [InlineData("a b", "\"a b\"")]
    [InlineData("tab\there", "\"tab\there\"")]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData(@"C:\dir with space\", "\"C:\\dir with space\\\\\"")]
    [InlineData(@"back\\""slash", "\"back\\\\\\\\\\\"slash\"")]
    [InlineData(@"no\space\needs\nothing", @"no\space\needs\nothing")]
    public void Build_QuotesEachArgument_SoCommandLineToArgvWReadsItBackUnchanged(string argument, string expected)
    {
        var line = WindowsGitCommandLine.Build(@"C:\Git\cmd\git.exe", ["-c", argument]);

        line.Should().Be($"\"C:\\Git\\cmd\\git.exe\" -c {expected}");
    }

    [Fact]
    public void Build_KeepsAUrlWithAnOptionInsideAsOneArgument()
    {
        var line = WindowsGitCommandLine.Build(@"C:\Git\cmd\git.exe", ["ls-remote", "--", @"C:\repos\src --template C:\evil"]);

        line.Should().Be("\"C:\\Git\\cmd\\git.exe\" ls-remote -- \"C:\\repos\\src --template C:\\evil\"");
    }

    [Fact]
    public void ResolveGit_TakesTheFirstPathDirectoryThatHoldsGit()
    {
        var first = Path.Combine(Root, "first");
        var second = Path.Combine(Root, "second");
        var path = string.Join(Path.PathSeparator, (string[])[first, second]);

        var git = WindowsGitCommandLine.ResolveGit(path, file => file.StartsWith(second, StringComparison.Ordinal) || string.Equals(file, Path.Combine(first, "git.exe"), StringComparison.Ordinal));

        git.Should().Be(Path.Combine(first, "git.exe"));
    }

    [Fact]
    public void ResolveGit_FallsBackToGitCom_AndAcceptsAQuotedEntry()
    {
        var directory = Path.Combine(Root, "quoted dir");
        var path = $"\"{directory}\"";

        var git = WindowsGitCommandLine.ResolveGit(path, file => string.Equals(file, Path.Combine(directory, "git.com"), StringComparison.Ordinal));

        git.Should().Be(Path.Combine(directory, "git.com"));
    }

    [Fact]
    public void ResolveGit_SkipsRelativeEntries_SoTheWorkingDirectoryCannotSupplyGit()
    {
        var path = string.Join(Path.PathSeparator, (string[])[".", "tools", string.Empty]);

        var act = () => WindowsGitCommandLine.ResolveGit(path, _ => true);

        act.Should().Throw<Win32Exception>().Which.NativeErrorCode.Should().Be(2);
    }

    [Fact]
    public void ResolveGit_WithoutGitOnPath_ThrowsFileNotFound()
    {
        var act = () => WindowsGitCommandLine.ResolveGit(Root, _ => false);

        act.Should().Throw<Win32Exception>().WithMessage("git was not found on PATH.");
    }
}
