using Reach.Relay;

namespace Reach.Module;

public interface IRpcWireRegistration
{
    static abstract void Register(IWireTypeRegistry registry, string name);
}

public interface ICommandStatusRegistration : IRpcWireRegistration;

public interface IRelayWireRegistration
{
    static abstract void Register(IWireTypeRegistry registry);
}

public interface IWireTypeRegistry
{
    void RegisterCommand<TCommand, TResult>()
        where TCommand : RelayCommand, IWireRecord
        where TResult : class;

    void RegisterRpcPayload<TPayload>(string name)
        where TPayload : RpcPayload;

    void RegisterRpc<TPayload, TResult>(string name)
        where TPayload : RpcPayload
        where TResult : RpcResult;

    void RegisterRpcResultCase<TResult, TCase>(string suffix)
        where TResult : RpcResult
        where TCase : TResult;

    void RegisterCommandStatus<TPayload, T>(string name)
        where TPayload : RpcPayload;
}

internal delegate void WireRegistration(IWireTypeRegistry registry);

internal sealed record WireType(Type BaseType, Type Type, string Name);

internal sealed class WireTypeRegistry : IWireTypeRegistry
{
    private readonly List<WireType> _types = [];
    private readonly List<(Type Result, Type Case, string Suffix)> _cases = [];

    public ILookup<Type, WireType> Types { get; }

    private readonly ModuleHost _host;

    public bool RequiresMapping(Type basePayloadType)
    {
        if (basePayloadType == typeof(RpcPayload))
        {
            return _host.UsesRpc();
        }

        return _host.UsesRelay()
            && (
                basePayloadType == typeof(RelayCommand)
                || basePayloadType == typeof(RelayCommandResult)
            );
    }

    public WireTypeRegistry(ModuleHost host, IEnumerable<WireRegistration> registrations)
    {
        _host = host;
        if (host.UsesRpc())
        {
            Add<RpcResult, RemoteCommandRequest>("remoteCommand.request");
            Add<RpcResult, RemoteCommandSubmissionResult>("remoteCommand.submission.result");
            RegisterRpcResultCase<
                RemoteCommandSubmissionResult,
                RemoteCommandSubmissionResult.Accepted
            >("accepted");
            RegisterRpcResultCase<
                RemoteCommandSubmissionResult,
                RemoteCommandSubmissionResult.Failed
            >("failed");
        }
        foreach (var register in registrations)
        {
            register(this);
        }

        // Cases may be declared before their RPC handler.
        var names = _types.Where(x => x.BaseType == typeof(RpcResult)).ToLookup(x => x.Type);
        foreach (var (result, variant, suffix) in _cases)
        {
            var parents = names[result];
            if (parents.Count() != 1)
            {
                throw new InvalidOperationException(
                    $"Expected one RPC registration for '{result}' when registering '{variant}'."
                );
            }

            var name = $"{parents.Single().Name}.{suffix}";
            _types.Add(new(typeof(RpcResult), variant, name));
            _types.Add(new(result, variant, name));
        }

        Types = _types.ToLookup(x => x.BaseType);
        ValidateMappings();
    }

    private void ValidateMappings()
    {
        foreach (var group in Types)
        {
            var byName = new Dictionary<string, Type>(StringComparer.Ordinal);
            var byType = new Dictionary<Type, string>();
            foreach (var entry in group)
            {
                if (entry.Type.IsAbstract && !Types.Contains(entry.Type))
                {
                    throw new InvalidOperationException(
                        $"Abstract wire result '{entry.Type}' has no registered cases. Register cases with WithRpcResultCase."
                    );
                }
                if (!byName.TryAdd(entry.Name, entry.Type))
                {
                    throw new InvalidOperationException(
                        $"Duplicate wire name '{entry.Name}' under '{group.Key}' for '{byName[entry.Name]}' and '{entry.Type}'."
                    );
                }
                if (!byType.TryAdd(entry.Type, entry.Name))
                {
                    throw new InvalidOperationException(
                        $"Wire type '{entry.Type}' under '{group.Key}' has conflicting names '{byType[entry.Type]}' and '{entry.Name}'."
                    );
                }
            }
        }
    }

    private void Add<TBase, TDerived>(string name)
        where TDerived : TBase
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _types.Add(new(typeof(TBase), typeof(TDerived), name));
    }

    public void RegisterCommand<TCommand, TResult>()
        where TCommand : RelayCommand, IWireRecord
        where TResult : class
    {
        Add<RelayCommand, TCommand>(TCommand.Kind);
        Add<RelayCommandResult, RelayCommandResult<TResult>>(TCommand.Kind + ".result");
        Add<CommandOutcome<TResult>, CommandOutcome<TResult>.Success>("success");
        Add<CommandOutcome<TResult>, CommandOutcome<TResult>.Error>("error");
    }

    public void RegisterRpcPayload<TPayload>(string name)
        where TPayload : RpcPayload => Add<RpcPayload, TPayload>(name);

    public void RegisterRpc<TPayload, TResult>(string name)
        where TPayload : RpcPayload
        where TResult : RpcResult
    {
        RegisterRpcPayload<TPayload>(name);
        Add<RpcResult, TResult>(name + ".result");
    }

    public void RegisterRpcResultCase<TResult, TCase>(string suffix)
        where TResult : RpcResult
        where TCase : TResult
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(suffix);
        _cases.Add((typeof(TResult), typeof(TCase), suffix));
    }

    public void RegisterCommandStatus<TPayload, T>(string name)
        where TPayload : RpcPayload
    {
        RegisterRpc<TPayload, CommandStatus<T>>(name);
        RegisterRpcResultCase<CommandStatus<T>, CommandStatus<T>.NotFound>("notFound");
        RegisterRpcResultCase<CommandStatus<T>, CommandStatus<T>.Ongoing>("ongoing");
        RegisterRpcResultCase<CommandStatus<T>, CommandStatus<T>.Success>("success");
        RegisterRpcResultCase<CommandStatus<T>, CommandStatus<T>.Expired>("expired");
        RegisterRpcResultCase<CommandStatus<T>, CommandStatus<T>.Error>("error");
    }
}
