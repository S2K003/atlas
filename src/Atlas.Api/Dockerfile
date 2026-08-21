# syntax=docker/dockerfile:1

# Stage 14 (docs/CHANGELOG.md, docs/DEPLOYMENT.md) — multi-stage build: the
# SDK image only exists to restore/publish, the final image ships just the
# ASP.NET runtime plus the published output, so the deployed image carries
# no compiler/SDK surface.
#
# Build context must be the REPOSITORY ROOT, not this folder — Central
# Package Management (Directory.Packages.props/Directory.Build.props) and
# every ProjectReference below need the whole solution tree:
#   docker build -f src/Atlas.Api/Dockerfile -t atlas-api .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# .csproj files (plus the two solution-wide Directory.*.props) copied
# first, everything else copied after `dotnet restore` — so Docker's
# layer cache reuses the restored NuGet packages on a rebuild that only
# touched .cs files, not project references or package versions.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Atlas.Api/Atlas.Api.csproj src/Atlas.Api/
COPY src/Atlas.SharedKernel/Atlas.SharedKernel.csproj src/Atlas.SharedKernel/
COPY src/Atlas.ServiceDefaults/Atlas.ServiceDefaults.csproj src/Atlas.ServiceDefaults/
COPY src/Atlas.Modules.Simulation/Atlas.Modules.Simulation.csproj src/Atlas.Modules.Simulation/
COPY src/Atlas.Modules.Scenarios/Atlas.Modules.Scenarios.csproj src/Atlas.Modules.Scenarios/
COPY src/Atlas.Modules.Incidents/Atlas.Modules.Incidents.csproj src/Atlas.Modules.Incidents/
COPY src/Atlas.Modules.Interventions/Atlas.Modules.Interventions.csproj src/Atlas.Modules.Interventions/
COPY src/Atlas.Modules.Observability/Atlas.Modules.Observability.csproj src/Atlas.Modules.Observability/
COPY src/Atlas.Modules.Analytics/Atlas.Modules.Analytics.csproj src/Atlas.Modules.Analytics/
COPY src/Atlas.Modules.AI/Atlas.Modules.AI.csproj src/Atlas.Modules.AI/
COPY src/Atlas.Modules.Knowledge/Atlas.Modules.Knowledge.csproj src/Atlas.Modules.Knowledge/
RUN dotnet restore src/Atlas.Api/Atlas.Api.csproj

COPY src/ src/
RUN dotnet publish src/Atlas.Api/Atlas.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .

# $APP_UID: the non-root user Microsoft's own .NET 8+ container images
# define specifically for this line (documented pattern, matches
# `dotnet new`'s own Docker templates) — the published app never runs as
# root in the final image.
USER $APP_UID

# Kestrel binds 0.0.0.0:8080 inside the container — 8080 is the .NET
# container image convention since .NET 8 (root-only ports below 1024
# aren't reachable by a non-root user anyway); most hosts (Fly.io,
# Railway, Render, Azure Container Apps) route to whatever port the
# container declares via EXPOSE/PORT.
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Atlas.Api.dll"]
