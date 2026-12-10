# Security scope and production path

This is a runnable assessment demo, not a production identity product. All hosts refuse to start outside the `Development` environment, so an accidental default production launch cannot silently use demo secrets or HTTP. The protocol stack comes from OpenIddict and Microsoft's OIDC middleware; custom code is limited to application login, first-party claims, and data ownership.

## Implemented

- OIDC Authorization Code + PKCE; one-minute, single-use codes; exact callback allowlists and distinct confidential clients.
- Framework ID-token validation (signature, issuer, audience, nonce and expiry) and callback state/correlation protection.
- Separate app cookies, key directories, Data Protection application discriminators and SQLite data files. HttpOnly session cookies, 30-minute fixed app lifetime and four-hour central lifetime.
- No saved tokens or browser JavaScript credentials. No CORS grants, cross-app API calls, application bearer-token acceptance, refresh tokens or user-controllable return URLs in clients.
- Identity password hashing, generic login errors, lockout after five failed attempts for five minutes, plus ten login POSTs per IP per minute. Rate limiting is per-process and intentionally excludes login page GETs.
- Server-derived ownership from validated `sub`; clients cannot set `OwnerSubject`. Every business data read is scoped to the current subject. Separate applications have separate entities and endpoints.
- Razor antiforgery validation, output encoding, server-side input validation, SQL parameters through EF Core, no-store responses, restrictive CSP, anti-framing, `nosniff` and no-referrer headers.
- Automated negative tests for redirect allowlist, PKCE, client/code binding, code replay, CSRF, invalid claim amounts and session/data isolation. Warnings-as-errors and dependency auditing during restore.

## Deliberate local exceptions

| Demo choice | Production replacement |
|---|---|
| `http://localhost:5100..5102`; SecurePolicy SameAsRequest; metadata HTTPS check relaxed | Distinct HTTPS company domains, TLS on all hops, Secure cookies (prefer `__Host-`), HSTS; remove transport overrides |
| Disposable demo credentials documented in the README and development client secrets in source | Remove seeded users and known secrets; use independently rotated secrets or private-key JWT client authentication; vault-backed secrets |
| Ephemeral IdP signing/encryption keys | Persisted, protected keys/certificates with documented rotation, recovery and JWKS overlap |
| Data Protection keys as local files | Protect keys at rest; isolated service identities/key stores, least-privilege ACLs and durable key management |
| Three databases under one developer OS account | Separate database users, network restrictions, service accounts, backups, encryption and audited authorization |
| `EnsureCreatedAsync()` and development seeds | Reviewed EF Core migrations with deployment automation; never use EnsureCreated to evolve production schema |
| All seeded users may use both first-party apps | App-specific entitlements, central lifecycle management and deprovisioning; enforce authorization independently of authentication |
| Local and central logout with independent app expiry | Coordinated back-channel logout/session revocation if immediate group-wide logout is required |
| Minimal custom IdP login | Operated enterprise IdP with federation, MFA, phishing-resistant authentication, account recovery, session policies and fraud detection |
| In-memory rate limiting and small demo data | Distributed rate limits, capacity controls, pagination, monitoring, security events and incident response |

Localhost ports are not cookie isolation boundaries: browsers send host cookies across ports. Distinct names and encryption purposes prevent acceptance by another app here; production should use distinct HTTPS hostnames, host-only cookies and independently privileged processes. SameSite is a CSRF aid, not a substitute for anti-forgery validation.

The IdP signing keys change on restart. An in-flight authorization flow may fail and should be restarted from the application. Existing app sessions remain valid independently. Central logout is explicitly not immediate global logout. The demo has no administrative UI, password reset, self-registration, email delivery, MFA, full OIDC conformance claim, or hosted production deployment.

## Before internet exposure

Replace the local IdP with a properly operated provider or harden the host with the controls above, then remove the Development-only guard deliberately as part of a reviewed deployment. Do not simply expose these localhost ports on a public interface. Trusted issuer, client registrations, callback URLs, logout URLs, secrets, proxy trust, CSP and cookies must be configured together. Use RP-initiated logout with ID-token hints or equivalent provider requirements and audited session revocation.

Do not include `App_Data`, passwords, real client secrets, signing certificates, logs, cookies, or tokens in submissions. The source ZIP and GitHub repository exclude all runtime artifacts. The documented passwords and client secrets are disposable demo values only.
