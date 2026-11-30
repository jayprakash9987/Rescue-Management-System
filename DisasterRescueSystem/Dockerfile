FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY DisasterRescueSystem.csproj ./
RUN dotnet restore DisasterRescueSystem.csproj

COPY . ./
RUN dotnet publish DisasterRescueSystem.csproj --configuration Release --no-restore --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish ./

ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
USER app
ENTRYPOINT ["sh", "-c", "dotnet DisasterRescueSystem.dll --urls http://0.0.0.0:${PORT:-8080}"]
