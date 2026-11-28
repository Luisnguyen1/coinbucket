# syntax=docker/dockerfile:1
# CoinBucket frontend image (FND-008): static SPA served by nginx (unprivileged, port 8080).
#
# Build (from the frontend/ directory, which is the Docker context):
#   docker build -t coinbucket-web .
# With frontend error tracking (OBS-002):
#   docker build -t coinbucket-web --build-arg VITE_SENTRY_DSN=<public-dsn> \
#     --build-arg VITE_APP_ENV=staging --build-arg VITE_APP_RELEASE=$(git rev-parse HEAD) .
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

# Vite inlines VITE_* variables at build time. The Sentry DSN is public by design; the release tag
# ties captured errors to the deployed commit (OBS-002).
ARG VITE_SENTRY_DSN
ARG VITE_APP_ENV=production
ARG VITE_APP_RELEASE
ENV VITE_SENTRY_DSN=$VITE_SENTRY_DSN \
    VITE_APP_ENV=$VITE_APP_ENV \
    VITE_APP_RELEASE=$VITE_APP_RELEASE

RUN npm run build

FROM nginxinc/nginx-unprivileged:alpine AS final
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html

EXPOSE 8080

USER 101
CMD ["nginx", "-g", "daemon off;"]
