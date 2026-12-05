# Chithii Integration

**Integration contract version: `v1`.**

Helix CRM is a standalone system. It has no runtime dependency on Chithii: sales, support, email and reporting keep
working when Chithii is unavailable or not configured. This document is the contract a **host platform** (Chithii) uses
to connect one of its projects to one Helix workspace. It is written like the Commerce app's `GET_ASSIST_INTEGRATION.md`
on purpose: the same signing, the same single-use sign-in, the same read-only key, so a host adapter written for one is
a small change for the other. A host adapter can be written from this document alone.

Nothing here claims Chithii already calls these endpoints. The Helix side is implemented and tested (see section 12);
the Chithii adapter is not part of this repository.

## 1. The three parts

| Part | Direction | Transport | Auth |
| --- | --- | --- | --- |
| Provisioning and connection actions | Chithii to Helix | `POST /api/v1/integrations/provision`, `connection/{key,pause,resume}` | HMAC signature (section 3) |
| Single sign-in | Chithii to Helix, then the browser | `POST /api/v1/integrations/sso/launch`, then the web page `/sso/launch` | HMAC signature, then a one-time code |
| Read API | Chithii to Helix | `GET /api/v1/integrations/...` | Key from provisioning (section 5) |

There are no events or webhooks from Helix to Chithii in `v1`, and no write endpoint of any kind.

## 2. How a host project maps to a workspace

A `HostConnection` is the mapping record:

```text
(hostPlatform, hostCustomerId, hostProjectId)  ->  one Helix workspace (Organization)
```

- The tuple is unique. One host project maps to at most one workspace, and one workspace to at most one host project.
- A new project creates a new workspace with a default sales pipeline (Qualification, Discovery, Proposal, Negotiation,
  Closed Won, Closed Lost). It creates **no user** itself; the first launch can (section 7.5).
- Alternatively `helixWorkspaceId` links an existing workspace that is not yet linked (409 if it is).
- The workspace id is never accepted as an authorisation input on the read API. It is resolved from the key.
- The workspace id, tenant id and organization id are one and the same value in Helix; the provisioning answer returns it
  as both `tenantId` and `workspaceId` so an adapter written for Commerce's answer shape works unchanged.

## 3. Signed requests (provisioning, connection actions, sign-in launch)

```http
POST /api/v1/integrations/provision
Content-Type: application/json
X-GetAssist-Timestamp: 1796000000
X-GetAssist-Signature: 4f1c...   (lowercase hex; an optional "sha256=" prefix is accepted)
```

**Signing string:** `"{timestamp}.{rawBody}"`, where `rawBody` is the exact bytes of the request body, UTF-8.
**Signature:** `HMAC-SHA256(secret, signingString)`, hex encoded. The secret is the shared `HostIntegration__ProvisioningSecret`.

```js
const timestamp = String(Math.floor(Date.now() / 1000));
const signature = createHmac("sha256", secret).update(`${timestamp}.${body}`).digest("hex");
```

Rules, all enforced by the server:

- The timestamp is Unix **seconds** and must be within **+/- 5 minutes** (`HostIntegration__MaxSkewSeconds`, default 300).
- **Replay protection:** an accepted signature is remembered for 20 minutes. The same signed request sent twice is refused
  the second time (`401`). A host that must retry sends a **new** request: a new timestamp (second resolution) gives a new
  signature. Two byte-identical requests signed in the same second are the same request.
- Header names are configurable (`HostIntegration__SignatureHeader`, `...__TimestampHeader`); the defaults above match
  Commerce, so one host implementation signs both.
- A missing header, wrong secret, tampered body, expired or future timestamp, malformed signature and replay all answer
  the same `401 UNAUTHORIZED`. The response never says which check failed.
- No secret configured: every signed endpoint answers `503 INTEGRATION_NOT_CONFIGURED`.
- Rate limit: 30 requests per minute per IP on the signed endpoints (`HostIntegration__SignedPermitsPerMinute`).
- Body limit: 64 KB. Unknown JSON fields are ignored. The body is camelCase JSON.

## 4. Provisioning

### Request

