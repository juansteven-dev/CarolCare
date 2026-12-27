FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY CarolCare.Api/CarolCare.Api.csproj CarolCare.Api/
RUN dotnet restore CarolCare.Api/CarolCare.Api.csproj

COPY . .
RUN dotnet publish CarolCare.Api/CarolCare.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "CarolCare.Api.dll"]
