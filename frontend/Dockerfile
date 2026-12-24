FROM node:22-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci
COPY . .
# La URL de la API queda fija en el bundle: en Azure se pasa con --build-arg.
ARG VITE_API_URL=http://localhost:5000/api
ENV VITE_API_URL=$VITE_API_URL
RUN npm run build

# Imagen oficial sin root: el proceso maestro corre como "nginx" y escucha en 8080 (PB_20 A8).
FROM nginxinc/nginx-unprivileged:alpine
# Al iniciar, la imagen reemplaza ${API_ORIGIN} (la CSP solo permite llamar a ese origen).
ENV API_ORIGIN=http://localhost:5000
COPY nginx.conf /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 8080
CMD ["nginx", "-g", "daemon off;"]