```json
{
  "hostPlatform": "Get Assist",
  "hostCustomerId": "cust_8123",
  "hostProjectId": "proj_4410",
  "customerName": "Northwind Retail",
  "projectName": "Northwind Support",
  "workspaceName": "Northwind Support",
  "currency": "USD",
  "externalWorkspaceReference": "ga-proj-4410",
  "helixWorkspaceId": null,
  "autoProvisionMembers": true,
  "hostSignInUrl": "https://app.chithii.com/apps/helix/continue",
  "contractVersion": "v1"
}
```

| Field | Rule |
| --- | --- |
| `hostCustomerId`, `hostProjectId` | Required, at most 200 characters. |
| `hostPlatform` | Defaults to `Get Assist`; at most 80 characters. Part of the mapping tuple. |
| `workspaceName` / `projectName` / `customerName` | The workspace name is the first of these that is present (160 characters). The slug is made from `customerName` (or the name) and made unique. |
| `currency` | Three letters; defaults to `USD`; sets the new workspace's currency. Ignored when linking. |
| `helixWorkspaceId` | Link mode: an existing workspace id (GUID). 404 if unknown, 409 if already linked. |
| `autoProvisionMembers` | The host's written sign-in policy (section 7.5). Optional; a signed re-provision may change it, and a field the request leaves out keeps its value. |
| `hostSignInUrl` | Where the CRM login page offers "Continue with <host>". Kept only if it is an absolute HTTPS URL (HTTP only on loopback) without credentials, at most 500 characters; anything else is dropped. |
| `contractVersion` | Defaults to `v1`; any other value is `400 UNSUPPORTED_CONTRACT`. |

### Behaviour

1. Look up the tuple. **Already provisioned:** return the existing ids and status with `apiKey: null`. Nothing is created; only `autoProvisionMembers` and `hostSignInUrl`, when present, are updated (audited as `integration.host_policy_changed`).
2. Otherwise, in one transaction: create the workspace (or link the given one), the connection, and one read-only key,
   stored **only as its SHA-256 hash**. An audit entry is written.
3. Two identical provisioning calls racing each other produce one workspace; the loser gets the "already provisioned" answer.

### Response `200`

```json
{
  "tenantId": "0e2f...",
  "workspaceId": "0e2f...",
  "connectionId": "7a1c...",
  "workspaceReference": "ga-proj-4410",
  "status": "Active",
  "apiContractVersion": "v1",
  "apiKey": "hxk_k3j9x0q1ab_Zm9v...",
  "note": "Store this API key now. It is shown only once."
}
```

`Cache-Control: no-store`. The key is returned **only** on first provisioning and can never be retrieved again. If the host
loses it, it asks for a replacement (section 6) or a workspace admin creates another under the integration settings.

### Errors

`{ "error": { "code": "...", "message": "..." }, "message": "...", "traceId": "..." }`

| Status | `code` | When |
| --- | --- | --- |
| 400 | `VALIDATION_ERROR`, `UNSUPPORTED_CONTRACT`, `PAYLOAD_TOO_LARGE` | Bad body. |
| 401 | `UNAUTHORIZED` | Signature problem or replay. |
| 404 | `NOT_FOUND` | `helixWorkspaceId` does not exist. |
| 409 | `CONFLICT` | `helixWorkspaceId` already linked. |
| 429 | | Rate limit. |
| 503 | `INTEGRATION_NOT_CONFIGURED` | No shared secret on this deployment. |

## 5. The read API

All under `/api/v1/integrations`, read-only, scoped to the workspace of the key.

**Authentication:** the key from provisioning, in either header:

```http
X-Api-Key: hxk_k3j9x0q1ab_Zm9v...
Authorization: Bearer hxk_k3j9x0q1ab_Zm9v...
```

`X-Api-Key` is what Commerce uses; `Bearer` is also accepted so a standard HTTP client works. Only a value shaped like a
Helix key is treated as one: a browser session token in the same header is never mistaken for it. A request with a valid
CRM browser session but no key is `401`.

**Key states:** unknown, malformed or revoked: `401 INVALID_API_KEY`. Connection paused or disabled:
`403 INTEGRATION_DISABLED` (the key still exists). Missing key: `401 API_KEY_REQUIRED`. A key without the needed scope:
`403 INSUFFICIENT_SCOPE`.

**Scopes (all read-only):** `contacts.read`, `deals.read`, `activities.read`. A key issued at provisioning has all three.
Creating a key with any other scope (for example a write scope) is `400`: none exists.

