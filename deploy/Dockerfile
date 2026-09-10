# Multi-stage: build no SDK, imagem final só com runtime (menor superfície).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/He.App/He.App.csproj He.App/
RUN dotnet restore He.App/He.App.csproj
COPY src/He.App He.App/
RUN dotnet publish He.App/He.App.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# libldap.so.2 é exigida por System.DirectoryServices.Protocols no Linux (LDAPS).
RUN apt-get update && apt-get install -y --no-install-recommends libldap2 \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /out .
ENV ASPNETCORE_URLS=http://+:8080
# Forwarded headers NÃO são ligados via ASPNETCORE_FORWARDEDHEADERS_ENABLED (anti-spoofing,
# spec A13). O app só confia em X-Forwarded-* quando ForwardedHeaders__KnownProxy=<IP> ou
# ForwardedHeaders__KnownNetwork=<CIDR> é informado no compose/.env.
# Sonda de saúde externa: GET /health/live (liveness) e /health/ready (prontidão).
EXPOSE 8080
ENTRYPOINT ["dotnet", "He.App.dll"]
