FROM mcr.microsoft.com/dotnet/runtime-deps:10.0-noble-chiseled
ARG TARGETARCH
COPY LICENSE THIRD-PARTY-NOTICES.txt /licenses/
COPY --chmod=755 ${TARGETARCH}/mcwod /app/mcwod
ENV MCWOD_CONFIG=/config/config.yml HOME=/config XDG_RUNTIME_DIR=/config PATH=/app:/usr/local/bin:/usr/bin:/bin
WORKDIR /config
ENTRYPOINT ["/app/mcwod"]
CMD ["run"]
