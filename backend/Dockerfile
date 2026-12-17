# One Dockerfile for every backend service. docker-compose passes the project to publish and the dll to run:
#   docker build -f backend/Dockerfile backend \
#     --build-arg PROJECT=Services/Catalog/IncidentAgent.Catalog.Api/IncidentAgent.Catalog.Api.csproj \
#     --build-arg ASSEMBLY=IncidentAgent.Catalog.Api.dll

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG PROJECT
WORKDIR /src
COPY . .
RUN dotnet publish "$PROJECT" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG ASSEMBLY
ENV APP_ASSEMBLY=$ASSEMBLY \
    ASPNETCORE_HTTP_PORTS=8080
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec dotnet \"$APP_ASSEMBLY\""]
