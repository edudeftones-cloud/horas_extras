# Multi-stage: build no SDK, imagem final só com runtime (menor superfície).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/He.App/He.App.csproj He.App/
RUN dotnet restore He.App/He.App.csproj
COPY src/He.App He.App/
RUN dotnet publish He.App/He.App.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
# curl para o HEALTHCHECK (a imagem aspnet não traz cliente HTTP).
RUN apt-get update && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
ENV ASPNETCORE_URLS=http://+:8080
# Forwarded headers NÃO são ligados via ASPNETCORE_FORWARDEDHEADERS_ENABLED (anti-spoofing,
# spec A13). O app só confia em X-Forwarded-* quando ForwardedHeaders__KnownProxy=<IP> ou
# ForwardedHeaders__KnownNetwork=<CIDR> é informado no compose/.env.
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD curl -fsS http://127.0.0.1:8080/health/live || exit 1
ENTRYPOINT ["dotnet", "He.App.dll"]
