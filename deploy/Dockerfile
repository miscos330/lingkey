# Multi-stage non-root build for QilingGate (Apache-2.0)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props QilingGate.sln ./
COPY server/ server/
RUN dotnet publish server/QilingGate.Server/QilingGate.Server.csproj -c Release -o /app/publish --no-self-contained

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
RUN useradd --create-home --shell /usr/sbin/nologin qiling && mkdir -p /data && chown qiling:qiling /data
COPY --from=build --chown=qiling:qiling /app/publish ./
USER qiling
ENV QILING_LISTEN_URL=http://0.0.0.0:8080 \
    QILING_STORAGE=sqlite \
    QILING_SQLITE_PATH=/data/qiling-gate.db \
    QILING_KEYRING_PATH=/data/signing-keys.json
EXPOSE 8080
VOLUME ["/data"]
# The aspnet base image has no curl/wget: the server binary probes its own /healthz.
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 CMD ["dotnet", "QilingGate.Server.dll", "--healthcheck"]
ENTRYPOINT ["dotnet", "QilingGate.Server.dll"]
