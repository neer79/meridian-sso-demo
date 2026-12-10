# Meridian SSO Demo

Two independent .NET applications, one company identity. Built for a post-merger scenario: a user signs in to either company, then enters the other through Single Sign-On while each company's data and features remain separate.

**Atlas Projects** manages projects. **Beacon Benefits** records benefit claims. **Meridian Identity** supplies the shared sign-in using OpenID Connect Authorization Code + PKCE.

![Architecture and trust boundaries](docs/images/architecture.svg)

## Run in minutes

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), available ports **5100–5102**, and internet access for the initial NuGet restore. No Docker, Node, external database, cloud subscription or paid identity license is needed.

Windows, from the repository root in PowerShell:

```powershell
./scripts/start.ps1
```

macOS/Linux, from a Bash shell (requires `curl` for readiness checks):

```bash
bash scripts/start.sh
```

Both launchers build the solution, start all three hosts, seed separate SQLite databases, report readiness and stop the owned processes when interrupted. Press Ctrl+C to stop.

| Application | Local URL | Demo feature |
|---|---|---|
| Atlas Projects | [localhost:5101](http://localhost:5101) | Create and view your projects |
| Beacon Benefits | [localhost:5102](http://localhost:5102) | Submit and view your benefit claims |
| Meridian Identity | [localhost:5100](http://localhost:5100) | Central login and OIDC discovery |

Demo users: `alice@meridian.example` and `bob@meridian.example`.

Password for both: **`Meridian!Demo2026`**. These are intentionally published, disposable local demo accounts.

1. Open Atlas and select **Continue with Meridian**. Sign in as Alice.
2. Open Beacon in the **same browser profile**, then select **Continue with Meridian**. No second password is requested.
3. Compare **Your session** in both apps: same issuer and subject, different client IDs. Each app has its own records.
4. Create a project and a claim. Open a private browser window as Bob to verify user-level isolation.

Start each login from the app's home page. Do not copy an in-progress login/callback URL between browsers: state, nonce, cookies and antiforgery tokens are bound to the original browser session.

For a full demonstration including logout, see [the reviewer walkthrough](docs/DEMO.md).

## Architecture

- Three separate ASP.NET Core hosts and three SQLite databases.
- ASP.NET Core Identity + **OpenIddict 7.10.1** provide the local OpenID Provider; Microsoft's standard OIDC handler implements each confidential client.
- Authorization Code + **PKCE S256**, distinct client registrations and secrets, exact callback allowlists, state/nonce validation, and one-time authorization codes.
- Separate encrypted app cookies, cookie key directories and Data Protection application names. Tokens are discarded after authentication; no JavaScript token storage or cross-app token forwarding.
- Each app obtains the same validated canonical subject, then independently scopes all data reads/writes to that user. No shared business data, cross-app API calls, or shared database connections.
- A small Razor Class Library shares presentation and OIDC configuration. It does not share runtime sessions, key rings, database models or application services.

Read [architecture and merger migration decisions](docs/ARCHITECTURE.md), [the OAuth/OIDC sequences](docs/OAUTH-FLOW.md), and [the security scope and production path](docs/SECURITY.md).

**Local demo boundary:** HTTP loopback, disposable credentials, SQLite `EnsureCreated`, and ephemeral IdP signing keys are explicit development choices. All hosts require `Development` and refuse an unconfigured production launch. Production needs HTTPS, protected persistent keys, proper secret management, MFA/federation, database/service isolation and lifecycle controls. The demo does not claim production readiness or full protocol certification.

## Build and verify

Stop the running demo first: integration tests own ports 5100–5102 and use fresh temporary databases.

```text
dotnet restore MeridianSso.sln
dotnet build MeridianSso.sln --configuration Release --no-restore
dotnet test MeridianSso.sln --configuration Release --no-build
dotnet list MeridianSso.sln package --vulnerable --include-transitive
```

The test fixture launches the actual three hosts and exercises real HTTP redirects and protocol endpoints; it does not mock authentication.

| Automated coverage | Expected result |
|---|---|
| Atlas → Beacon and Beacon → Atlas | One password, matching issuer/subject, distinct clients |
| Anonymous JSON endpoints | 401, no login HTML |
| Atlas cookie renamed and presented to Beacon | Rejected |
| Created project with overposted owner | Ownership comes from server identity; Bob cannot see Alice's project |
| Project requested from Beacon | Endpoint absent; no cross-company access |
| Missing antiforgery token / negative claim amount | Rejected / no record created |
| Local logout | Own session ends; other app and central SSO remain active |
| Unregistered callback or missing PKCE | Authorization rejected |
| Wrong client, wrong verifier, reused code | Token redemption rejected |

The GitHub Actions workflow performs restore, Release build, integration tests and dependency auditing on Windows and Linux. Test results are uploaded as workflow artifacts. See [verification notes](docs/VERIFICATION.md) for the local result.

## Repository layout

```text
src/
  IdentityHost/       Identity users, OpenIddict endpoints, two client registrations
  Atlas.Projects/     Project domain, SQLite context, protected project workspace
  Beacon.Benefits/    Benefit domain, SQLite context, protected benefit workspace
  Company.Shared/    OIDC setup, account actions, shared Razor pages, layout and CSS
tests/
  MeridianSso.Tests/  Integration tests with isolated temporary data and real hosts
docs/                Architecture SVG, Mermaid sequences, security, demo and verification
scripts/             Windows and Bash launchers
.github/             CI workflow and dependency update configuration
```

Runtime databases, logs, keys and build artifacts are ignored and excluded from the source submission. Data persists across normal demo restarts. To reset it, stop the hosts and remove the specific host's `App_Data` folder; see the walkthrough for details.

The repository is temporarily public for assessment review, with a return to private access scheduled for **13 December 2026 at 3:40 PM IST**. During the public review window, no GitHub account is needed to browse the source or use **Code → Download ZIP**. After private access is restored, repository access requires an accepted collaborator invitation and a GitHub account. Downloaded source copies remain available to their recipients.
