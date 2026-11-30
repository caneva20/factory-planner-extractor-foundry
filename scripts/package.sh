#!/bin/sh
# Builds the mod and zips it as out/FactoryPlannerExtractor.zip, with the mod folder at the top level.
set -e
cd "$(dirname "$0")/.."
dotnet build src/FoundryExtractor -c Release -v q --nologo
rm -f out/FactoryPlannerExtractor.zip
(cd out && zip -qr FactoryPlannerExtractor.zip FactoryPlannerExtractor)
echo "out/FactoryPlannerExtractor.zip"
