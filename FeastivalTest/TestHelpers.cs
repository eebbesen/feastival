using System.Text.RegularExpressions;

namespace Feastival.FeastivalTest;

internal static partial class TestHelpers
{
    [GeneratedRegex(@"^(\d+\.\d+\.\d+)\+([a-f0-9]{40})$")]
    internal static partial Regex VersionRegex();
}

// Returns a fixed instant so tests can control what "today" is
internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}
