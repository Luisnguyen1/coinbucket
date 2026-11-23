# syntax=docker/dockerfile:1
# CoinBucket frontend image (FND-008): static SPA served by nginx (unprivileged, port 8080).
#
# Build (from the frontend/ directory, which is the Docker context):
#   docker build -t coinbucket-web .
# Run:
#   docker run --rm -p 8080:8080 coinbucket-web
#
# The container serves the SPA only. In staging, /api and /hubs must be routed to the API
# (reverse proxy or app service routing) — see .github/workflows/deploy-staging.yml.

FROM node:22-alpine AS build
WORKDIR /app

# Dependency layer: install with a clean lockfile-only copy.
COPY package.json package-lock.json ./
RUN npm ci

COPY . .
RUN npm run build

FROM nginxinc/nginx-unprivileged:alpine AS final
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html

EXPOSE 8080

USER 101
CMD ["nginx", "-g", "daemon off;"]
