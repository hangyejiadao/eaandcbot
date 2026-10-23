# syntax=docker/dockerfile:1.7

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /workspace

COPY SupportResistancePendingEA.sln ./
COPY src/SupportResistance.Core/SupportResistance.Core.csproj src/SupportResistance.Core/
COPY src/SupportResistancePendingBot/SupportResistancePendingBot/SupportResistancePendingBot.csproj src/SupportResistancePendingBot/SupportResistancePendingBot/
COPY tests/SupportResistance.Core.Tests/SupportResistance.Core.Tests.csproj tests/SupportResistance.Core.Tests/
RUN dotnet restore SupportResistancePendingEA.sln

COPY . .
RUN dotnet test tests/SupportResistance.Core.Tests/SupportResistance.Core.Tests.csproj \
    -c Release --no-restore --nologo
RUN dotnet build src/SupportResistancePendingBot/SupportResistancePendingBot/SupportResistancePendingBot.csproj \
    -c Release --no-restore -p:AlgoPublish=false
RUN mkdir -p /out/artifacts \
    && cp src/SupportResistancePendingBot/SupportResistancePendingBot/bin/Release/net6.0/SupportResistancePendingBot.algo \
          /out/artifacts/SupportResistancePendingBot.algo

FROM scratch AS artifact
COPY --from=build /out/artifacts/ /