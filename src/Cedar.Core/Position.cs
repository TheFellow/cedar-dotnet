using System.Text.Json.Serialization;

namespace Cedar.Core;

/// <summary>
/// Describes an arbitrary source position including the file, line, and column location.
/// </summary>
/// <remarks>
/// The Cedar specification doesn't define a JSON encoding for <see cref="Position"/>.
/// JSON property names are provided for convenience.
/// </remarks>
public readonly record struct Position(
    [property: JsonPropertyName("filename")] string Filename,
    [property: JsonPropertyName("offset")] int Offset,
    [property: JsonPropertyName("line")] int Line,
    [property: JsonPropertyName("column")] int Column);
