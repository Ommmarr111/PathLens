# Front-end image (Execution Plan §1 item 1, DO-9): the Vite build served by nginx, which also
# forwards /api to the back-end, so the browser talks to one origin (no CORS needed).
# Build context: /frontend. Pinned images (Baseline §4.6): Node 26 LTS, nginx stable, Alpine 3.24
# like the back-end images.

FROM node:26.15.0-alpine3.24 AS build
WORKDIR /app

# Install first, from the lock file only, so this layer is cached.
COPY package.json package-lock.json ./
RUN npm ci

COPY . .
RUN npm run build

FROM nginx:1.30.9-alpine3.24 AS runtime
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html

EXPOSE 80

# 127.0.0.1, not localhost: on Alpine localhost can resolve to ::1, and nginx listens on IPv4.
HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
  CMD wget -q -O /dev/null http://127.0.0.1/ || exit 1
