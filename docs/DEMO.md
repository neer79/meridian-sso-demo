# Five-minute reviewer walkthrough

Start with the [README](../README.md) setup commands. Keep all three hosts running and use one browser profile. Always use `localhost`, not `127.0.0.1`, so the issuer and registered callbacks match.

1. Open [Atlas](http://localhost:5101), choose **Continue with Meridian**, and notice the browser moves to the central sign-in at port 5100.
2. Use `alice@meridian.example` and `Meridian!Demo2026`. Atlas shows Alice's project board. Create a project to demonstrate real persistence.
3. Choose **Open Beacon**, then **Continue with Meridian**. The top-level OIDC redirect completes without another password prompt. Alice now sees benefit claims, not her Atlas projects.
4. Compare **Your session** in each app. The issuer and subject match; client IDs differ (`atlas` / `beacon`). Create a claim in Beacon and confirm it never appears in Atlas.
5. Open a separate private browser window and sign in as `bob@meridian.example`, using the same demo password. Bob sees his own seeded records, not Alice's. Separate browser profiles are necessary because the central browser session identifies one person at a time.
6. On Atlas's **Your session**, choose **Sign out of Atlas**. Beacon remains signed in. Returning to Atlas through **Continue with Meridian** uses the still-active central session.
7. Choose **End SSO session** in an app, then confirm on Meridian Identity. That app and the central session end. The other app's existing local session remains until its own logout or 30-minute expiry. A new login from the signed-out app requires a password.

Repeat from a new private window with Beacon first to demonstrate bidirectional SSO.

## Useful endpoints

| URL | Expected behavior |
|---|---|
| `http://localhost:5100/.well-known/openid-configuration` | Standard provider discovery and JWKS link |
| `http://localhost:5101/api/me`, `http://localhost:5102/api/me` | Identity information with own app session; 401 when anonymous |
| `http://localhost:5101/api/projects` | Current user's Atlas records only |
| `http://localhost:5102/api/claims` | Current user's Beacon records only |
| `/health` on each host | Readiness response for launch script and tests |

The app APIs deliberately accept their own session cookie only. They do not accept tokens issued to another application. API POST business operations are represented by the protected Razor forms; the JSON endpoints are read-only.

## Troubleshooting

- **Ports in use:** stop the existing launcher with Ctrl+C; do not run tests while the demo is running. The test fixture deliberately refuses occupied ports.
- **Sign-in failed after a restart:** begin a fresh sign-in from the app. Development IdP keys change on restart.
- **Missing .NET SDK:** install the .NET 10 SDK, then rerun the launcher. No Docker, Node or database server is required.
- **Restore failed:** NuGet internet access is required on the first build. This environment required normal network approval for package downloads.
- **Locked out / 429:** wait five minutes for account lockout or one minute for IP rate limiting. Do not repeatedly submit guessed credentials.
- **App logs:** `src/<host>/App_Data/stdout.log` and `stderr.log` when using a launcher.
- **Need fresh seed data:** stop the hosts, remove only the desired host's ignored `App_Data` directory, and restart. This discards local demo records and keys.
