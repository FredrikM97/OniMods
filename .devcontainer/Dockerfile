FROM mcr.microsoft.com/dotnet/sdk:10.0 AS dotnet10
FROM mcr.microsoft.com/dotnet/sdk:8.0

COPY --from=dotnet10 /usr/share/dotnet/ /usr/share/dotnet/

ENV DOTNET_TOOLS_DIR=/root/.dotnet/tools
ENV PATH="${PATH}:/root/.dotnet/tools"

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl git openssh-client python3 python-is-python3 unzip zip zsh \
    && rm -rf /var/lib/apt/lists/* \
    && dotnet tool install --global ilspycmd --version 9.1.0.7988

WORKDIR /workspaces/NoMoreDispenserLoops