**Limits:** 600 requests per minute per IP (`HostIntegration__ReadPermitsPerMinute`). Page size is clamped to 1 to 50
(default 20). `limit` on activities is clamped to 1 to 50 (default 10).

### `GET /status`

```json
{
  "status": "Active",
  "apiContractVersion": "v1",
  "workspaceId": "0e2f...",
  "workspaceName": "Northwind Support",
  "currency": "USD",
  "scopes": ["contacts.read", "deals.read", "activities.read"],
  "serverTime": "2026-12-06T10:00:00Z"
}
```

### Paged envelope

Search and deals return `{ "items": [...], "page": 1, "pageSize": 20, "totalCount": 3, "totalPages": 1 }` (the same
envelope Commerce uses, so a verification read such as `GET /contacts/search?pageSize=1` is the equivalent of Commerce's
`products/search?pageSize=1`).

### `GET /contacts/search?q=&phone=&email=&page=&pageSize=`

Filters combine with AND. All optional.

- `q`: case-insensitive "contains" on the contact's full name, email or company name (100 characters).
- `email`: exact, case-insensitive.
- `phone`: **digits only, compared from the end.** Every non-digit is removed from the query and from the stored
  `phone` and `mobile`; the last 9 digits (or all of them if fewer than 9) must equal the end of the stored number. So
  `+1 (415) 555-1000`, `415-555-1000` and `14155551000` are the same number, and `01711000222` matches
  `+8801711000222`. Fewer than 7 digits, or no digits, is `400` rather than a match on half the address book.

```json
{
  "items": [
    { "id": "...", "name": "Casey Doe", "company": "Acme Corporation", "title": "CTO",
      "email": "casey@acme.test", "phone": "+1 (415) 555-1000", "mobile": null }
  ],
  "page": 1, "pageSize": 20, "totalCount": 1, "totalPages": 1
}
```

### `GET /contacts/{id}`

```json
{
  "id": "...",
  "name": "Casey Doe", "firstName": "Casey", "lastName": "Doe",
  "title": "CTO", "department": "Engineering",
  "company": "Acme Corporation", "accountId": "...", "accountStatus": "Strategic",
  "emails": ["casey@acme.test"],
  "phones": [ { "type": "phone", "number": "+1 (415) 555-1000" }, { "type": "mobile", "number": "+1 415 555 2000" } ],
  "owner": { "id": "...", "name": "Olive Owner" },
  "tags": ["vip", "renewal"],
  "isPrimary": false, "city": "Seattle", "country": "United States",
  "createdAt": "...", "updatedAt": "...",
  "lastActivityAt": "2026-12-04T09:12:00Z"
}
```

Notes on fields, because they are the real model and nothing is invented:

- A contact has one email and two phone fields, so `emails` has at most one entry and `phones` at most two.
- Helix has **no lifecycle stage on a contact**. The closest real field is the status of the contact's account, returned
  as `accountStatus` (for example `Active`, `Strategic`). Lead statuses are not part of a contact.
- `lastActivityAt` is the latest creation or completion time of an activity attached to this contact; `null` if none.
- `404` for an unknown id **and** for an id that belongs to another workspace; the two are indistinguishable.

### `GET /contacts/{id}/deals?page=&pageSize=`

The same set the CRM's own contact page shows: deals where the contact is the primary contact, and deals of the contact's
account. Open deals first, then the most recently updated.

```json
{
  "items": [
    { "id": "...", "title": "Renewal 2027", "pipeline": "Sales Pipeline", "stage": "Proposal",
      "status": "Open", "probability": 45,
      "amount": "12000.00", "amountMinor": 1200000, "currency": "USD",
      "expectedCloseDate": "2027-03-01T00:00:00Z", "closedAt": null,
      "relation": "primaryContact", "accountName": "Acme Corporation", "ownerName": "Olive Owner",
      "updatedAt": "..." }
  ],
  "page": 1, "pageSize": 20, "totalCount": 1, "totalPages": 1
}
```

- `status` is `Open`, `Won` or `Lost`. `relation` is `primaryContact` or `account`.
- **Money is exact:** `amount` is a decimal **string** with the currency's own number of decimals, and `amountMinor` is
  the same value as a whole number of minor units. Exponents: 0 for JPY, KRW, VND and the other zero-decimal ISO
  currencies, 3 for KWD, BHD, OMR, JOD, TND, IQD, LYD, and 2 for everything else. Never a floating-point amount.

