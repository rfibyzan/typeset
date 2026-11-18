namespace Typeset.Core;

public sealed class InvalidPresetValueException(string field) : Exception($"Invalid value for '{field}'.")
{
    public string Field { get; } = field;
}
