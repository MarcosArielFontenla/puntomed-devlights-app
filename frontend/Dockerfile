FROM node:22-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
ARG VITE_API_BASE_URL
RUN node -e 'const v=process.env.VITE_API_BASE_URL; try { const u=new URL(v); const local=["localhost","127.0.0.1"].includes(u.hostname); if ((u.protocol!=="https:" && !(local && u.protocol==="http:")) || u.username || u.password || (u.origin!==v && u.origin+"/"!==v)) throw Error(); } catch { process.exitCode=1; console.error("VITE_API_BASE_URL debe ser un origen HTTPS o HTTP loopback para pruebas."); }'
RUN npm run build

FROM nginx:alpine
COPY --from=build /app/dist/ /usr/share/nginx/html/
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
ENV PORT=8080
ENV NGINX_ENVSUBST_FILTER=^PORT$
EXPOSE 8080
