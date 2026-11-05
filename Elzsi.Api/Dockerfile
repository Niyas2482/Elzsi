FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Elzsi.Api/Elzsi.Api.csproj", "Elzsi.Api/"]
RUN dotnet restore "Elzsi.Api/Elzsi.Api.csproj"

COPY . .
WORKDIR /src/Elzsi.Api
RUN dotnet publish "Elzsi.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:10000
ENV ASPNETCORE_ENVIRONMENT=Production

EXPOSE 10000

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Elzsi.Api.dll"]
