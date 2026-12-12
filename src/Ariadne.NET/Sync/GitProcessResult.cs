namespace Ariadne.NET.Sync;

/// <summary>What a finished git process reported.</summary>
internal readonly record struct GitProcessResult(int ExitCode, string Stdout, string Stderr);
