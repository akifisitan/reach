# TextTools

Standalone CLI-only module with five composable text transformation subcommands. Requires no local server or remote agent daemon.

## Architecture

- `TextToolsCliCommand` registers the `text` root command and attaches five child commands (`json-format`, `base64-encode`, `base64-decode`, `url-encode`, `url-decode`).
- Each subcommand dispatches a `CliCommandPayload` directly to its `CliCommandHandler` without invoking `IRpcClient`, relay commands, or persistence.
- `TextCommandRunner` reads either the optional positional argument or redirected `stdin`, runs `ITextTransformer`, writes only the transformed text to `stdout`, and writes errors to `stderr` with exit code `1`.
- Because `IConsoleWriter` in `Reach.Cli.Abstractions` only exposes `WriteLine` to `stdout`, this module defines an internal `ITextIo` backed by `Console.In`, `Console.Out`, and `Console.Error` so piped commands stay clean and testable.

## Commands

```
reach text json-format '{"b":1,"a":2}'
reach text base64-encode "hello world"
reach text base64-decode "aGVsbG8gd29ybGQ="
reach text url-encode "a b&c=d"
reach text url-decode "a%20b%26c%3Dd"
```

Composable pipe examples (no daemons needed):

```
reach text json-format '{"b":1,"a":2}' | reach text base64-encode | reach text base64-decode
reach text url-encode "hello world" | reach text url-decode
```

## Registration

Hosting calls `module.AddExampleTextToolsModule()` from `AddReachModules(host)`. Only the CLI registers the text commands, handlers, and transformation services. The module needs no wire JSON context.

## Limitations

- `LocalCliExecutor` still constructs the full CLI host (including logging configuration and message graph validation) before invoking CLI-only handlers. A lighter CLI-only execution path would reduce startup overhead for local utility commands.
- `IConsoleWriter` does not expose raw `Write`, `stdin`, or `stderr`, so `TextTools` uses its own `ITextIo` abstraction.
- `base64-decode` expects valid UTF-8 text after decoding; arbitrary binary payloads are rejected.
- `url-encode` uses `Uri.EscapeDataString` (RFC 3986 percent-encoding, spaces become `%20`, not `+`).
