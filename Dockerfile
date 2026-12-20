# Two stages: the SDK image builds and publishes, the smaller runtime image serves.
# Keeping them apart means the shipped image has no compiler or package cache in it.
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# The project file is copied first so `dotnet restore` is cached until the
# packages change; editing a controller does not re-download NuGet.
COPY FitGym.csproj ./
RUN dotnet restore FitGym.csproj

COPY . .
RUN dotnet publish FitGym.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

# Port 8080 is what the container listens on; map it with -p 8080:8080.
# The database goes to the volume below instead of the current directory, so the
# demo data survives a container restart.
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    ConnectionStrings__FitGym="Data Source=/app/data/fitgym.db"
EXPOSE 8080

COPY --from=build /app/publish .

# The database file lives here so a named volume survives a container restart.
VOLUME ["/app/data"]
ENTRYPOINT ["dotnet", "FitGym.dll"]
