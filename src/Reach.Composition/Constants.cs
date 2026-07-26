namespace Reach.Composition;

public static class Constants
{
    public const string AppName = "Reach";

#if DEBUG
    public const string AppPackageName = "Reach.Debug";
#else
    public const string AppPackageName = "Reach";
#endif
}
