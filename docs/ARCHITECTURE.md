# Architecture and decisions

![Meridian SSO architecture](images/architecture.svg)

## The merger problem

Atlas and Beacon become members of Meridian Group. A person needs one sign-in experience across both companies, while each company's functions and records remain independent. Authentication is centralized; application authorization and data ownership remain local.

## Components and boundaries

| Component | Role | Stores | Credentials it holds |
|---|---|---|---|
| IdentityHost, port 5100 | OpenID Provider / OAuth authorization server | Identity users, hashed passwords, clients, authorization/token records | Password hashes, client-secret hashes, temporary signing/encryption keys |
| Atlas.Projects, port 5101 | Confidential OIDC relying party | Its own projects keyed by validated subject | Its own development client secret, cookie protection keys |
| Beacon.Benefits, port 5102 | Separate confidential OIDC relying party | Its own benefit claims keyed by validated subject | Its own development client secret, cookie protection keys |
| Company.Shared | Reusable UI and OIDC client setup, compiled into each process | No database and no runtime service | No shared key ring |

The apps do not reference one another. They share a code library, not a database or authentication cookie. No cross-company endpoints, token forwarding, shared business models, or application-to-application calls exist. A link to another app is navigation only.

```mermaid
flowchart TB
    Browser[User browser: three independent cookies]
    subgraph Identity[Central identity boundary]
        IdP[Meridian Identity\nASP.NET Core Identity + OpenIddict]
        Users[(identity.db\nUsers / clients / grants)]
        IdP --> Users
    end
    subgraph Atlas[Atlas boundary]
        A[Atlas Projects\nConfidential client: atlas]
        DB_A[(atlas.db\nProjects / OwnerSubject)]
        A --> DB_A
    end
    subgraph Beacon[Beacon boundary]
        B[Beacon Benefits\nConfidential client: beacon]
        DB_B[(beacon.db\nClaims / OwnerSubject)]
        B --> DB_B
    end
    Browser -->|Visit / local session| A
    Browser -->|Visit / local session| B
    Browser -->|Central login / SSO session| IdP
    A -. Code + PKCE verifier + client authentication .-> IdP
    B -. Code + PKCE verifier + client authentication .-> IdP
    style Identity fill:#eaf0fb,stroke:#285ac0
    style Atlas fill:#e9f6f3,stroke:#087f75
    style Beacon fill:#f0edfa,stroke:#6653b4
```

## Why this design

- **OIDC rather than custom SSO.** An ID token communicates authenticated identity; OAuth alone is not a login protocol. OpenIddict handles protocol validation, signing, token storage, and one-time code redemption. Microsoft's OIDC middleware validates the identity token before creating a local cookie.
- **Confidential server-rendered clients.** No JavaScript token store, SPA token handling, or browser bearer-token forwarding. Code redemption happens between the app backend and the identity server. Tokens are discarded after authentication (`SaveTokens = false`), because no downstream API is needed.
- **Separate local sessions.** Cookie names, key directories and Data Protection application names differ. The central session creates convenience; it does not grant access to another app's records. A copied Atlas cookie fails in Beacon, even if renamed.
- **Stable identity.** Each app trusts one configured issuer and uses its validated `sub` for ownership. Conceptually, identity is `(iss, sub)`. If multiple issuers are introduced, persist both fields and enforce a composite key. Do not link accounts by matching email addresses.
- **Separate persistence.** Three SQLite files make the separation visible and keep the demo portable. Production isolation requires separate database identities and operating-system/service boundaries; files on one development account are not a hostile-tenant sandbox.
- **Small deployable units.** Three hosts, a narrow shared library, and real HTTP integration tests. Additional repositories or microservices would add operational overhead without solving an assessment requirement.

## Integrating the two pre-existing directories

The demo seeds one canonical identity directory. In a real merger, the central IdP should broker both existing corporate identity providers, retain MFA and lifecycle controls, and issue a common trusted identity to each app. Reconcile accounts through verified ownership and administrative review. Keep an audited mapping from each legacy `(issuer, subject)` to a canonical person; never silently merge two accounts because their email fields match. Give each app its own entitlements and provisioning/deprovisioning workflow. Successful SSO does not imply every user is entitled to every company application.

## Logout and availability

Local sign-out affects only the selected app. **End SSO session** clears that app and, after confirmation, the central identity cookie. It intentionally does not claim immediate global logout: the other app's existing 30-minute session survives. Production global sign-out needs coordinated back-channel logout/session revocation and revalidation. Central Identity downtime blocks new sign-ins; existing local app sessions continue until expiry.

## References

- [Microsoft: confidential OIDC web authentication with code flow and PKCE](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-oidc-web-authentication?view=aspnetcore-10.0)
- [OpenIddict: ASP.NET Core integration and HTTPS requirement](https://documentation.openiddict.com/integrations/aspnet-core.html)
- [OAuth 2.0 security best current practice, RFC 9700](https://www.rfc-editor.org/rfc/rfc9700.html)

See [the protocol sequence](OAUTH-FLOW.md), [security scope](SECURITY.md), and [demo walkthrough](DEMO.md).
