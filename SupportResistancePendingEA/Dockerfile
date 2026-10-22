# syntax=docker/dockerfile:1.7

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /workspace

COPY SupportResistancePendingEA.sln ./
COPY src/SupportResistance.Core/SupportResistance.Core.csproj src/SupportResistance.Core/
COPY src/SupportResistancePendingBot/SupportResistancePendingBot/SupportResistancePendingBot.csproj src/SupportResistancePendingBot/SupportResistancePendingBot/
COPY src/SupportResistance.Service/SupportResistance.Service.csproj src/SupportResistance.Service/
COPY tests/SupportResistance.Core.Tests/SupportResistance.Core.Tests.csproj tests/SupportResistance.Core.Tests/
RUN dotnet restore SupportResistancePendingEA.sln

COPY . .
RUN dotnet test tests/SupportResistance.Core.Tests/SupportResistance.Core.Tests.csproj \
    -c Release --no-restore --nologo
RUN dotnet publish src/SupportResistance.Service/SupportResistance.Service.csproj \
    -c Release --no-restore -o /out/service
RUN dotnet build src/SupportResistancePendingBot/SupportResistancePendingBot/SupportResistancePendingBot.csproj \
    -c Release --no-restore -p:AlgoPublish=false
RUN mkdir -p /out/artifacts \
    && cp src/SupportResistancePendingBot/SupportResistancePendingBot/bin/Release/net6.0/SupportResistancePendingBot.algo \
          /out/artifacts/SupportResistancePendingBot.algo

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS analyzer
WORKDIR /app
COPY --from=build /out/service/ ./
COPY --from=build /out/artifacts/ ./artifacts/
ENV ASPNETCORE_URLS=http://+:8080
ENV DOTNET_EnableDiagnostics=0
EXPOSE 8080
HEALTHCHECK --interval=15s --timeout=5s --start-period=10s --retries=4 \
    CMD ["dotnet", "SupportResistance.Service.dll", "--healthcheck"]
USER app
ENTRYPOINT ["dotnet", "SupportResistance.Service.dll"]

FROM scratch AS artifact
COPY --from=build /out/artifacts/ /
