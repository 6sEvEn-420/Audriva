namespace Audriva;

/// <summary>Colors for one light, dark or High Contrast theme.</summary>
internal readonly record struct ThemePalette(
    Color Background,
    Color Surface,
    Color Input,
    Color Foreground,
    Color Muted,
    Color Border,
    Color ButtonBackground,
    Color ButtonHover,
    Color Link,
    Color ActiveLink,
    Color NeutralStatus,
    Color SuccessStatus,
    Color WarningStatus,
    Color ErrorStatus);
