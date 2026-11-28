# syntax=docker/dockerfile:1.7

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /workspace

COPY RsiMacdCrossBot.sln ./
COPY RsiMacdCrossBot.Core/RsiMacdCrossBot.Core.csproj RsiMacdCrossBot.Core/
COPY RsiMacdCrossBot/RsiMacdCrossBot.csproj RsiMacdCrossBot/
COPY RsiMacdCrossBot.Tests/RsiMacdCrossBot.Tests.csproj RsiMacdCrossBot.Tests/
RUN dotnet restore RsiMacdCrossBot.sln

COPY . .
RUN dotnet test RsiMacdCrossBot.Tests/RsiMacdCrossBot.Tests.csproj \
    -c Release --no-restore --nologo
RUN dotnet build RsiMacdCrossBot/RsiMacdCrossBot.csproj \
    -c Release --no-restore -p:AlgoPublish=false
RUN mkdir -p /out/artifacts \
    && cp RsiMacdCrossBot/bin/Release/net6.0/RsiMacdCrossBot.algo \
          /out/artifacts/RsiMacdCrossBot.algo

FROM scratch AS artifact
COPY --from=build /out/artifacts/ /
