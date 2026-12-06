# Stage 1: build the React client
FROM node:26-alpine AS client-build
WORKDIR /client
# package files first, so the npm ci layer is cached until dependencies change
COPY src/client/package.json src/client/package-lock.json ./
RUN npm ci
COPY src/client/ ./
RUN npm run build

# Stage 2: publish the API
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api-build
WORKDIR /src
# project file first, so the restore layer is cached until packages change
COPY src/PSI1.Api/PSI1.Api.csproj src/PSI1.Api/
RUN dotnet restore src/PSI1.Api/PSI1.Api.csproj
COPY src/PSI1.Api/ src/PSI1.Api/
RUN dotnet publish src/PSI1.Api/PSI1.Api.csproj \
    --configuration Release --no-restore --output /app/publish /p:UseAppHost=false

# Stage 3: run the API, which also serves the client from wwwroot
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# - listen on 8080, because a non-root user cannot use ports below 1024
# - trust the X-Forwarded-* headers, because Cloudflare ends HTTPS in front of the app
# - keep profile pictures in a folder that can be mounted as a volume
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
    Uploads__Path=/app/uploads

# the aspnet image already has a non-root user called "app"
RUN mkdir -p /app/uploads && chown app:app /app/uploads
VOLUME /app/uploads

COPY --from=api-build --chown=app:app /app/publish ./
COPY --from=client-build --chown=app:app /client/dist ./wwwroot

USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "PSI1.Api.dll"]