### `GET /contacts/{id}/activities?limit=`

```json
{
  "items": [
    { "id": "...", "type": "Call", "subject": "Renewal check-in", "status": "Completed",
      "summary": "First 240 characters of the note, whitespace collapsed...",
      "dueAt": null, "completedAt": "...", "createdAt": "...", "outcome": "Connected",
      "durationMinutes": 12, "ownerName": "Olive Owner" }
  ]
}
```

Newest first. `type` is `Call`, `Email`, `Meeting`, `Task` or `Note`. `summary` is the body cut to 240 characters
(`...` appended when cut), or `null`. The full body is never returned.

## 6. Actions the host may take on its own connection

Signed exactly like provisioning. Body: `{ "hostPlatform", "hostCustomerId", "hostProjectId" }`. Answer `200`:
`{ "workspaceId", "connectionId", "status", "apiKey", "note" }`. `404 NOT_FOUND` for a project that was never provisioned.

| Endpoint | Effect |
| --- | --- |
| `POST /api/v1/integrations/connection/key` | A replacement key for a host that lost its own. Every non-revoked key named `"<hostPlatform> integration"` is revoked at once; keys a workspace admin made by hand are untouched. Only for an `Active` connection (otherwise `403`). Shown once. |
| `POST /api/v1/integrations/connection/pause` | An `Active` connection becomes `Disabled`, marked as paused by the host. Anything else is left as it is. |
| `POST /api/v1/integrations/connection/resume` | Re-activates **only** a connection the host paused. A connection a workspace admin disabled, or a revoked one, is refused (`403`): the workspace admin stays in charge. |

## 7. Single sign-in from the host

A person is signed in **only as a CRM account they linked by signing in to the CRM themselves, once, or one the host's written auto-provision policy (7.5) created for them.** Unless the connection's auto-provision policy (7.5) is on, the host's word
never creates a user, never grants a role and never picks an account. Helix re-checks the connection, the user and the
workspace on every sign-in.

### 7.1 Launch (host to Helix, signed)

```http
POST /api/v1/integrations/sso/launch
X-GetAssist-Timestamp: ...    X-GetAssist-Signature: ...

{ "hostPlatform": "Get Assist", "hostCustomerId": "cust_8123", "hostProjectId": "proj_4410",
  "subject": "5d2f0c8e91ab4c7e8f6a0b1c2d3e4f50", "displayName": "Rudra", "returnPath": "/contacts" }
```

- `subject`: **16 to 128 letters or digits.** A pseudonymous id, stable for one person in one host project (for example
  SHA-256 of `<installation id>:<user id>`). Never the host's own user id, never an email.
- `returnPath`: kept only if it is a plain path inside the CRM. Anything else (`//host`, a scheme, a backslash, the
  sign-in pages) becomes `/dashboard`.
- Optional `email`, `role` (`OWNER` | `ADMIN` | `MEMBER`), `autoProvision` (bool) and `displayName`: used only for first-launch account creation (section 7.5); without that policy they have no effect.
- The connection must exist and be `Active`: otherwise `403` (`FORBIDDEN` or `INTEGRATION_DISABLED`).

```json
{ "mode": "signIn", "launchPath": "/sso/launch#code=Tm9wZS1ub3QtYS1yZWFsLWNvZGU", "expiresAtUtc": "2026-12-06T10:02:00Z" }
```

- `mode` is `signIn` when the subject is linked to an active CRM user of the workspace (or is created by the policy in 7.5), otherwise `link`.
- `launchPath` always matches `^/sso/launch#code=[A-Za-z0-9_-]{16,128}$`. The host opens `{CRM web origin}{launchPath}`. The
  code is in the **fragment**, so it never reaches a server log or a referrer; the page removes it from the address at once.
- The code is 256 random bits. Only its SHA-256 is stored. A `signIn` code lives **2 minutes**, a `link` code **5 minutes**.

### 7.2 Exchange (the CRM web page to the API)

```http
POST /api/v1/integrations/sso/exchange        (no session needed)
{ "code": "..." }
```

