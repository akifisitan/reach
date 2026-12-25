using FluentValidation;
using Reach.Relay;

namespace Reach.Module.Toolkit.ResultStore.Sqlite;

public sealed record SqliteResultStoreOptions<TResult>
    where TResult : RelayCommandResult
{
    public required string TableName { get; set; }
    public required TimeSpan StalenessThreshold { get; set; }
}

public sealed class SqliteResultStoreOptionsValidator<TResult>
    : AbstractValidator<SqliteResultStoreOptions<TResult>>
    where TResult : RelayCommandResult
{
    public SqliteResultStoreOptionsValidator()
    {
        RuleFor(x => x.TableName).NotEmpty();
        RuleFor(x => x.StalenessThreshold).GreaterThan(TimeSpan.Zero);
    }
}
