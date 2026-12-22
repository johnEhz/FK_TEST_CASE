#!/usr/bin/env bash
# Levanta db, api y web de Pronto pago en Docker.
# Uso: scripts/up.sh [--seed] [--down] [--timeout SEGUNDOS]
#   --seed     carga la semilla del Anexo A (servicio seed, perfil tools)
#   --down     docker compose down SIN -v (conserva los datos)
#   --timeout  espera maxima a /health (por defecto 120)
set -euo pipefail

SEED=0; DOWN=0; TIMEOUT=120
while [ $# -gt 0 ]; do
  case "$1" in
    --seed) SEED=1 ;;
    --down) DOWN=1 ;;
    --timeout) shift; TIMEOUT="${1:?falta el valor de --timeout}" ;;
    -h|--help) sed -n '2,6p' "$0"; exit 0 ;;
    *) echo "Opcion desconocida: $1" >&2; exit 2 ;;
  esac
  shift
done

cd "$(dirname "$0")/.."
fail() { echo "ERROR: $*" >&2; exit 1; }

# 1. Docker responde
docker info >/dev/null 2>&1 || fail "Docker no responde. Inicie Docker y reintente."

if [ "$DOWN" -eq 1 ]; then
  docker compose down
  echo "Contenedores detenidos. Los datos se conservan (no se uso -v)."
  exit 0
fi

# 2. .env (nunca se imprime su contenido)
if [ ! -f .env ]; then
  cp .env.example .env
  echo "Se creo .env desde .env.example." >&2
  echo "Edite .env y cambie cada valor CHANGE_ME_* (contrasenas y clave JWT); luego ejecute este script otra vez." >&2
  exit 1
fi
if grep -q 'CHANGE_ME_' .env; then
  echo "Aviso: .env aun tiene valores CHANGE_ME_*. Cambielos antes de usar algo mas que una prueba local." >&2
fi

# Puertos publicados (solo se leen API_PORT y WEB_PORT)
env_value() {
  local v
  v=$(grep -E "^[[:space:]]*$1[[:space:]]*=" .env | tail -n1 | cut -d= -f2- | tr -d '\r"' | sed "s/'//g;s/^[[:space:]]*//;s/[[:space:]]*$//") || true
  echo "${v:-$2}"
}
API_PORT=$(env_value API_PORT 5080)
WEB_PORT=$(env_value WEB_PORT 4200)

# 3. Levantar
docker compose up -d --build db api web

# 4. Esperar la salud de la API
URL="http://localhost:${API_PORT}/health"
echo "Esperando a la API en $URL ..."
ok=0
end=$((SECONDS + TIMEOUT))
while [ "$SECONDS" -lt "$end" ]; do
  if command -v curl >/dev/null 2>&1; then
    curl -fsS -m 5 "$URL" >/dev/null 2>&1 && { ok=1; break; }
  else
    wget -q -T 5 -O /dev/null "$URL" 2>/dev/null && { ok=1; break; }
  fi
  sleep 3
done
[ "$ok" -eq 1 ] || fail "La API no respondio en ${TIMEOUT} s. Revise: docker compose logs api"

# 5. Semilla opcional
if [ "$SEED" -eq 1 ]; then
  docker compose run --rm seed || fail "La semilla fallo. Revise: docker compose logs db"
fi

echo
echo "Listo."
echo "  Web:  http://localhost:${WEB_PORT}"
echo "  API:  http://localhost:${API_PORT}"
echo "  Docs: http://localhost:${API_PORT}/docs"
[ "$SEED" -eq 1 ] || echo "  Sin datos? Ejecute de nuevo con --seed."
