FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app

COPY ["src/SafeLine.Api/SafeLine.Api.csproj", "src/SafeLine.Api/"]
RUN dotnet restore "src/SafeLine.Api/SafeLine.Api.csproj"

COPY . .
WORKDIR "/app/src/SafeLine.Api"
RUN dotnet publish "SafeLine.Api.csproj" -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /out .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "SafeLine.Api.dll"]