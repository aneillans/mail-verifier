# mail-verifier
Mail Verification Toolkit

## Running with docker compose

Copy `.env.example` to `.env` and set `POSTGRES_PASSWORD` and `OIDC_CLIENT_SECRET`. Compose refuses to start until both are set.

## Verification settings (`Smtp` section)

| Setting | Default | Purpose |
| --- | --- | --- |
| `EhloHost` / `MailFromAddress` | `mailverifier.local` / `verify@<EhloHost>` | Identity used in the SMTP probe |
| `MaxParallelSessions` | 10 | SMTP sessions open at once |
| `MaxRecipientsPerSession` | 20 | `RCPT TO` probes sent over one connection to an MX host |
| `ConnectionLimits:<domain>` | Microsoft defaults | Max concurrent sessions for an MX host or recipient domain suffix (e.g. `Smtp__ConnectionLimits__google.com=3`) |
| `DefaultConnectionLimitPerMxHost` | 5 | Limit for MX hosts without a rule (0 = unlimited) |
| `MaxMxHostsToTry` | 3 | MX hosts tried, by preference, before a connection error is recorded |
| `CatchAllDetection` | true | Probe a random address; accepting domains are flagged "at risk", reason "Catch-all domain" |
| `DnsCacheMinutes` | 30 | MX lookup cache lifetime |
| `CommandTimeoutMs` | 10000 | Timeout for connect and each SMTP command |

## At-risk rules (`Verification` section)

A verified address is flagged "at risk" when any of these applies. The job page lists each reason.

- Catch-all domain, or a match on the soft-failure list.
- Never-send domain: dead or legacy mail services whose old mailboxes get recycled into spam traps (eyou.com, yahoo.com.cn, live.cn and others; subdomains match too). The built-in list, with sources and what was left out, is in `Models/NeverSendDomainList.cs`.
- Role mailbox: the whole local part is a role name (abuse, info, postmaster, noreply, test, ...).
- Trap or role name inside the local part (abuse, spam, honeypot, postmaster, noreply, ...). Short names (trap, nobody, bounce) only match as a separate word, so `strapline` passes.
- "test" in the local part, except in ordinary words (latest, contest, protest, greatest, testimony, ...).
- Scraped address: the local part is a web address (starts `www.`, or has `.com`, `.net`, `.org`, `.info` or `.biz` as a part).
- Keyboard mash: asdf, qwer, zxcv, qazwsx, five keys in a row on one keyboard row, or one letter four times running.

| Setting | Purpose |
| --- | --- |
| `AdditionalCommonMailboxNames` | Extra role names, matched against the whole local part |
| `AdditionalNeverSendDomains` | Extra never-send domains (e.g. `Verification__AdditionalNeverSendDomains__0=example.cn`) |

## Health checks

- `GET /healthz/live` – process is up.
- `GET /healthz` – database reachable and the verification queue is running.
- `dotnet MailVerifier.Web.dll --healthcheck` – probes `/healthz` from inside the container (used by the Dockerfile and compose `HEALTHCHECK`, since the chiseled image has no curl).

## Tests

```bash
dotnet test
```

The Postgres integration test starts a `postgres:18-alpine` container through Testcontainers, so it needs Docker or Podman. With rootless Podman, enable the socket and point Testcontainers at it:

```bash
systemctl --user enable --now podman.socket
export DOCKER_HOST=unix://$XDG_RUNTIME_DIR/podman/podman.sock
```