- **signIn code:** it is spent by a conditional update (two presentations cannot both win), the user is re-checked, and the
  normal `helix_token` session cookie (HttpOnly) is set. Answer:
  `{ "signedIn": true, "linkRequired": false, "returnPath": "/contacts", "hostName", "workspaceName", "me": { user, organization }, "hostSignInUrl" }`. `hostSignInUrl` (also returned with link answers) is remembered by the browser so the CRM login page can offer "Continue with <host>", which sends the person to the host to be launched back through a normal single-use code. A convenience only.
- **link code:** it is **not** spent and no session is created. Answer
  `{ "signedIn": false, "linkRequired": true, "returnPath", "hostName", "displayName", "workspaceName", "me": null }`.
- Unknown, used, expired or malformed codes: `400 SSO_CODE_INVALID`, no cookie. A connection that is no longer active: `403`.

### 7.3 Link (the CRM web page to the API, once per person)

The page asks the person to sign in with their CRM email and password (the ordinary `POST /api/v1/auth/login`, including
its lockout), then:

```http
POST /api/v1/integrations/sso/link            (requires that CRM session)
{ "code": "<the link code>" }
```

- The signed-in user must be an active member of **the connection's own workspace**; otherwise `403` and the code is not spent.
- The code is spent, and the link `(connection, subject) -> user` is recorded. One host person maps to one CRM user per
  connection; re-linking moves the link. Answer `{ "signedIn": true, ... }` (the existing session stays).
- From then on the host's launches for that subject are `signIn`. If the linked user is deactivated, the next launch is a
  `link` again.

`GET /api/v1/integrations/sso/status` answers `{ "enabled": <secret configured>, "mode": "host-launch" }`.
OIDC is not implemented and not needed.

### 7.4 "Continue with the host" on the login page

