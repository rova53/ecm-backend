FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 80
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["Services/Notification.Service/Notification.Service.csproj", "Services/Notification.Service/"]
COPY ["BuildingBlocks/Common/Common.csproj", "BuildingBlocks/Common/"]
COPY ["BuildingBlocks/EventBus/EventBus.csproj", "BuildingBlocks/EventBus/"]
RUN dotnet restore "Services/Notification.Service/Notification.Service.csproj"
COPY . .
WORKDIR "/src/Services/Notification.Service"
RUN dotnet build "Notification.Service.csproj" -c Release -o /app/build
FROM build AS publish
RUN dotnet publish "Notification.Service.csproj" -c Release -o /app/publish
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Notification.Service.dll"]
