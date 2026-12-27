# Security notes

## Threat model

`Trysac.MsbuildBinlogAnalyzer` reads one local file and produces text or JSON. It opens no network connection and starts no process.

Defended:

- **Oversized input**: `AnalyzerOptions.MaxFileBytes` (default 1 GiB) rejects logs that are too large with `file_too_large`; `BuildModel.MaxEntries` (2,000,000) caps each collection of a model.
- **Non-binlog input**: the file must start with the gzip signature before it is opened by the reader; anything the reader rejects becomes `not_a_binlog`.
- **Deep nesting**: the log tree is walked with an explicit stack, so deep project nesting cannot overflow the call stack.
- **Long messages**: error messages are truncated to 200 characters.
- **Unreadable files**: I/O failures become `file_unreadable` or `file_not_found` errors.

Not defended:

- **Malicious but valid logs**: the content of a log is trusted beyond its structure; the tool does not verify that the build it describes happened.
- **Resource use below the limits**: a log just under the size limit is fully parsed in memory; no time or memory budget is enforced.
- **Output content**: target, project and warning text from the log is written to the output unchanged except for the length limit.
- **Supply chain**: a compromised NuGet package, SDK or CI action. Mitigation in the project: a single runtime dependency (MSBuild.StructuredLogger), packages pinned in `packages.lock.json` restored in locked mode, `dotnet list package --vulnerable` and OSV-Scanner in the gates, Dependabot, actions pinned by commit SHA, the SDK pinned in `global.json`.
- **Leaked secrets**: `gitleaks` runs in the local gates and in CI; `.env` files are git-ignored.

## Publishing

Releases are git tags; publishing to nuget.org needs an account and an API key, which are never stored in the repository. The package is not published.

To report a vulnerability, see [SECURITY.md](../SECURITY.md).
