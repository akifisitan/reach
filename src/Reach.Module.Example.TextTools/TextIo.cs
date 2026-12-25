namespace Reach.Module.Example.TextTools;

internal interface ITextIo
{
    bool IsInputRedirected { get; }
    Task<string> ReadInput(CancellationToken cancellationToken);
    void WriteOutput(string text);
    void WriteError(string message);
}

internal sealed class ConsoleTextIo : ITextIo
{
    public bool IsInputRedirected => Console.IsInputRedirected;

    public Task<string> ReadInput(CancellationToken cancellationToken) =>
        Console.In.ReadToEndAsync(cancellationToken);

    public void WriteOutput(string text)
    {
        Console.Out.Write(text);
    }

    public void WriteError(string message)
    {
        Console.Error.WriteLine(message);
    }
}
