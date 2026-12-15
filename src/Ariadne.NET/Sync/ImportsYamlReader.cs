using Ariadne.NET.Abstractions;
using Ariadne.NET.RuleLoader;

using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

using ZeroAlloc.Results;

namespace Ariadne.NET.Sync;

/// <summary>
/// Reads <c>imports.yaml</c> by walking YamlDotNet's representation model, as the pack reader does, instead of the
/// reflection-based deserializer, which does not work in a Native AOT app. Unknown keys are ignored. A value of the
/// wrong shape, or a key given twice in one mapping, is a schema mismatch at that node.
/// </summary>
internal static class ImportsYamlReader
{
    private const string SchemaName = "imports";

    /// <summary>
    /// Parses <paramref name="yaml"/>; <paramref name="subject"/> starts every error message. Blank text and a null
    /// document are both empty. A null <c>imports</c> value or entry is kept as null for the caller to report.
    /// </summary>
    public static Result<ImportsManifest, AriadneError> Read(string yaml, string subject)
    {
        if (string.IsNullOrWhiteSpace(yaml))
        {
            return Empty(subject);
        }

        var loaded = LoadRoot(yaml, subject);
        if (loaded.IsFailure)
        {
            return Result<ImportsManifest, AriadneError>.Failure(loaded.Error);
        }

        var root = loaded.Value;
        if (root is null || (root is YamlScalarNode rootScalar && IsNull(rootScalar)))
        {
            return Empty(subject);
        }

        if (root is not YamlMappingNode mapping)
        {
            return Mismatch(subject, root);
        }

        IList<ImportDefinition> imports = [];
        foreach (var (key, value) in mapping.Children)
        {
            if (key is not YamlScalarNode keyScalar)
            {
                return Mismatch(subject, key);
            }

            if (!string.Equals(keyScalar.Value, "imports", StringComparison.Ordinal))
            {
                continue;
            }

            var read = ReadImports(value, subject);
            if (read.IsFailure)
            {
                return Result<ImportsManifest, AriadneError>.Failure(read.Error);
            }

            imports = read.Value!;
        }

        return Result<ImportsManifest, AriadneError>.Success(new ImportsManifest { Imports = imports });
    }

    // Parses the text and returns the root node of its only document, or null when it has none.
    private static Result<YamlNode?, AriadneError> LoadRoot(string yaml, string subject)
    {
        using var reader = new StringReader(yaml.StartsWith('\uFEFF') ? yaml[1..] : yaml);
        var parser = new DuplicateKeyFilter(new Parser(reader));
        var stream = new YamlStream();
        try
        {
            stream.Load(parser);
        }
        catch (YamlException ex)
        {
            return Result<YamlNode?, AriadneError>.Failure(YamlFailure.ToError(ex, subject, SchemaName));
        }

        if (parser.Duplicates.Count > 0)
        {
            var first = parser.Duplicates.Values.SelectMany(keys => keys).MinBy(key => (key.Line, key.Column));
            return Result<YamlNode?, AriadneError>.Failure(MismatchError(subject, first.Line, first.Column));
        }

        // The reflection-based deserializer rejected a second document; ignoring it would drop its imports silently.
        if (stream.Documents.Count > 1)
        {
            return Result<YamlNode?, AriadneError>.Failure(MismatchError(subject, stream.Documents[1].RootNode));
        }

        return Result<YamlNode?, AriadneError>.Success(stream.Documents.Count == 0 ? null : stream.Documents[0].RootNode);
    }

    // A null list comes back as null, and a null entry as a null element; the loader reports both.
    private static Result<IList<ImportDefinition>?, AriadneError> ReadImports(YamlNode node, string subject)
    {
        if (node is YamlScalarNode scalar && IsNull(scalar))
        {
            return Result<IList<ImportDefinition>?, AriadneError>.Success(null);
        }

        if (node is not YamlSequenceNode sequence)
        {
            return Result<IList<ImportDefinition>?, AriadneError>.Failure(MismatchError(subject, node));
        }

        var imports = new List<ImportDefinition>(sequence.Children.Count);
        foreach (var entry in sequence.Children)
        {
            if (entry is YamlScalarNode entryScalar && IsNull(entryScalar))
            {
                imports.Add(null!);
                continue;
            }

            if (entry is not YamlMappingNode entryMapping)
            {
                return Result<IList<ImportDefinition>?, AriadneError>.Failure(MismatchError(subject, entry));
            }

            var import = ReadImport(entryMapping, subject);
            if (import.IsFailure)
            {
                return Result<IList<ImportDefinition>?, AriadneError>.Failure(import.Error);
            }

            imports.Add(import.Value);
        }

        return Result<IList<ImportDefinition>?, AriadneError>.Success(imports);
    }

    // YAML does not enforce 'required': a missing name, url or version stays null, and ImportDefinitionCheck reports it.
    private static Result<ImportDefinition, AriadneError> ReadImport(YamlMappingNode mapping, string subject)
    {
        string? name = null, type = null, url = null, version = null, path = null;
        foreach (var (key, value) in mapping.Children)
        {
            if (key is not YamlScalarNode keyScalar)
            {
                return Result<ImportDefinition, AriadneError>.Failure(MismatchError(subject, key));
            }

            if (keyScalar.Value is not ("name" or "type" or "url" or "version" or "path"))
            {
                continue;
            }

            if (value is not YamlScalarNode valueScalar)
            {
                return Result<ImportDefinition, AriadneError>.Failure(MismatchError(subject, value));
            }

            var text = IsNull(valueScalar) ? null : valueScalar.Value;
            switch (keyScalar.Value)
            {
                case "name": name = text; break;
                case "type": type = text; break;
                case "url": url = text; break;
                case "version": version = text; break;
                default: path = text; break;
            }
        }

        return Result<ImportDefinition, AriadneError>.Success(new ImportDefinition
        {
            Name = name!,
            Type = type!,
            Url = url!,
            Version = version!,
            Path = path ?? "",
        });
    }

    private static readonly TagName NullTag = new("tag:yaml.org,2002:null");

    // An explicit !!null tag is null in any scalar style, as in the reflection-based deserializer; an untagged scalar
    // is null only when plain, so a quoted "~" stays a string.
    private static bool IsNull(YamlScalarNode scalar) =>
        scalar.Tag.Equals(NullTag)
        || (scalar.Style == ScalarStyle.Plain && scalar.Value is null or "" or "~" or "null" or "Null" or "NULL");

    private static Result<ImportsManifest, AriadneError> Empty(string subject) =>
        Result<ImportsManifest, AriadneError>.Failure(new AriadneError(AriadneErrorCode.Invalid, $"{subject} is empty."));

    private static Result<ImportsManifest, AriadneError> Mismatch(string subject, YamlNode node) =>
        Result<ImportsManifest, AriadneError>.Failure(MismatchError(subject, node));

    private static AriadneError MismatchError(string subject, YamlNode node)
    {
        var (line, column) = DuplicateKeyFilter.Position(node.Start);
        return MismatchError(subject, line, column);
    }

    private static AriadneError MismatchError(string subject, int line, int column) =>
        new(AriadneErrorCode.Invalid, $"{subject} does not match the {SchemaName} schema.", $"line {line}, column {column}");
}
