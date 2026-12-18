# Multi-stage non-root build for LingKey (Apache-2.0)
# The SDK stage runs natively on the build host and cross-publishes for the target
# architecture, so multi-arch images (linux/amd64 + linux/arm64) build without emulation.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src
COPY Directory.Build.props QilingGate.sln ./
COPY server/ server/
RUN dotnet publish server/QilingGate.Server/QilingGate.Server.csproj -c Release -o /app/publish --no-self-contained \
      -a "$(case "$TARGETARCH" in arm64) echo arm64 ;; *) echo x64 ;; esac)"

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
RUN useradd --create-home --shell /usr/sbin/nologin qiling && mkdir -p /data && chown qiling:qiling /data
COPY --from=build --chown=qiling:qiling /app/publish ./
USER qiling
# Image defaults. The server reads LINGKEY_X, then the legacy QILING_X, then LINGKEY_IMAGE_DEFAULT_X,
# so anything you set (new or old name) overrides these.
ENV LINGKEY_IMAGE_DEFAULT_LISTEN_URL=http://0.0.0.0:8080 \
    LINGKEY_IMAGE_DEFAULT_STORAGE=sqlite \
    LINGKEY_IMAGE_DEFAULT_SQLITE_PATH=/data/qiling-gate.db \
    LINGKEY_IMAGE_DEFAULT_KEYRING_PATH=/data/signing-keys.json
EXPOSE 8080
VOLUME ["/data"]
# The aspnet base image has no curl/wget: the server binary probes its own /healthz.
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 CMD ["dotnet", "QilingGate.Server.dll", "--healthcheck"]
ENTRYPOINT ["dotnet", "QilingGate.Server.dll"]