When a browser has landed on `/sso/launch` once, the CRM login page shows a small "Continue with <host>" link to the stored `hostSignInUrl` (kept in that browser's `localStorage`). It grants nothing by itself.

### 7.5 Same login: members created on first launch

Matches Commerce's host auto-provision policy. It applies only when **all** of these hold: the connection's `autoProvisionMembers` is true (set by the host's signed provisioning), the launch has `autoProvision: true`, and the subject has no link. Then, in the same transaction as the code:

- A CRM account and the link are created for the person: name from `displayName`, email from `email` if it is a well-formed address (otherwise a synthetic `<subject>@<connection>.host.invalid`), `ExternalIssuer = "host:<connection id>"`, `ExternalSubject = <subject>`. The event is audited as `integration.member_auto_provisioned`. The mode is `signIn`.
- **Role:** `OWNER` or `ADMIN` become **Admin**; anything else (including a missing or unknown role) becomes **Rep**, the lowest staff role. Helix has no role above Admin, so unlike Commerce there is no "first owner only" distinction: every owner is an Admin. The host's role is used only at creation and never changes a role later.
- **Password:** a random one nobody knows; the account opens only through the host (as in Commerce).
- **Never merged by email:** if any CRM account already has that email (in this or any workspace; emails are unique across the CRM), nothing is created or linked and the launch is a `link`: the person links their existing account by signing in once.
- **Re-launch:** a person this connection created is found again by `(ExternalIssuer, ExternalSubject)` and signed in only while still active. A deactivated account is never re-linked or replaced: the launch is a `link`, and no second account is created.
- Policy off, or the launch does not ask for it: exactly the link flow of 7.1 to 7.3.

### 7.6 Framing

The host shows the CRM in a frame. The CRM web app sends `Content-Security-Policy: frame-ancestors <origins>` from
`HOST_PLATFORM_ALLOWED_ORIGINS` (comma separated, read at runtime). **Empty means `'none'`: nobody may frame it.** A plain
origin, or one wildcard label in front of a real domain (`https://*.chithii.com`), is accepted; a bare `*` or a wildcard
over a public suffix is dropped. The session cookie is `SameSite=Lax`, which a browser sends inside a frame only when the
host and the CRM share a registrable domain (`chithii.com` and `crm.chithii.com` do). For a host on another site, set
`Cookie__SameSite=None` (HTTPS only; the cookie is then also `Secure`).

## 8. Connection states and the workspace admin's controls

States: `NotConnected`, `Active`, `Disabled`, `Revoked`.

A workspace **Admin** (not a Manager or Rep) has, under `/api/v1/integration` (note: singular):

| Endpoint | Effect |
| --- | --- |
| `GET /status` | `{ provisioningConfigured, connected, hostPlatform, status, connectionId, workspaceId, workspaceName, hostCustomerId, hostProjectId, apiContractVersion, pausedByHost, lastConnectedAt, lastError, activeApiKeys, provisionedAt }`. Never a key or a hash. |
| `POST /disable` | Reversible. Keys stay but stop working (`403 INTEGRATION_DISABLED`). Single sign-in launches are refused. |
| `POST /reconnect` | Back to `Active`. Refused (`409`) when revoked. |
| `POST /revoke` | **Permanent.** Every key of the workspace is revoked. The host project must be provisioned again. |
| `GET /api-keys`, `POST /api-keys {name, scopes?}`, `DELETE /api-keys/{id}` | List, create (shown once, `201 {client, key}`), revoke. Unknown or write scopes: `400`. |

All of these are audited in the workspace's audit log.

## 9. Configuration (environment)

| Variable | Used by | Meaning |
| --- | --- | --- |
| `HostIntegration__ProvisioningSecret` (compose: `HOST_PROVISIONING_SECRET`) | API | Shared secret. Empty = signed endpoints answer 503. At least 32 characters outside Development (the API refuses to start otherwise). |
| `HostIntegration__SignatureHeader`, `__TimestampHeader` | API | Header names. Defaults `X-GetAssist-Signature`, `X-GetAssist-Timestamp`. |
| `HostIntegration__MaxSkewSeconds` | API | Timestamp window, default 300. |
| `HostIntegration__SignedPermitsPerMinute`, `__ReadPermitsPerMinute` | API | Per-IP caps, defaults 30 and 600. |
| `HOST_PLATFORM_ALLOWED_ORIGINS` | web | `frame-ancestors` list. |
| `Cookie__SameSite` (compose: `COOKIE_SAMESITE`) | API | `Lax` (default), `Strict` or `None`. |
| `Seed__DemoWorkspace` (compose: `SEED_DEMO_WORKSPACE`) | API | `false` skips the publicly documented demo workspace. The server compose sets it to `false`. |
| `ConnectionStrings__Default`, `Jwt__Key` | API | Outside Development the API refuses the repository's sample database password, a missing or short one, and the sample JWT keys. |

Per-connection settings (not environment): `autoProvisionMembers` and `hostSignInUrl`, set by the host at provisioning.

Chithii holds the other side: the same secret, the CRM's API address (`https://crm.chithii.com`), and its web origin.

## 10. Tenant isolation

A key resolves to one workspace. That workspace id becomes the `org` claim of the request, so the same global query filters
that isolate a signed-in CRM user apply to the host, and every integration query also names the workspace explicitly.
A key never reads another workspace, and a record id from another workspace is `404`. Both are covered by tests that were
confirmed to fail when either protection is removed.

## 11. What Chithii must do

- Store the shared secret and every API key in a secret manager; never expose a key to a browser.
- Sign each request with a fresh timestamp; never resend a captured request.
- Use only the scopes it needs, and rotate by `connection/key` (the old integration key stops at once).
- Send a stable, pseudonymous `subject` per person per project.
- Open the launch path in a frame only on an origin listed in `HOST_PLATFORM_ALLOWED_ORIGINS`.

## 12. Implemented, tested, and not verified

**Implemented and covered by automated tests** (`backend/tests`): signature (valid, tampered, wrong secret, expired, future,
replayed), provisioning and its idempotency, hash-only key storage, tenant isolation on search, detail, deals and
activities, digit-only phone matching, scopes, pause, resume, key replacement, admin disable, revoke and key
management, sign-in codes (single use, expiry, link-once, wrong-workspace link refused, deactivated user,
return-path safety), and auto-provision (one user created and reused, role mapping, policy off, never merged by email,
deactivated user not re-linked, `hostSignInUrl` validation), and the production secret guard.

**Not verified against the real Chithii:** no Chithii adapter exists in this repository, so nothing here has been called by it.
**Not built, by design:** webhooks and events, any write endpoint, OIDC. A new workspace has no user until the host's first
launch creates one under the policy in 7.5 (or you link an existing workspace with `helixWorkspaceId`).
