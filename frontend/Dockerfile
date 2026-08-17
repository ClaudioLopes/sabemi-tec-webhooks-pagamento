FROM node:20-alpine AS build
WORKDIR /app

COPY package*.json ./
RUN npm ci

COPY . .

# Vite embute variáveis VITE_* no bundle em tempo de build, não de execução —
# por isso a URL da API precisa ser passada como build arg.
ARG VITE_API_URL=http://localhost:5080
ENV VITE_API_URL=$VITE_API_URL

RUN npm run build

FROM nginx:alpine AS final
COPY --from=build /app/dist /usr/share/nginx/html
COPY nginx.conf /etc/nginx/conf.d/default.conf

EXPOSE 80
