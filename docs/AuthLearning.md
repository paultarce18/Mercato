# Mercato – Authentication & Security Learning Notes

> Authentication, authorisation, JWT, identity management and API security, explained on
> Mercato's own code. For re-reading and interview preparation.
> Companion to `LearningProcess.md`: the security topics of that file (sections 22 and later)
> are collected here and extended, each with a pointer back to the original section.
> The file grows with Phase 4 (own tokens), Phase 5 (Angular), Phase 7 (Keycloak / OIDC) and
> Phase 9 (gateway, service-to-service). Part D shows what is built and what is still to come.

---

# Part A – Concepts

## 1. Two questions that must not be mixed up

| | Authentication | Authorisation |
|---|---|---|
| Question | Who is calling? | May this caller do this, on this data? |
| Failure | **401** Unauthorized: no token, or an invalid one | **403** Forbidden: valid token, not allowed |
| In Mercato | Login, token validation | Roles, policies, ownership checks |

The names of the status codes are misleading: 401 means "not authenticated", 403 means "not
authorised".

From `LearningProcess.md` section 22.1.

## 2. The map: topics, technologies, phases

| Topic | What it answers | Technology in Mercato | Phase |
|---|---|---|---|
| Identity management | Who are the users, where are they stored, how are passwords and roles handled? | ASP.NET Core Identity in the `identity` schema (ADR-035); later Keycloak as a separate identity provider | 4, then 7 |
| JWT | How does the API know the caller without a session on the server? | A signed access token (15 minutes) with claims, and a refresh token (7 days, rotated) | 4 |
| Securing APIs | Who may call which endpoint, on which data? | JWT bearer validation, roles and policies, ownership checks (BR-02), 401/403 as ProblemDetails, HTTPS, secrets outside Git | 4 |
| OAuth 2.0 / OpenID Connect | How does an application get a token from a separate login server? | Keycloak; Authorization Code + PKCE in Angular; client-credentials tokens between services | 7, 9 |
| Frontend | How does the browser application carry and renew the token? | HTTP interceptor, route guards, refresh, redirect to login on 401 | 5 |
| Edge | What is checked before a request reaches a service? | YARP gateway: token validation, rate limiting | 9 |

From `LearningProcess.md` section 22.2.

## 3. JWT

A JSON Web Token is three Base64Url parts separated by dots: `header.payload.signature`.

```
header     { "alg": "HS256", "typ": "JWT" }
payload    { "sub": "<user id>", "role": "Vendor", "vendor_id": "<vendor id>",
             "iss": "mercato", "aud": "mercato-api", "exp": 1796726400 }
signature  computed over header + payload with the signing key
```

| Fact | Consequence |
|---|---|
| The payload is signed, **not encrypted** | Anyone holding the token can read it; no secrets go into it. |
| The API checks signature, issuer, audience and expiry | No database call per request: the token is **stateless**. |
| A stateless token cannot be taken back | Access tokens live for minutes. |
| A **refresh token** is long-lived, stored on the server and replaced on every use | It buys a new access token without a new login, and it can be revoked. Log out = revoke it (FR-ID-03). |
| Each entry of the payload is a **claim** | From Phase 4 `vendorId` and `customerId` come from claims, never from the URL or the body (replaces ADR-030, ADR-032). |

Standard claims: `sub` (subject, the user id), `iss` (issuer), `aud` (audience, who the token
is for), `exp` (expiry), `iat` (issued at), `jti` (unique token id).

From `LearningProcess.md` section 22.3.

## 4. OAuth 2.0, OpenID Connect and JWT are three different things

| Name | What it is |
|---|---|
| OAuth 2.0 | A standard for how a client obtains an **access token** from an authorisation server. Delegated access to an API, not login. |
| OpenID Connect (OIDC) | A layer on top of OAuth 2.0 that adds login: an **ID token** and a standard way to learn who the user is. |
| JWT | Only the token **format** that both usually use. |

"OAuth" in a job description nearly always means OAuth 2.0 with OIDC.

