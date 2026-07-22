namespace Reach.Remote.Agent;

internal abstract class AppErrors(string Message) : Exception(Message)
{
    internal sealed class AlreadyProcessed() : AppErrors("Already stored this message");
}
