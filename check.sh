#!/bin/sh
set -eu
cd "$(dirname "$0")"
export PATH="$HOME/.dotnet:$PATH"
case "$(uname -s)" in
  Darwin)
    export LazerDir="${LazerDir:-/Applications/osu!.app/Contents/MacOS}"
    export DYLD_LIBRARY_PATH="$LazerDir${DYLD_LIBRARY_PATH:+:$DYLD_LIBRARY_PATH}" ;;
  Linux)
    : "${LazerDir:?Set LazerDir to the directory containing osu.Game.dll}"
    export LD_LIBRARY_PATH="$LazerDir${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}" ;;
  *) export PATH="${LazerDir:?Set LazerDir to the desktop lazer directory}:$PATH" ;;
esac
dotnet build Cy2Osu.slnx -c Release -m:1 -p:UseSharedCompilation=false
dotnet Tests/bin/Release/net10.0/Tests.dll "$@"
