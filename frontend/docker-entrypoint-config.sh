#!/bin/sh
# Genera /config.json con la URL pública de la API al arrancar el contenedor (B-02).
# API_BASE_URL llega por variable de entorno (compose: WEB_API_BASE_URL). Solo se acepta una URL http(s) simple,
# para no inyectar nada en el JSON. No hay secretos aquí.
set -eu

url="${API_BASE_URL:-http://localhost:5080}"
case "$url" in
  http://*|https://*) ;;
  *) echo "API_BASE_URL invalida: debe empezar por http:// o https://" >&2; exit 1 ;;
esac
if printf '%s' "$url" | grep -q '[^A-Za-z0-9:/._@%~+=-]'; then
  echo "API_BASE_URL contiene caracteres no permitidos" >&2
  exit 1
fi

printf '{\n  "apiBaseUrl": "%s"\n}\n' "$url" > /usr/share/nginx/html/config.json

# La CSP solo deja a la SPA hablar con su propio origen y con el de la API.
origin=$(printf '%s' "$url" | sed 's#^\(https\{0,1\}://[^/]*\).*#\1#')
sed "s#__API_ORIGIN__#$origin#" /etc/nginx/security-headers.conf.template > /etc/nginx/security-headers.conf
