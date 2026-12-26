FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/ExpenseTracker.API/ExpenseTracker.API.csproj -c Release -o /app --no-self-contained

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
# Never run as root. The "app" user is built into the official .NET images.
USER app
ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0
# Render tells the container which port to use through $PORT; 8080 is the fallback for local runs.
CMD ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-8080} exec dotnet ExpenseTracker.API.dll"]
