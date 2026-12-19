#!/bin/sh
set -eu
cd "$(dirname "$0")"
export PATH="$HOME/.dotnet:$PATH"
export LazerDir="${LazerDir:-/Applications/osu!.app/Contents/MacOS}"
dotnet build Cy2Osu.slnx -c Release -m:1 -p:UseSharedCompilation=false
DYLD_LIBRARY_PATH="$LazerDir" dotnet Tests/bin/Release/net10.0/Tests.dll "$@"
