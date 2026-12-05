# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY AquaNepal.Web/AquaNepal.Web.csproj AquaNepal.Web/
RUN dotnet restore AquaNepal.Web/AquaNepal.Web.csproj

COPY AquaNepal.Web/ AquaNepal.Web/
WORKDIR /src/AquaNepal.Web
RUN dotnet publish -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "AquaNepal.Web.dll"]
