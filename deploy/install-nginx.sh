#!/bin/bash
# Puts crm.chithii.com on nginx with its own certificate. Run ONCE on the live server, as:
#   sudo bash ~/helix-crm/deploy/install-nginx.sh
# Touches only /etc/nginx/sites-enabled/crm.conf and the certificate "crm.chithii.com". Chithii's own
# files are never edited. `nginx -t` runs before every reload, and a failed step removes what this script added.
# Needs on the server (already there for Chithii): nginx, certbot, snippets/chithii-acme.conf,
# /var/www/certbot, and the $connection_upgrade map.
set -u
NAME=crm.chithii.com
SITE=/etc/nginx/sites-enabled/crm.conf
FULL="$(dirname "$0")/nginx-crm.conf"

[ "$(id -u)" = 0 ] || { echo "Run it with sudo."; exit 1; }
[ -f "$FULL" ] || { echo "Missing $FULL"; exit 1; }
undo() { echo "FAILED: $1 - removing $SITE"; rm -f "$SITE"; nginx -t -q && systemctl reload nginx; exit 1; }

# 1. Port 80 only (the certificate's web check needs it), until the certificate exists.
if [ ! -e "/etc/letsencrypt/live/$NAME/fullchain.pem" ]; then
  awk 'BEGIN{n=0} /^server \{/{n++} n==1' "$FULL" > "$SITE"
  nginx -t -q || undo "nginx test (port 80)"
  systemctl reload nginx
  certbot certonly --webroot -w /var/www/certbot -d "$NAME" --cert-name "$NAME" --non-interactive --agree-tos \
    || undo "certificate"
fi

# 2. The full site: HTTPS, /api/ to the API, the rest to the web app.
cp "$FULL" "$SITE"
nginx -t -q || undo "nginx test (full)"
systemctl reload nginx
echo "OK: https://$NAME is served by nginx."