| Flow | Used by | In Mercato |
|---|---|---|
| Authorization Code + PKCE | Browser and mobile applications: the user logs in on the provider's page; the application never sees the password | Angular against Keycloak (Phase 7) |
| Client credentials | One service calling another, no user involved | Service to service (Phase 9) |
| Refresh token | A new access token without a new login | Phases 4 and 7 |

From `LearningProcess.md` section 22.4.

## 5. Why Mercato builds authentication twice

Phase 4 is deliberately **not** OAuth: the API takes e-mail and password itself and issues its
own token. That shows what a token contains, how validation works and why refresh tokens are
rotated. In Phase 7 login moves to Keycloak: the API no longer sees a password and only
validates tokens that somebody else issued. Most companies work the second way.

| | Phase 4: own tokens | Phase 7: identity provider |
|---|---|---|
| Who checks the password | The Mercato API (ASP.NET Core Identity) | Keycloak |
| Who issues the token | The Mercato API | Keycloak |
| What the API does | Issues and validates | Validates only |
| Good | No extra system, everything visible | Single sign-on, MFA, social login and password policy for free; one login for many applications |
| Bad | Every security feature is ours to build and to get right | One more system to run and to understand |

From `LearningProcess.md` section 22.5.

## 6. What .NET full-stack roles ask for

An estimate from job descriptions and enterprise codebases, not a measured ranking:

1. OAuth 2.0 / OIDC concepts: the flows, access vs ID vs refresh token, scopes and claims.
2. JWT bearer authentication in ASP.NET Core: what is validated and where.
3. Authorisation in ASP.NET Core: roles, policies, resource-based checks, multi-tenancy.
4. Microsoft Entra ID (formerly Azure AD) with the MSAL libraries.
5. ASP.NET Core Identity, for applications that store their own users.
6. Another provider: Keycloak, Duende IdentityServer, OpenIddict, Auth0, Okta.
7. Web security basics: OWASP Top 10, CORS, XSS and CSRF, cookies vs tokens in the browser,
   secret management.

Not in Mercato's plan yet, worth adding: Entra ID (only an open question for Phase 14),
cookie-based authentication with the BFF pattern, and the OWASP API Security Top 10 as a
checklist (section 15).

From `LearningProcess.md` section 22.6.

---

# Part B – Mercato's users

## 7. Who exists and what each may do

Each user has exactly one role; a vendor user belongs to exactly one vendor (BR-01).

| Who | How the account is created | Can do |
|---|---|---|
| **Visitor** (no login) | – | List and search active products, view one product, list categories |
| **Customer** | Registers with e-mail and password (FR-ID-01) | Everything a visitor can, plus: own cart, checkout, own order history |
| **Vendor user** | Created by an Admin for one vendor (FR-ID-04); cannot register itself | Create, edit, price, activate and deactivate **its own** products; set their stock; see **its own** vendor orders and mark them shipped |
| **Admin** | Seeded in Development | Create, update, activate and deactivate vendors; create vendor users; manage categories; see all vendor orders (FR-OR-06) |

Two rules cut across the table:

- **A customer only sees their own cart and orders.**
- **A vendor only sees and changes its own rows** (BR-02, tenancy). The Northwind user cannot
  edit a Casa Verde product or ship a Casa Verde vendor order.

The final requirements define three more roles (Warehouse Operator, Courier, Support Agent);
V1 does not build them.

## 8. The workflow as one story

1. **Admin sets up the marketplace:** logs in, creates categories, creates the vendor
   "Northwind Sports", creates a vendor user for it.
2. **Vendor fills its shop:** the Northwind user logs in, creates products, sets stock.
3. **Customer shops:** Ana browses without logging in; for the cart she registers and logs in.
   Each product she adds is held for 15 minutes.
4. **Customer checks out:** shipping address, simulated payment, one vendor order per vendor.
5. **Each vendor ships its part** and gets a tracking number.
6. **Customer follows the order** with the status of each vendor's part.

Steps 2 to 6 worked through the API before Phase 4, but nobody had to prove who they were:
the caller's id was simply part of the request (ADR-030, ADR-032). Phase 4 changes exactly
that.

## 9. How a role and a vendor reach a request

