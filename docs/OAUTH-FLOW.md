# OpenID Connect and OAuth 2.1 flow

OAuth delegates access to resources. **OpenID Connect adds authentication** with an ID token, `openid` scope, subject identifier, issuer and client audience. This demo needs authentication only; there is no app-to-app resource authorization.

As checked on 10 December 2026, [OAuth 2.1 is an active IETF Internet-Draft](https://datatracker.ietf.org/doc/draft-ietf-oauth-v2-1/), not a final RFC. The demo follows its code-flow security direction (PKCE, exact redirect registration, no implicit or password grant). It is not a claim of complete OAuth 2.1 or OIDC certification. Loopback HTTP is an explicit local demonstration exception; production requires HTTPS.

## First login: Atlas

```mermaid
sequenceDiagram
    autonumber
    actor User
    participant Browser
    participant Atlas as Atlas backend (client: atlas)
    participant IdP as Meridian Identity
    participant Store as identity.db

    User->>Browser: Open Atlas; Continue with Meridian
    Browser->>Atlas: GET /account/login
    Atlas->>Atlas: Generate state, nonce, verifier; S256 challenge
    Atlas-->>Browser: Redirect to /connect/authorize
    Browser->>IdP: client_id, redirect_uri, scope, state, nonce, challenge
    IdP->>IdP: Validate registration, redirect URI, scopes and PKCE
    IdP-->>Browser: Redirect to central login (no SSO cookie yet)
    User->>Browser: Enter credentials only at Identity
    Browser->>IdP: POST /Login + anti-forgery token
    IdP->>Store: Verify password hash and lockout status
    IdP-->>Browser: Set Meridian identity cookie; resume authorize request
    IdP->>Store: Create short-lived, single-use authorization code
    IdP-->>Browser: Redirect to registered Atlas callback with code + state
    Browser->>Atlas: GET /signin-oidc?code=...&state=...
    Atlas->>Atlas: Validate correlation/state
    Atlas->>IdP: POST /connect/token (code, verifier, client credentials, redirect_uri)
    IdP->>Store: Check client binding, expiry, PKCE; mark code redeemed
    IdP-->>Atlas: Signed ID token (+ protocol access token)
    Atlas->>Atlas: Validate signature, issuer, audience, nonce, expiry
    Atlas-->>Browser: Set Atlas-only session cookie; redirect to dashboard
    Note over Atlas: Tokens discarded after validation; no downstream APIs
```

## Second login: Beacon

```mermaid
sequenceDiagram
    actor User
    participant Browser
    participant Beacon as Beacon backend (client: beacon)
    participant IdP as Meridian Identity
    User->>Browser: Open Beacon; Continue with Meridian
    Browser->>Beacon: GET /account/login
    Beacon-->>Browser: New code-flow request with its own state, nonce, PKCE
    Browser->>IdP: /connect/authorize + central identity cookie
    IdP->>IdP: Existing SSO session recognizes same subject
    Note over Browser,IdP: No password prompt
    IdP-->>Browser: New code bound to Beacon and its redirect URI
    Browser->>Beacon: /signin-oidc with code + state
    Beacon->>IdP: Redeem code using Beacon credentials + verifier
    IdP-->>Beacon: ID token with aud=beacon and same sub
    Beacon->>Beacon: Validate token and create its own local session
    Beacon-->>Browser: Beacon cookie + benefits dashboard
    Note over Beacon: Reads only beacon.db; never calls Atlas
```

The reverse direction is identical. SSO is a short top-level redirect through a shared identity session, not copying one app's cookie or token into another.

## Security controls

| Control | Responsibility / location |
|---|---|
| Authorization Code only | `IdentityHost/Program.cs`; no implicit, password, refresh or client-credentials grant enabled |
| PKCE S256 | Both Microsoft OIDC clients generate S256 challenges; provider requires PKCE and validates the verifier |
| Exact redirect URIs | Seeded registrations allow only each app's `/signin-oidc`; no wildcards |
| Confidential clients | Independent client IDs/secrets; OpenIddict authenticates token requests |
| State / correlation | Microsoft's OIDC handler binds the callback to the initiating browser |
| Nonce / signed ID token | OIDC handler checks ID token binding, signature, issuer, audience and lifetime |
| Code lifetime and replay | One-minute lifetime, stored one-time redemption state in OpenIddict |
| Least data | Only `openid profile email`; business records and credentials are excluded from identity tokens |
| Token handling | No tokens in JavaScript, localStorage, links to other apps or persistent app authentication tickets |
| CSRF | Razor Pages tokens on all mutations and login; explicit validation on shared MVC logout actions |

The authorization endpoint allows first-party sign-in without a consent screen. `ConsentTypes.Implicit` means **implicit consent**, not the implicit OAuth grant. Only the authorization-code grant is enabled.

For a real deployment, add HTTPS, managed signing keys, MFA, secure secret storage and lifecycle controls. See [SECURITY.md](SECURITY.md).
