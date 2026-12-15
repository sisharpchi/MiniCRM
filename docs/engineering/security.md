# Security review for the pilot

Use this as a threat and verification list. Nothing here is an audit result. Reference [OWASP multi-tenant guidance](https://cheatsheetseries.owasp.org/cheatsheets/Multi_Tenant_Security_Cheat_Sheet.html) and [ASP.NET Core antiforgery guidance](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery).

| Boundary | Control | Evidence needed |
| --- | --- | --- |
| Browser → host | HTTPS, Secure HttpOnly SameSite=Lax host-only auth cookie, short idle expiry, logout invalidation, Identity lockout, generic credential failures. No wildcard credentialed CORS | Bad credentials, expired session and logout tests. Protected APIs return 401 |
| Browser mutations | Explicitly validate paired cookie and CSRF token header on every unsafe JSON action. Renew on auth changes. Enforce same origin | Missing, stale and alternate-origin requests fail before writes |
| Account → workspace | Derive subject from session, verify persisted role for each operation, scope nested IDs, recheck before external side effects | Two-tenant suite including cursors, role changes and stale tabs. Zero foreign writes or provider calls |
| Join and removal | Generate 32 random bytes for codes, store only a digest, bounded lifetime, private sharing, single redemption, owner revocation | Concurrent redemption grants one membership. Removal ends access despite valid login |
| Provider → host | Separate bounded webhook, verify secret and active connection, deduplicate in PostgreSQL | Invalid secret, duplicate, replay after restart and simultaneous capture tests |
| Untrusted text | Plain text output, no raw HTML, bounded body and field sizes, parameterized database access, restrictive content policy | Script-like names and notes render as literal text. Model instructions cannot cause writes |
| Abuse and cost | Suggested login limit 5 failures per account per 15 minutes plus IP throttling. Bound join attempts, webhook by connection and AI by workspace. Back off legitimate clients with 429 | Load and quota races exercise a real limit. Check proxy forwarding only from trusted hosts |
| Credentials and telemetry | Protect bot tokens at rest. Keep database password, AI key, webhook secrets and key ring out of Git, images, URLs in logs, exceptions, proxy traces and screenshots | Inspect synthetic traces across failures. Rotate a test key and restore protected data |

## Pilot decisions

Keep registration restricted to pilot participants through an operator-managed email allowlist with verified ownership before activation. Verify staff identity before sharing a join code. Define owner recovery through an independently verified business contact. Do not grant production access through a support shortcut. Use unique service credentials, minimal database privileges and a separate migration identity. Disable developer exception pages and public debug tools.

**Stop rollout** on cross-workspace access, exposed credentials, wrong recipient, unconfirmed send or unrecoverable data. Disable affected integration or route, preserve content-free evidence, notify the designated incident owner through the agreed process and follow [recovery](operations.md). Record timing, scope and mitigations privately. Review notification obligations with the business.
