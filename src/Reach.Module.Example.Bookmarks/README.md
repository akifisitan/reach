# Bookmarks

Local SQLite persistence and custom RPC result unions across four ordinary local RPCs.

## Architecture

- `BookmarksCliCommand` registers the `bookmarks` root command and attaches four child commands (`add`, `get`, `list`, `remove`).
- Each subcommand invokes a distinct local RPC (`example.bookmarks.add`, `example.bookmarks.get`, `example.bookmarks.list`, `example.bookmarks.remove`).
- `add`, `get`, and `remove` return custom discriminated `RpcResult` unions (`Success` / `AlreadyExists` / `InvalidInput`, `Found` / `NotFound`, `Removed` / `NotFound`) registered via `WithRpcResultCase`. `list` returns a concrete `BookmarkListResult`.
- `SqliteBookmarkStore` uses `Reach.Infra.Persistence` (`DbConnectionFactory`, `IDbInitializable`) with Dapper.AOT and stores rows in a dedicated `bookmarks` table inside the local profile SQLite database (`db/reach.db`).
- An invariant uppercase key enforces case-insensitive uniqueness, lookup, and ordering. The original name is preserved for display.
- `BookmarkValidator` accepts only absolute `http` and `https` URLs with a non-empty host.

## Commands

```
reach bookmarks add --name docs --url https://example.com
reach bookmarks get --name docs
reach bookmarks list
reach bookmarks remove --name docs
```

Requires the local server (`reach serve`) to be running.

## Registration

Hosting calls `module.AddExampleBookmarksModule()` from `AddReachModules(host)`. The local server registers the validator and SQLite store. Only the local server creates the bookmarks table. The CLI registers the root command and four subcommands.

## Limitations

- No update or rename command. Adding an existing name (case-insensitively) returns `AlreadyExists` without modifying the stored URL.
- No pagination or filtering on `list`.
