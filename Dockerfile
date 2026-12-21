FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Build.props .
COPY PulseWatch.sln .
COPY src/PulseWatch.Domain/PulseWatch.Domain.csproj src/PulseWatch.Domain/
COPY src/PulseWatch.Application/PulseWatch.Application.csproj src/PulseWatch.Application/
COPY src/PulseWatch.Infrastructure/PulseWatch.Infrastructure.csproj src/PulseWatch.Infrastructure/
COPY src/PulseWatch.Worker/PulseWatch.Worker.csproj src/PulseWatch.Worker/
COPY src/PulseWatch.Api/PulseWatch.Api.csproj src/PulseWatch.Api/
COPY tests/PulseWatch.UnitTests/PulseWatch.UnitTests.csproj tests/PulseWatch.UnitTests/

RUN dotnet restore PulseWatch.sln

COPY . .
RUN dotnet test tests/PulseWatch.UnitTests/PulseWatch.UnitTests.csproj -c Release --no-restore
RUN dotnet publish src/PulseWatch.Api/PulseWatch.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "PulseWatch.Api.dll"]
