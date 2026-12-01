# syntax=docker/dockerfile:1.7

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /workspace

COPY MacdRsiCrossBot.sln ./
COPY MacdRsiCrossBot.Core/MacdRsiCrossBot.Core.csproj MacdRsiCrossBot.Core/
COPY MacdRsiCrossBot/MacdRsiCrossBot.csproj MacdRsiCrossBot/
COPY MacdRsiCrossBot.Tests/MacdRsiCrossBot.Tests.csproj MacdRsiCrossBot.Tests/
RUN dotnet restore MacdRsiCrossBot.sln

COPY . .
RUN dotnet test MacdRsiCrossBot.Tests/MacdRsiCrossBot.Tests.csproj \
    -c Release --no-restore --nologo
RUN dotnet build MacdRsiCrossBot/MacdRsiCrossBot.csproj \
    -c Release --no-restore -p:AlgoPublish=false
RUN mkdir -p /out/artifacts \
    && cp MacdRsiCrossBot/bin/Release/net6.0/MacdRsiCrossBot.algo \
          /out/artifacts/MacdRsiCrossBot.algo

FROM scratch AS artifact
COPY --from=build /out/artifacts/ /