```
identity.Users (Id, Email, PasswordHash, VendorId)        who the person is, which vendor (or NULL)
identity.UserRoles (UserId, RoleId) → identity.Roles      which role
        │  login (step 3)
        ▼
access token   { sub: user id, role: "Vendor", vendor_id: ... }
        │  every request (step 2)
        ▼
API: [Authorize(Roles = "Vendor")]   → may this role call the endpoint?        (step 5)
     handler: product.VendorId == caller's vendor_id → is it the caller's row?  (step 6)
```

`ordering.Carts.CustomerId` and `ordering.Orders.CustomerId` already exist. Before Phase 4 they
held whatever id the URL contained; afterwards they hold the id of a row in `identity.Users`.

---

# Part C – As built

## 10. ASP.NET Core Identity: the user store (Phase 4, step 1)

**What it is.** Microsoft's library for storing users. It brings a user class, a role class,
the tables for them, password hashing, lockout and validation. It does not issue JWTs; that is
our own code in step 2.

**The decision (ADR-035).** Identity lives inside `MercatoDbContext`, in the `identity` schema.
There is no `User` aggregate in the Domain; the Application layer reaches users only through
ports.

### 10.1 The files

| File | Role |
|---|---|
| `Application/Identity/RoleNames.cs` | The role names as constants: `Admin`, `Vendor`, `Customer`. |
| `Infrastructure/Identity/ApplicationUser.cs` | Our user: `IdentityUser<Guid>` plus `Guid? VendorId`. |
| `Infrastructure/Persistence/MercatoDbContext.cs` | Derives from `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`. |
| `Infrastructure/Persistence/Configurations/IdentityConfiguration.cs` | Moves the Identity tables into the `identity` schema. |
| `Infrastructure/DependencyInjection.cs` | `AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<MercatoDbContext>()` |
| `Persistence/Seeding/DevelopmentDataSeeder.cs` | Creates the three roles if they are missing. |
| Migration `AddIdentity` | Creates the schema and seven tables; touches no existing table. |

### 10.2 The seven tables

| Table | Holds | Used in V1 |
|---|---|---|
| `identity.Users` | One row per person: e-mail, password hash, lockout state, `VendorId` | Yes |
| `identity.Roles` | `Admin`, `Vendor`, `Customer` | Yes |
| `identity.UserRoles` | Which user has which role (join table) | Yes |
| `identity.UserClaims` | Extra claims per user | No, stays empty |
| `identity.RoleClaims` | Extra claims per role (fine-grained permissions) | No |
| `identity.UserLogins` | Logins through external providers (Google, Microsoft) | No |
| `identity.UserTokens` | Tokens Identity keeps for a user (authenticator keys, recovery codes) | No |

The SQL side (keys, indexes, queries) is in `SQLLearning.md` section 28.

### 10.3 The columns of `Users` worth knowing

| Column | Purpose |
|---|---|
| `UserName`, `Email` | As typed by the user. |
| `NormalizedUserName`, `NormalizedEmail` | Upper-case copies; lookups and the unique index use these, so `Ana@x.com` and `ana@x.com` are the same user. |
| `PasswordHash` | Never the password. One string that contains the algorithm version, the iteration count, a random salt and the hash. |
| `SecurityStamp` | A random value replaced whenever credentials change (password, e-mail). Whatever was issued before the change can be recognised as stale. |
| `ConcurrencyStamp` | Identity's own optimistic-concurrency token, the same idea as `RowVersion` on `InventoryItem`. |
| `AccessFailedCount`, `LockoutEnd`, `LockoutEnabled` | Lockout after repeated wrong passwords (default: 5 attempts, 5 minutes). |
| `EmailConfirmed`, `PhoneNumber…`, `TwoFactorEnabled` | Features V1 does not use. |
| `VendorId` | Ours: the vendor a vendor user works for; `NULL` for customers and admins. No foreign key, because the vendor is in another module (ADR-017). |

### 10.4 How a password is stored

Identity's default hasher uses **PBKDF2** (HMAC-SHA512, 100 000 iterations in current .NET
versions) with a random **salt** per password.

