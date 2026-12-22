# Etapa 1: compilar la SPA de Angular (producción).
FROM node:22-alpine AS build
WORKDIR /app
COPY package.json package-lock.json .npmrc ./
RUN npm ci
COPY . .
RUN npx ng build --configuration production

# Etapa 2: servir con nginx.
FROM nginx:1.27-alpine
# URL de la API que ve el navegador. Compose la pasa como argumento de build (WEB_API_BASE_URL) y queda como
# valor por omisión de la variable de entorno; se puede cambiar al arrancar sin reconstruir (-e API_BASE_URL=...).
ARG API_BASE_URL=http://localhost:5080
ENV API_BASE_URL=${API_BASE_URL}

COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY nginx-security-headers.conf /etc/nginx/security-headers.conf.template
COPY --from=build /app/dist/frontend/browser /usr/share/nginx/html
# Los scripts de /docker-entrypoint.d/ los ejecuta el entrypoint de nginx antes de arrancar.
COPY docker-entrypoint-config.sh /docker-entrypoint.d/40-runtime-config.sh
RUN chmod +x /docker-entrypoint.d/40-runtime-config.sh

# shortcut: el proceso maestro de nginx corre como root para escribir config.json y abrir el puerto 80
# (compose publica 80); los procesos que atienden solicitudes corren como el usuario "nginx". Para un maestro sin
# privilegios, usar nginxinc/nginx-unprivileged en el puerto 8080 y cambiar el mapeo de compose.
EXPOSE 80
HEALTHCHECK --interval=30s --timeout=3s --retries=3 CMD wget -qO- http://127.0.0.1/ >/dev/null || exit 1
