# Multi-stage build for Angular
# Angular CLI requires Node.js v20.19+ or v22.12+
FROM node:20-alpine AS build
WORKDIR /app

# Copy package files
COPY package*.json ./

# Install dependencies
RUN npm ci

# Copy source codeP
COPY . .

# Build the application
RUN npm run build -- --configuration production

# Production stage with nginx
FROM nginx:alpine

# Copy built app to nginx
# Angular 20 with @angular/build outputs to dist/<project-name>/browser
# Project name is "WebAnalytics.Frontend" (from angular.json)
COPY --from=build /app/dist/WebAnalytics.Frontend/browser /usr/share/nginx/html

# Copy nginx configuration
COPY nginx.conf /etc/nginx/conf.d/default.conf

# Expose port 80
EXPOSE 80

# Start nginx
CMD ["nginx", "-g", "daemon off;"]

