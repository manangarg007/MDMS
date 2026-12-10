FROM node:22-alpine AS build
WORKDIR /app

COPY Frontend/MDMS.React/package*.json ./
RUN npm ci

COPY Frontend/MDMS.React/ ./
ARG VITE_BACKEND_API_BASE_URL=http://localhost:5000
ENV VITE_BACKEND_API_BASE_URL=${VITE_BACKEND_API_BASE_URL}
RUN npm run build

FROM nginx:1.29-alpine
COPY Frontend/MDMS.React/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
