# FindIt web application (Presentation, Business and Persistence layers) - ADR-003
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY FindIt.csproj ./
RUN dotnet restore FindIt.csproj
COPY . .
RUN dotnet publish FindIt.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "FindIt.dll"]