| Term | Why |
|---|---|
| Hash, not encryption | A hash cannot be turned back into the password; at login the typed password is hashed again and the results are compared. |
| Salt | A random value mixed in per user, so two users with the same password have different hashes and precomputed tables are useless. |
| Many iterations | Makes each guess slow, which hurts an attacker testing billions of guesses and not a user logging in once. |
| Parameters stored in the hash | Old hashes still verify after the defaults are raised; Identity then reports "rehash needed". |

### 10.5 Four things that are easy to get wrong

- **`base.OnModelCreating(builder)` comes first.** Identity defines its entity types there.
  Without the call: "the entity type `IdentityUserLogin<Guid>` requires a primary key".
- **`AddIdentityCore`, not `AddIdentity`.** `AddIdentity` also registers cookie login and
  redirects to a login page; a token API must answer 401, not redirect.
- **`UserManager` and `RoleManager`, not the `DbSet`s.** The managers fill the normalised
  columns, hash passwords, update the stamps and run the validators. Writing rows directly
  skips all of that.
- **`IdentityResult`, not exceptions.** `CreateAsync` returns `Succeeded` plus a list of
  errors ("password too short", "e-mail taken"). Expected failures are data (EXC-11).

Also: the key type is `Guid`, not Identity's default string, so a user id has the same type as
every other id; and Identity does not create Guid keys itself, so `ApplicationUser` assigns a
version-7 id in its constructor (TR-45).

### 10.6 Checks done

- Build with 0 warnings; migration `AddIdentity` contains only `identity` tables.
- `SELECT Name FROM [identity].[Roles]` returns three rows; a restart does not duplicate them.
- `identity.Users` is empty; the API behaves as before, no endpoint is protected yet.

From `LearningProcess.md` section 23.

## 11. Issuing and validating JWTs (Phase 4, step 2)

**The decision (ADR-036).** HS256 with one secret key; 15 minutes; claims `sub`, `role`,
`vendor_id`, `jti` and the standard ones; no e-mail.

### 11.1 The two halves

```
ISSUE  (called by login from step 3)             VALIDATE  (every request)
ITokenService.CreateAccessToken(                 Authorization: Bearer eyJhbGciOi...
    userId, role, vendorId)                        UseAuthentication → JWT bearer handler:
  JwtTokenService:                                   1. signature made with our key?
    claims + iss, aud, iat, nbf, exp                 2. iss = "mercato"?
    sign with HMAC-SHA256                            3. aud = "mercato-api"?
  → "header.payload.signature", expiry               4. not expired (30 s tolerance)?
                                                   ok  → HttpContext.User = the claims
                                                   bad → anonymous → [Authorize] answers 401
```

### 11.2 The files

| File | Role |
|---|---|
| `Application/Identity/ITokenService.cs`, `AccessToken.cs` | The port and its result. Application does not know the word JWT. |
| `Application/Identity/ClaimNames.cs` | `sub`, `role`, `vendor_id` as constants, shared by writer and reader. |
| `Infrastructure/Identity/JwtOptions.cs` | The `Jwt` settings (options pattern). |
| `Infrastructure/Identity/JwtTokenService.cs` | Builds and signs the token with `JsonWebTokenHandler`. |
| `Infrastructure/DependencyInjection.cs` | Binds and validates `JwtOptions` at start-up; registers the service. |
| `Api/Program.cs` | `AddAuthentication().AddJwtBearer()`, the validation parameters, `UseAuthentication()` and `UseAuthorization()`. |
| `Api/Controllers/AuthController.cs` | `GET /api/v1/auth/me` with `[Authorize]`. |
| `Api/appsettings.json` | `Jwt:Issuer`, `Jwt:Audience`, `Jwt:AccessTokenMinutes`. The key is **not** here. |

### 11.3 Symmetric against asymmetric signing

| | HS256 (chosen) | RS256 / ES256 |
|---|---|---|
| Keys | One secret, used to sign **and** to verify | Private key signs, public key verifies |
| Who can issue tokens | Everyone who can verify them | Only the holder of the private key |
| Fits | One application that does both | Several services verifying tokens of one issuer; every identity provider |
| In Mercato | Phases 4–6 | Phase 7: Keycloak signs, the API fetches the public keys (JWKS) |

