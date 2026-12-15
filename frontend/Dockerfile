# Stage 1: Build
FROM node:26.15.0-alpine AS build

WORKDIR /app

# Copy dependency manifests
COPY package.json package-lock.json ./

# Install dependencies
RUN npm ci

# Copy source code
COPY . .

# Build React application
RUN npm run build

# Stage 2: Runtime
FROM nginx:stable-alpine AS runtime

# Remove default static files
RUN rm -rf /usr/share/nginx/html/*

# Copy compiled React application
COPY --from=build /app/dist/ /usr/share/nginx/html/

EXPOSE 80

CMD ["nginx", "-g", "daemon off;"]