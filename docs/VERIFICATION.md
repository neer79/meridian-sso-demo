# Verification record

Verified locally on **10 December 2026** using Windows x64, .NET SDK 10.0.405 and .NET runtime 10.0.16.

| Check | Result |
|---|---|
| Release build | Passed, zero warnings and zero errors |
| Integration tests | **10 passed, 0 failed, 0 skipped** |
| Local launch script | Three services reached HTTP 200 readiness |
| Shared CSS and app login pages | Served HTTP 200; desktop layouts inspected |
| Real browser app sessions | Atlas and Beacon dashboards observed with seeded identities |
| Dependency audit | No known vulnerable packages reported, including transitive dependencies, in all five projects |

The tests start the actual provider and both apps on their own processes with fresh temporary SQLite databases. They cover both SSO directions; anonymous APIs; cookie isolation; same-subject/different-client identity; cross-user and cross-company record boundaries; overposting; CSRF; amount validation; local logout; central logout; expired/invalid login form recovery; redirect allowlisting; PKCE; client binding; and authorization-code replay.

Browser review identified a poor experience when a login form or authorization URL is reused across sessions. Login CSRF failures now remain HTTP 400 but render explicit links to begin a fresh protected flow. Reusing an in-flight authorization URL across browser profiles is unsupported because correlation and nonce cookies must stay in the original profile. The IdP CSP explicitly permits redirects from form submissions to both registered relying-party origins. Authenticated visits to the central login resume the requested local authorization route.

GitHub Actions is configured for Windows and Linux. Local verification is on Windows; cloud CI results must be read from the actual workflow run before asserting Linux or GitHub CI success. No hosted internet deployment or formal OIDC conformance certification is claimed.
