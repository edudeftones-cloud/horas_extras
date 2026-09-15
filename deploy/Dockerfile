# Multi-stage: build no SDK, imagem final só com runtime (menor superfície).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/He.App/He.App.csproj He.App/
RUN dotnet restore He.App/He.App.csproj
COPY src/He.App He.App/
RUN dotnet publish He.App/He.App.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# libldap.so.2 (LDAPS no Linux) + CA interna do AD no trust store do sistema
# (o System.DirectoryServices.Protocols no Linux usa libldap nativa, que confia no
# store do sistema — não em callback do .NET nem em SSL_CERT_FILE).
RUN apt-get update && apt-get install -y --no-install-recommends libldap2 ca-certificates \
    && rm -rf /var/lib/apt/lists/*
COPY deploy/ad-ca.pem /usr/local/share/ca-certificates/ad-ca.crt
RUN update-ca-certificates
# libldap NAO consulta o bundle do update-ca-certificates sozinho (mecanismo de confianca
# TLS proprio, separado do OpenSSL do sistema) — sem isso, LdapConnection.Bind() falha com
# "The LDAP server is unavailable." mesmo com o certificado correto instalado no sistema.
ENV LDAPTLS_CACERT=/usr/local/share/ca-certificates/ad-ca.crt
COPY --from=build /out .
ENV ASPNETCORE_URLS=http://+:8080
# Forwarded headers NÃO são ligados via ASPNETCORE_FORWARDEDHEADERS_ENABLED (anti-spoofing,
# spec A13). O app só confia em X-Forwarded-* quando ForwardedHeaders__KnownProxy=<IP> ou
# ForwardedHeaders__KnownNetwork=<CIDR> é informado no compose/.env.
# Sonda de saúde externa: GET /health/live (liveness) e /health/ready (prontidão).
EXPOSE 8080
ENTRYPOINT ["dotnet", "He.App.dll"]
