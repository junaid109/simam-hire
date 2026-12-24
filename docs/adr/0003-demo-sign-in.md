# ADR 0003: Demo sign-in locally, an identity provider in production

*Built by Junaid Malik · Simam Digital*

**Status:** accepted, December 2026

## Context

The app has four roles: customer, counter, depot manager and administrator. To try it, or to test it, you need to sign
in as each. Storing passwords for demo accounts in a public repository is wrong, and building password handling that a
real hire firm would never use is wasted work: they already have Microsoft Entra ID or another OpenID Connect
provider.

## Decision

- Cookie authentication, with the role, depot and customer account as claims.
- When `Auth:DemoSignIn` is `true` (only in `appsettings.Development.json`), `/sign-in` lists the seeded demo
  people and signs you in as the one you pick. No passwords exist anywhere.
- With the setting off, the demo page offers nothing and the POST returns 404. A deployment adds an OpenID Connect
  handler and maps the provider's groups to the four roles. The `ops.Users` table still holds the role, depot and
  customer link.

## Consequences

- Anyone running the app locally can see every screen in under a minute.
- The integration tests sign in through the same page, so the cookie, claims and role checks are tested for real.
- The production identity provider is not wired up yet. That's a deliberate gap, recorded here.
