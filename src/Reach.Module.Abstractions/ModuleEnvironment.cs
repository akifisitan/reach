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
