import { NextResponse } from "next/server";
import type { NextRequest } from "next/server";

const PUBLIC_PATHS = ["/login", "/signup", "/forgot-password"];

/**
 * Pages that must open for anybody: the host platform's single sign-in landing page. It is neither bounced to
 * the dashboard when a session exists (it may be replacing it) nor sent to /login when none does (it is how a
 * session starts).
 */
const OPEN_PATHS = ["/sso/launch"];

/**
 * Who may show the CRM inside a frame: only the host platform origins listed in HOST_PLATFORM_ALLOWED_ORIGINS,
 * read at runtime. With none listed, no site may frame it. Anything that is not a plain http(s) origin is
 * ignored, so a typo cannot widen the list.
 */
function frameAncestors(): string {
  const origins = (process.env.HOST_PLATFORM_ALLOWED_ORIGINS ?? "")
    .split(/[\s,]+/)
    .map((value) => value.trim().replace(/\/$/, ""))
    // A plain origin, or one wildcard label in front of a real domain (https://*.example.com). Never a bare
    // "*" and never a wildcard over a public suffix like https://*.com.
    .filter((value) => /^https?:\/\/(\*\.([a-z0-9-]+\.)+[a-z0-9-]+|[a-z0-9.-]+)(:\d{1,5})?$/i.test(value));
  return origins.length === 0 ? "'none'" : origins.join(" ");
}

function withFramePolicy(response: NextResponse): NextResponse {
  response.headers.set("Content-Security-Policy", `frame-ancestors ${frameAncestors()}`);
  return response;
}

export function proxy(request: NextRequest) {
  const { pathname } = request.nextUrl;

  if (OPEN_PATHS.some((path) => pathname === path || pathname.startsWith(`${path}/`))) {
    return withFramePolicy(NextResponse.next());
  }

  const token = request.cookies.get("helix_token")?.value;
  const isPublic = PUBLIC_PATHS.some((path) => pathname === path || pathname.startsWith(`${path}/`));

  if (!token && !isPublic) {
    const url = request.nextUrl.clone();
    url.pathname = "/login";
    url.searchParams.set("next", pathname);
    return withFramePolicy(NextResponse.redirect(url));
  }

  if (token && isPublic) {
    const url = request.nextUrl.clone();
    url.pathname = "/dashboard";
    url.search = "";
    return withFramePolicy(NextResponse.redirect(url));
  }

  return withFramePolicy(NextResponse.next());
}

export const config = {
  matcher: ["/((?!api|_next/static|_next/image|favicon.ico|.*\\.(?:svg|png|jpg|jpeg|gif|webp|ico)$).*)"],
};
