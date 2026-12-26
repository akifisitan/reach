# LogSearch

With both daemons running, submit one search. Reuse its correlation ID in later CLI calls, even after restarting the local server.

```sh
reach logsearch start --query error
reach logsearch status --correlation-id <id>
reach logsearch results --correlation-id <id>
```

The agent reads [sample.txt](sample.txt) beside its executable. It searches each line for a case-insensitive substring, counts every match and returns the first 100 matching lines with their original line numbers. The bundled example finds two matches on lines 2 and 4.

The local server stores the result in SQLite. Only `start` sends a remote command. Two local RPCs read the same row.

- `status` prints the total lines scanned and number of matches.
- `results` prints the matching lines and how many of the matches fit in the response.

Both commands return immediately. While the job is pending, they print `Ongoing`. Check again later with the same ID.

Pending and successful queries exit with code 0, including searches with zero matches. A blank query, an unknown ID or a failed job returns code 1. A missing sample file causes an immediate remote error. Unexpected read errors use the agent's retry policy.
