# Builds the Ruxip server. The server uses the app's Core project, so the build context is the
# folder that holds BOTH repos (Projects/), and this file is passed with -f:
#
#   cd Projects
#   docker build -f ruxip-web/server/Dockerfile -t ruxip-server .
#   docker run -p 8080:8080 -v ruxip-data:/data --env-file ruxip.env ruxip-server
#
# Settings come in as environment variables, for example
#   Server__Database=sqlite  Server__AnthropicApiKey=...  Server__WebsiteUrl=https://your-site
#   Email__Host=smtp.resend.com  Email__FromAddress=...  Email__Password=...
#   Billing__KeyId=...  Billing__KeySecret=...  Billing__WebhookSecret=...

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ai-windows-helper/src/AiWindowsHelper.Core ai-windows-helper/src/AiWindowsHelper.Core
COPY ruxip-web/server/Directory.Build.props ruxip-web/server/Directory.Build.props
COPY ruxip-web/server/Ruxip.Server ruxip-web/server/Ruxip.Server
RUN dotnet publish ruxip-web/server/Ruxip.Server/Ruxip.Server.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /out .

# Records live in /data, which MUST be a volume (persistent disk): without one every redeploy
# wipes users, orders and the signing key (everyone is signed out). Server/Dockerfile.dockerignore
# keeps local data folders out of the image.
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    Server__DataDirectory=/data
RUN mkdir /data && chown $APP_UID /data
USER $APP_UID
VOLUME /data
EXPOSE 8080
# Point your host's health check at GET /health.
ENTRYPOINT ["dotnet", "Ruxip.Server.dll"]
