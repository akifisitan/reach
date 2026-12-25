namespace Reach.Module;

public sealed record ModuleEnvironment(string AppDataPath, string SharedDataPath, ModuleHost Host)
{
    public string ResolvePath(string path) => Path.GetFullPath(path, AppDataPath);
}

public enum ModuleHost
{
    LocalCli,
    LocalServer,
    RemoteAgent,
}

internal static class ModuleHostExtensions
{
    public static bool UsesRpc(this ModuleHost host) =>
        host is ModuleHost.LocalCli or ModuleHost.LocalServer;

    public static bool UsesRelay(this ModuleHost host) =>
        host is ModuleHost.LocalServer or ModuleHost.RemoteAgent;
}