### 11.4 What each validation check prevents

| Check | Without it |
|---|---|
| Signature | Anyone could write `"role": "Admin"` into a token. |
| Issuer | A token from another system signed with a key we also trust would pass. |
| Audience | A token issued for a different API of the same issuer would be accepted here. |
| Lifetime | A stolen token would work forever. |
| Algorithm fixed by the server | The classic attack `"alg": "none"`: a token that declares it needs no signature. The library refuses unsigned tokens by default. |

### 11.5 Details that are easy to get wrong

- **Pipeline order:** `UseAuthentication()` then `UseAuthorization()`, both before
  `MapControllers()`. Authentication only fills `HttpContext.User`; it never rejects a request.
  Authorisation rejects: 401 when nobody is logged in, 403 when the caller is known but not allowed.
- **Claim renaming:** by default .NET maps `role` to a long legacy name
  (`http://schemas.microsoft.com/ws/2008/06/identity/claims/role`) and `sub` to
  `.../nameidentifier`. `MapInboundClaims = false` keeps the names of the token; `RoleClaimType`
  and `NameClaimType` then tell ASP.NET Core which claims are "the roles" and "the name".
- **Clock skew:** the default tolerance is 5 minutes, so a 15-minute token lives 20. Set to
  30 seconds.
- **The key is a secret:** `dotnet user-secrets` in Development, an environment variable
  elsewhere (GR-31). Whoever has it can make themselves Admin. `ValidateOnStart` stops the
  application when it is missing instead of failing at the first login.
- **Bearer means "whoever carries it":** the token is the proof; there is no second factor per
  request. Hence HTTPS only, short lifetime, and never in logs or URLs.
- **Decoding is not validating:** jwt.io shows the payload of any token. Useful for learning;
  never paste a production token there.

### 11.6 Options pattern in one paragraph

A group of settings gets a class (`JwtOptions`), is bound to a configuration section once
(`AddOptions<JwtOptions>().Bind(...)`), validated (`.Validate(...)`, `.ValidateOnStart()`) and
injected as `IOptions<JwtOptions>`. The values come from the configuration sources in order:
`appsettings.json`, `appsettings.{Environment}.json`, user-secrets (Development), environment
variables. A later source overrides an earlier one, which is how the key gets in without being
in a file.

From `LearningProcess.md` section 24.

---

# Part D – Roadmap of this file

| Step | Topic | Status |
|---|---|---|
| 1 | Identity user store, roles | Done, section 10 |
| 2 | Issuing and validating JWTs, signing key, pipeline order | Done, section 11 |
| 3 | Register and log in, password and lockout rules | Next |
| 4 | Refresh tokens: storage, rotation, reuse, log out | |
| 5 | `ICurrentUser`, roles and policies, 401/403 as ProblemDetails | |
| 6 | Ids from the token, ownership checks (BR-02) | |
| 7 | Admin creates vendor users | |
| Phase 5 | Angular: interceptor, guards, where the browser keeps tokens | |
| Phase 7 | Keycloak, OIDC, Authorization Code + PKCE | |
| Phase 9 | Gateway validation, client credentials between services | |

---

# Part E – Reference

## 12. Interview points

- "Authentication answers who you are, authorisation what you may do: 401 against 403."
- "A JWT is signed, not encrypted. The API validates signature, issuer, audience and expiry and
  needs no database call per request."
- "Access tokens are short-lived because they cannot be revoked; refresh tokens are stored,
  rotated on every use and revoked at log out."
- "OAuth 2.0 is about obtaining access tokens, OpenID Connect adds login on top, JWT is the
  format. Browser applications use Authorization Code with PKCE, services use client
  credentials."
- "I first issued my own JWTs with ASP.NET Core Identity, then moved login to an identity
  provider. The API went from issuing and validating tokens to validating only."
- "Ids of the caller come from token claims, never from the URL or the body; every query is
  scoped by owner."
