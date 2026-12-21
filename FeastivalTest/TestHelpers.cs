using System.Text.RegularExpressions;

namespace Feastival.FeastivalTest;

internal static partial class TestHelpers
{
    // MinVer gives a semantic version from the latest git tag, e.g. 1.1.0 on a tagged commit
    // or 1.1.1-alpha.0.3 three commits later; the SDK appends +<commit sha>
    [GeneratedRegex(@"^(\d+\.\d+\.\d+)(-[0-9A-Za-z-]+(\.[0-9A-Za-z-]+)*)?\+([a-f0-9]{40})$")]
    internal static partial Regex VersionRegex();
}

// Returns a fixed instant so tests can control what "today" is
internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}
