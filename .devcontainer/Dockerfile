FROM mcr.microsoft.com/dotnet/sdk:11.0

ENV DOTNET_TOOLS_DIR=/root/.dotnet/tools
ENV PATH="${PATH}:/root/.dotnet/tools"

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl git openssh-client python3 python-is-python3 unzip zip zsh \
    && rm -rf /var/lib/apt/lists/* \
    && dotnet tool install --global ilspycmd --version 11.2.0.10050

WORKDIR /workspaces/NoMoreDispenserLoops
