# syntax=docker/dockerfile:1

# Same multi-stage shape and reasoning as src/Atlas.Api/Dockerfile — see
# that file's comments for the full explanation. Build context must be
# the repository root:
#   docker build -f src/Atlas.Web/Dockerfile -t atlas-web .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY src/Atlas.Web/Atlas.Web.csproj src/Atlas.Web/
COPY src/Atlas.SharedKernel/Atlas.SharedKernel.csproj src/Atlas.SharedKernel/
COPY src/Atlas.ServiceDefaults/Atlas.ServiceDefaults.csproj src/Atlas.ServiceDefaults/
RUN dotnet restore src/Atlas.Web/Atlas.Web.csproj

COPY src/Atlas.Web/ src/Atlas.Web/
COPY src/Atlas.SharedKernel/ src/Atlas.SharedKernel/
COPY src/Atlas.ServiceDefaults/ src/Atlas.ServiceDefaults/
RUN dotnet publish src/Atlas.Web/Atlas.Web.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .

USER $APP_UID

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Atlas.Web.dll"]
