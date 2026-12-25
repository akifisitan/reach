using FluentValidation;

namespace Reach.Module.Toolkit.ResultStore.Sqlite;

public sealed record SqliteResultStoreOptions<TResult>
    where TResult : class
{
    public required string TableName { get; set; }
    public required TimeSpan StalenessThreshold { get; set; }
}

public sealed class SqliteResultStoreOptionsValidator<TResult>
    : AbstractValidator<SqliteResultStoreOptions<TResult>>
    where TResult : class
{
    public SqliteResultStoreOptionsValidator()
    {
        RuleFor(x => x.TableName).NotEmpty();
        RuleFor(x => x.StalenessThreshold).GreaterThan(TimeSpan.Zero);
    }
}