- "Passwords are stored as salted PBKDF2 hashes; the salt defeats precomputed tables, the
  iteration count makes guessing slow."
- "For a token API I register `AddIdentityCore`, not `AddIdentity`, because I do not want
  cookie authentication and login redirects."
- "The framework's user type stays in Infrastructure; the Domain and Application layers know
  only ids and ports, so replacing Identity with an external provider does not touch them."
- "Vendor is the tenant: the user row carries a vendor id, it travels in the token, and
  handlers compare it with the owner of the row."
- "Validating a JWT means signature, issuer, audience and lifetime; skipping the audience check
  lets a token meant for another API in."
- "HS256 shares one secret between issuer and validator; with more than one validating service
  I use asymmetric keys so that services can verify but not issue."
- "Authentication middleware only establishes the identity; authorisation middleware decides.
  That is why their order in the pipeline matters."
- "Secrets such as the signing key come from user-secrets or environment variables and are
  validated at start-up through the options pattern."

## 13. Vocabulary

| Term | Meaning here |
|---|---|
| Identity provider (IdP) | The system that logs users in and issues tokens: the Mercato API in Phase 4, Keycloak from Phase 7. |
| Claim | One statement about the caller inside a token (`sub`, `role`, `vendor_id`). |
| Access token | Short-lived token sent with every API call in the `Authorization: Bearer` header. |
| Refresh token | Long-lived, server-stored token exchanged for a new access token. |
| ID token | OIDC token that tells the client application who logged in; not sent to APIs. |
| PKCE | Proof Key for Code Exchange: protects the Authorization Code flow for clients that cannot keep a secret. |
| Scope | What an access token is allowed to be used for. |
| Policy | A named authorisation rule in ASP.NET Core, built from roles and claims. |
| BFF | Backend for frontend: a server part that holds the tokens for a browser application. |
| `UserManager` / `RoleManager` | Identity's services for creating and changing users and roles. |
| Store | The class behind a manager that reads and writes the database (here: EF Core). |
| Salt | Random value mixed into a password before hashing, different per user. |
| PBKDF2 | Password-hashing function that repeats a hash many times to make guessing slow. |
| Security stamp | Random value on the user that changes when credentials change. |
| Lockout | Temporary block after too many wrong passwords. |
| Tenant | The owner whose data is kept apart; in Mercato the vendor. |
| IDOR | Insecure direct object reference: reaching somebody else's data by guessing an id. |
| Bearer token | A token that is accepted from whoever presents it. |
| HS256 / RS256 | Signing algorithms: one shared secret (HMAC) / a private and a public key (RSA). |
| JWKS | JSON Web Key Set: the public keys of an issuer, published at a URL. |
| Clock skew | Tolerated difference between the clocks of issuer and validator. |
| Options pattern | Settings bound to a class and injected as `IOptions<T>`. |

## 14. Where the security rules of the repo are

| Rule | Where |
|---|---|
| No secrets in Git; signing keys in user-secrets or environment variables | GeneralRules GR-31, GR-32 |
| Never log tokens, passwords, e-mails; log ids | GeneralRules §8 |
| One role per user, a vendor user has one vendor | REQUIREMENTS-V1 BR-01 |
| Tenancy enforced in the application layer | BR-02, TR-15 |
| Every endpoint declares a role or policy | FR-ID-05 |

## 15. OWASP API Security Top 10, mapped to Mercato

Filled in as the phases reach each item.

| Item | Mercato example | Status |
|---|---|---|
| API1 Broken object-level authorisation (IDOR) | Orders and vendor orders are scoped by owner in the query; `UpdateProduct`, `ChangeProductPrice`, `SetProductActive` and `SetStock` are not yet | Step 6 |
| API2 Broken authentication | Token validation, lockout, refresh-token rotation | Steps 2–4 |
| API5 Broken function-level authorisation | Role per endpoint (`POST /vendors` is Admin only) | Step 5 |
| API4 Unrestricted resource consumption | Page size limits exist; rate limiting at the gateway | Phase 9 |
| API8 Security misconfiguration | Scalar and OpenAPI only in Development; errors without internals | Done in Phase 3 |
